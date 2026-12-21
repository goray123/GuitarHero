using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Boss2EncounterValidation
{
    private const string Pending = "Boss2EncounterValidation.Pending";
    private const string Arena = "SteelFrame_Backdrop";
    private const string Output = "Logs/Boss2Validation";
    private const string Report = Output + "/results.txt";
    private static readonly bool CaptureFrames = Environment.GetCommandLineArgs().Contains("-boss2Capture");
    private static int passed;

    static Boss2EncounterValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            Validate();
        };
    }

    public static void Run()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Run from a saved scene in Edit mode.");
        Directory.CreateDirectory(Output);
        passed = 0;
        File.WriteAllText(Report, "");
        EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static async void Validate()
    {
        string clearKey = BossProgress.SaveKey(Arena);
        string starsKey = BossProgress.StarsKey(Arena);
        int previousClear = PlayerPrefs.GetInt(clearKey, -1);
        int previousStars = PlayerPrefs.GetInt(starsKey, -1);
        bool success = false;
        var inputSettings = InputSystem.settings;
        var priorInputBehavior = inputSettings.editorInputBehaviorInPlayMode;
        var priorBackgroundBehavior = inputSettings.backgroundBehavior;
        inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            PlayerPrefs.DeleteKey(clearKey);
            PlayerPrefs.DeleteKey(starsKey);
            await Until(() => Find<PlayerMovement>() != null);
            EffectorMenu.ShowBosses();
            var menu = Find<EffectorMenu>();
            Check(menu != null && menu.IsBossMenu, "Lobby opens the boss selection menu");
            await NextFrame();
            var card = menu.transform.Find("InventoryViewport/InventoryGrid/Boss_1").gameObject;
            ExecuteEvents.Execute(card, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                ExecuteEvents.pointerClickHandler);
            await Until(() => SceneManager.GetActiveScene().name == Arena && Find<Boss2Encounter>() != null);
            await NextFrame();

            var encounter = Find<Boss2Encounter>();
            var boss = Find<Boss2Combat>();
            var player = Find<PlayerMovement>();
            var playerBody = player.GetComponent<Rigidbody2D>();
            var health = player.GetComponent<PlayerHealth>();
            var camera = Camera.main;
            float originalSize = camera.orthographicSize;
            float entranceX = (float)Field(encounter, "entranceX").GetValue(encounter);
            var gate = GameObject.Find("Arena Left Gate").GetComponent<BoxCollider2D>();
            var spawn = GameObject.Find("PlayerSpawn").transform;
            float spawnX = playerBody.position.x;
            var dummies = Object.FindObjectsByType<TrainingDummy>(FindObjectsSortMode.None);
            Check(encounter.CurrentPhase == Boss2Encounter.Phase.Preparation && player.enabled &&
                !boss.GetComponentInChildren<SpriteRenderer>().enabled && !boss.TryTakeDamage(1f),
                "Preparation hides the boss, keeps controls active, and rejects damage");
            Check(Mathf.Approximately(spawnX, spawn.position.x) && spawnX < gate.transform.position.x &&
                !gate.enabled && dummies.Length == 2 && dummies.All(dummy => dummy.transform.position.x < spawnX) &&
                camera.transform.position.x < 0f,
                "Players spawn on the left with two practice dummies, an open gate, and a camera that frames the warmup");
            await Until(() => player.IsOnGround);
            Check(dummies.All(dummy => dummy.TryTakeDamage(1f) && dummy.CurrentHealth < dummy.MaxHealth),
                "The extended floor supports the player and the warmup dummies accept hits");
            Check(ActiveLines(encounter) == 0, "Preparation does not draw a trigger marker");
            Capture(camera, "Warmup");
            Check(!BossProgress.IsCleared(Arena), "Entering the arena does not save a clear");
            MovePlayer(playerBody, entranceX - .3f);
            await NextFrame();
            Check(encounter.CurrentPhase == Boss2Encounter.Phase.Preparation && !gate.enabled,
                "Approaching the entrance threshold keeps the warmup open");
            float centerX = boss.transform.position.x;
            MovePlayer(playerBody, entranceX + .5f);
            await Until(() => encounter.CurrentPhase == Boss2Encounter.Phase.Entrance && camera.orthographicSize < originalSize);
            Check(gate.enabled && !player.enabled && !boss.TryTakeDamage(1f) && !boss.GetComponent<BoxCollider2D>().enabled,
                "Entering from the left closes the gate and frames the boss while control and boss collision are suspended");
            var entranceSprite = boss.GetComponentInChildren<SpriteRenderer>();
            await Until(() => entranceSprite.enabled);
            float startX = boss.transform.position.x;
            Check(startX > centerX + 7f, "Boss enters on the rail from the far right");
            await Until(() => boss.transform.position.x < startX - 4f);
            Vector3 onScreen = camera.WorldToViewportPoint(entranceSprite.bounds.center);
            Capture(camera, "Rail Entry");
            float railY = GameObject.Find("Hanging Rail 5.5").transform.position.y;
            Check(boss.transform.position.x > centerX + 1f && Mathf.Abs(entranceSprite.bounds.max.y - railY) < .1f,
                $"The boss moves left with its sprite attached to the lower rail at {railY:F2} (top {entranceSprite.bounds.max.y:F2})");
            Check(onScreen.x > 0f && onScreen.x < 1f && onScreen.y > 0f && onScreen.y < 1f && ActiveLines(encounter) == 0,
                $"The camera sees the boss on the rail without an entrance marker (viewport {onScreen})");
            await Until(() => FindObjectsNamed<Text>("Boss title").Any(label => label.color.a > .9f));
            Capture(camera, "Entrance");
            await Until(() => encounter.CurrentPhase == Boss2Encounter.Phase.Combat);
            Check(player.enabled && Mathf.Approximately(camera.orthographicSize, originalSize) &&
                Mathf.Abs(camera.transform.position.x) < .25f && boss.GetComponent<BoxCollider2D>().enabled &&
                Mathf.Abs(boss.transform.position.x - centerX) < .1f && Mathf.Abs(boss.transform.position.y) < .1f,
                "Boss lands in the center before combat resumes with the arena-wide camera");

            MovePlayer(playerBody, -11f);
            Invoke(boss, "BeginDropSlam");
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.DropSlamTrack);
            await NextFrame();
            Check(ActiveLines(boss) == 3, "Drop slam starts with downward wind and the range hidden");
            await ToggleRanges(keyboard);
            Check(ActiveLines(boss) >= 8, "F5 restores the drop slam column during the same attack");
            await ToggleRanges(keyboard);
            Check(ActiveLines(boss) == 3, "F5 hides the column again while leaving the wind visible");
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.DropSlamLock);
            float lockedX = boss.transform.position.x;
            MovePlayer(playerBody, 8f);
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.DropSlamRecovery);
            Check(Mathf.Abs(lockedX - boss.transform.position.x) < .15f, "Drop slam locks horizontally before descent");
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.Waiting);
            Check((int)Field(boss, "patternsSinceTransition").GetValue(boss) == 0, "Drop slam returns to the ground and resets the rail counter");

            MovePlayer(playerBody, 0f);
            Invoke(boss, "BeginHurricane");
            MovePlayer(playerBody, 11f);
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.HurricaneOpen);
            await NextFrame();
            Check(ActiveLines(boss) >= 3, "Hurricane gathers wind before spinning");
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.HurricaneSpin);
            var hurricaneVisual = (SpriteRenderer)Field(boss, "visual").GetValue(boss);
            Sprite openingFrame = hurricaneVisual.sprite;
            Vector2 hurricanePosition = boss.GetComponent<Rigidbody2D>().position;
            Vector3 hurricaneVisualPosition = hurricaneVisual.transform.localPosition;
            Quaternion hurricaneRotation = hurricaneVisual.transform.rotation;
            await NextFrame();
            Check(ActiveLines(boss) >= 4, "Hurricane renders its rotating wind trails");
            await Until(() => hurricaneVisual.sprite != openingFrame || boss.CurrentStage != Boss2Combat.Stage.HurricaneSpin);
            Check(boss.CurrentStage == Boss2Combat.Stage.HurricaneSpin &&
                Quaternion.Angle(hurricaneRotation, Quaternion.identity) < .1f &&
                Quaternion.Angle(hurricaneRotation, hurricaneVisual.transform.rotation) < .1f &&
                Vector2.Distance(hurricanePosition, boss.GetComponent<Rigidbody2D>().position) < .01f &&
                Vector3.Distance(hurricaneVisualPosition, hurricaneVisual.transform.localPosition) < .01f,
                "Hurricane changes the drawn angle while the boss and sprite transform stay fixed");
            Capture(camera, "Hurricane");
            Invoke(boss, "FinishStructure");

            MovePlayer(playerBody, -11f);
            Invoke(boss, "BeginRush");
            Check(boss.CurrentStage == Boss2Combat.Stage.RushBrace, "Rush begins with a rail brace");
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.RushAim);
            await NextFrame();
            Transform trajectory = boss.transform.Find("Rush trajectory");
            Check(ActiveLines(boss) >= 3 && (trajectory == null || !trajectory.GetComponent<LineRenderer>().enabled),
                "Locked rush shows directional wind without a trajectory line");
            await ToggleRanges(keyboard);
            trajectory = boss.transform.Find("Rush trajectory");
            Check(trajectory != null && trajectory.GetComponent<LineRenderer>().enabled,
                "F5 restores the locked rush trajectory");
            await ToggleRanges(keyboard);
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.RushRebound);
            Invoke(boss, "FinishStructure");

            Check(boss.TryTakeDamage(boss.MaxHealth * .5f) && boss.IsPhaseTwo, "Half health starts phase two");
            Invoke(boss, "BeginWhirlwind");
            await Until(() => boss.CurrentStage == Boss2Combat.Stage.WhirlwindActive);
            await NextFrame();
            Check(ActiveLines(boss) >= 12, "Whirlwind shows wind bands and inward-moving particles");
            Capture(camera, "Whirlwind");
            Invoke(boss, "FinishStructure");

            Invoke(boss, "BeginRebarThrow");
            await Until(() => Find<Boss2RebarProjectile>() != null);
            var rebar = new SerializedObject(boss);
            Rect hitbox = rebar.FindProperty("rebarHitbox").rectValue;
            Check(Mathf.Approximately(rebar.FindProperty("rebarThrowInterval").floatValue, .52f) &&
                Mathf.Approximately(rebar.FindProperty("rebarArtSize").vector2Value.x, .4f) &&
                Mathf.Approximately(hitbox.width, .4f) && Mathf.Approximately(hitbox.center.x, 0f),
                "Rebar volley uses the longer interval and centered half-width hitbox and art");
            var thrown = Find<Boss2RebarProjectile>();
            await NextFrame();
            Check(thrown != null && ActiveLines(thrown) >= 3, "Thrown rebar carries its streaks in flight");

            health.ResetHealth();
            var bossBody = boss.GetComponent<Rigidbody2D>();
            bossBody.position = new Vector2(4f, 5f);
            Check(boss.TryTakeDamage(boss.MaxHealth) && encounter.CurrentPhase == Boss2Encounter.Phase.Defeat &&
                BossProgress.IsCleared(Arena) && Find<BossClearMenu>() == null,
                "Lethal damage saves progress and delays the clear UI");
            await NextFrame();
            Check(Find<Boss2RebarProjectile>() == null && !boss.TryTakeDamage(1f), "Defeat removes live projectiles and rejects subsequent damage");
            var renderer = boss.GetComponentInChildren<SpriteRenderer>();
            var deathFrames = (Sprite[])Field(encounter, "deathFrames").GetValue(encounter);
            Check(deathFrames.Length == 6 && deathFrames.All(frame => frame != null) && deathFrames.Distinct().Count() == 6,
                "Defeat has six distinct sprites assigned in the arena");
            for (int i = 0; i < deathFrames.Length; i++)
            {
                await Until(() => renderer.sprite == deathFrames[i]);
                if (i == 2) Capture(camera, "Defeat");
                if (i == deathFrames.Length - 1) Capture(camera, "DefeatSettled");
            }
            Check(Time.timeScale < 1f && !player.enabled, "The defeat sheet plays while controls are suspended");
            await Until(() => encounter.CurrentPhase == Boss2Encounter.Phase.Cleared);
            Check(Find<BossClearMenu>() != null && Time.timeScale == 0f && renderer.sprite == deathFrames.Last() &&
                Mathf.Abs(boss.transform.position.y) < .1f && Mathf.Approximately(camera.orthographicSize, originalSize),
                "Airborne defeat lands and holds the final sprite as the clear screen pauses");
            Check(BossProgress.GetStars(Arena) == BossStars.All, "Fast clear with at most three hits and no jump earns three stars");

            var result = Find<BossClearMenu>();
            var heading = result.transform.Find("Clear Heading").GetComponent<CanvasGroup>();
            var record = result.transform.Find("Run Record").GetComponent<CanvasGroup>();
            var actions = result.transform.Find("Result Actions").GetComponent<CanvasGroup>();
            var starRow = (RectTransform)record.transform.Find("Run Stars");
            var objectiveRows = record.transform.Find("Run Objectives").GetComponentsInChildren<CanvasGroup>();
            float initialStarY = starRow.anchoredPosition.y;
            Check(heading.alpha < 1f && record.alpha == 0f && actions.alpha == 0f &&
                objectiveRows.Length == BossProgress.StarCount && objectiveRows.All(row => row.alpha == 0f) &&
                !actions.interactable && !actions.blocksRaycasts && EventSystem.current.currentSelectedGameObject == null,
                "Clear UI begins hidden and ignores menu input");
            await Until(() => heading.alpha == 1f);
            Check(record.alpha < 1f && actions.alpha == 0f && !actions.interactable &&
                heading.transform.Find("Defeated Boss Name").GetComponent<TMP_Text>().text == "스피드워커 MONK-2Y",
                "The title identifies the boss before the record and actions finish revealing");
            await Until(() => objectiveRows[0].alpha > 0f);
            Check(starRow.anchoredPosition.y > initialStarY + 40f && objectiveRows[1].alpha == 0f &&
                objectiveRows[2].alpha == 0f && !actions.interactable,
                "The stars rise as a group before the first objective appears");
            await Until(() => objectiveRows[1].alpha > 0f);
            Check(objectiveRows[0].alpha == 1f && objectiveRows[2].alpha == 0f,
                "The second objective follows the first while the third stays hidden");
            await Until(() => actions.interactable);
            var lobby = actions.transform.Find("Return to Lobby").gameObject;
            Check(Time.timeScale == 0f && actions.alpha == 1f && actions.blocksRaycasts &&
                EventSystem.current.currentSelectedGameObject == lobby &&
                record.GetComponentsInChildren<BossStarIcon>().Count(star => star.Earned) == BossProgress.StarCount,
                "The unscaled reveal presents earned stars and focuses the lobby button while paused");
            Check(objectiveRows.All(row => row.alpha == 1f && row.transform.Find("Status").GetComponent<TMP_Text>().text == "달성") &&
                objectiveRows[2].transform.Find("Condition").GetComponent<TMP_Text>().text ==
                "점프를 하지 않고 처치 (스킬로 공중에 뜨는 것은 가능)",
                "All three earned objectives display their status and the clear screen uses the boss selection criteria");
            if (CaptureFrames)
            {
                double captureAt = Time.unscaledTimeAsDouble + .08;
                await Until(() => Time.unscaledTimeAsDouble >= captureAt);
                Capture(camera, "ClearResult", result.GetComponent<Canvas>());
            }
            actions.transform.Find("Retry").GetComponent<Button>().onClick.Invoke();
            await Until(() => Find<Boss2Encounter>() != null && Find<Boss2Encounter>() != encounter);
            await NextFrame();
            encounter = Find<Boss2Encounter>();
            player = Find<PlayerMovement>();
            boss = Find<Boss2Combat>();
            Check(encounter.CurrentPhase == Boss2Encounter.Phase.Preparation && Time.timeScale == 1f &&
                player.enabled && Mathf.Approximately(player.transform.position.x, spawnX) &&
                !GameObject.Find("Arena Left Gate").GetComponent<BoxCollider2D>().enabled &&
                Mathf.Approximately(boss.CurrentHealth, boss.MaxHealth),
                "Retry resets controls, health, and time scale at the left spawn with the gate open");
            MovePlayer(player.GetComponent<Rigidbody2D>(), entranceX + .5f);
            await Until(() => encounter.CurrentPhase == Boss2Encounter.Phase.Combat);
            CheckBodyContact(boss, player);
            player.GetComponent<PlayerHealth>().ResetHealth();
            player.GetComponent<PlayerHealth>().TryTakeDamage(1000f);
            await Until(() => Find<PlayerDeathPresentation>() != null);
            Check(encounter.CurrentPhase == Boss2Encounter.Phase.PlayerDefeated && !boss.TryTakeDamage(1f),
                "Player defeat still opens its own result and stops the boss");

            success = true;
        }
        catch (Exception error)
        {
            File.AppendAllText(Report, error + Environment.NewLine);
            Debug.LogException(error);
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            inputSettings.editorInputBehaviorInPlayMode = priorInputBehavior;
            inputSettings.backgroundBehavior = priorBackgroundBehavior;
            RestorePref(clearKey, previousClear);
            RestorePref(starsKey, previousStars);
            PlayerPrefs.Save();
            File.AppendAllText(Report, $"{passed} checks passed{Environment.NewLine}");
            if (Application.isBatchMode) EditorApplication.Exit(success ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }
    }

    private static T Find<T>() where T : Object => Object.FindFirstObjectByType<T>();
    private static System.Collections.Generic.IEnumerable<T> FindObjectsNamed<T>(string objectName) where T : Component =>
        Object.FindObjectsByType<T>(FindObjectsSortMode.None).Where(component => component.gameObject.name == objectName);
    private static int ActiveLines(Component parent) => parent.GetComponentsInChildren<LineRenderer>().Count(line => line.enabled);

    private static FieldInfo Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

    private static void Invoke(object target, string method) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(target, null);

    private static void MovePlayer(Rigidbody2D body, float x)
    {
        body.position = new Vector2(x, body.position.y);
        body.linearVelocity = Vector2.zero;
        Physics2D.SyncTransforms();
    }

    private static void CheckBodyContact(Boss2Combat boss, PlayerMovement player)
    {
        var body = player.GetComponent<Rigidbody2D>();
        var collider = player.GetComponent<BoxCollider2D>();
        var bossCollider = boss.GetComponent<BoxCollider2D>();
        var health = player.GetComponent<PlayerHealth>();
        var sliding = Field(player, "isSliding");
        MethodInfo contact = boss.GetType().GetMethod("ResolveBodyContact", BindingFlags.Instance | BindingFlags.NonPublic);

        MovePlayer(body, boss.transform.position.x);
        float hp = health.CurrentHealth;
        sliding.SetValue(player, true);
        contact.Invoke(boss, new object[] { Time.fixedDeltaTime });
        Check(Mathf.Approximately(health.CurrentHealth, hp) && collider.bounds.Intersects(bossCollider.bounds),
            "Sliding through the body bypasses contact damage and separation");

        sliding.SetValue(player, false);
        health.TryTakeDamage(1f);
        hp = health.CurrentHealth;
        contact.Invoke(boss, new object[] { Time.fixedDeltaTime });
        Physics2D.SyncTransforms();
        Check(Mathf.Approximately(health.CurrentHealth, hp) && !collider.bounds.Intersects(bossCollider.bounds),
            "Invulnerability prevents damage but still separates bodies");
    }

    private static void Capture(Camera camera, string shot, Canvas overlay = null)
    {
        if (!CaptureFrames) return;
        var render = RenderTexture.GetTemporary(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        var previousTarget = camera.targetTexture;
        var previousPlaneDistance = overlay != null ? overlay.planeDistance : 0f;
        try
        {
            camera.targetTexture = render;
            if (overlay != null)
            {
                overlay.renderMode = RenderMode.ScreenSpaceCamera;
                overlay.worldCamera = camera;
                overlay.planeDistance = camera.nearClipPlane + .1f;
                Canvas.ForceUpdateCanvases();
            }
            camera.Render();
            RenderTexture.active = render;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes($"{Output}/{shot}.png", image.EncodeToPNG());
        }
        finally
        {
            if (overlay != null)
            {
                overlay.renderMode = RenderMode.ScreenSpaceOverlay;
                overlay.worldCamera = null;
                overlay.planeDistance = previousPlaneDistance;
            }
            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(render);
            Object.Destroy(image);
        }
    }

    private static void RestorePref(string key, int value)
    {
        if (value == -1) PlayerPrefs.DeleteKey(key);
        else PlayerPrefs.SetInt(key, value);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + message);
        passed++;
        File.AppendAllText(Report, "PASS: " + message + Environment.NewLine);
    }

    private static async Task ToggleRanges(Keyboard keyboard)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F5));
        await NextFrame();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await NextFrame();
    }

    private static async Task Until(Func<bool> check)
    {
        double limit = EditorApplication.timeSinceStartup + 15d;
        while (!check())
        {
            if (EditorApplication.timeSinceStartup > limit) throw new TimeoutException("Timed out waiting for a play-mode state");
            await NextFrame();
        }
    }

    private static Task NextFrame()
    {
        var completion = new TaskCompletionSource<bool>();
        int frame = Time.frameCount;
        void Tick()
        {
            EditorApplication.QueuePlayerLoopUpdate();
            if (Time.frameCount == frame) return;
            EditorApplication.update -= Tick;
            completion.SetResult(true);
        }
        EditorApplication.update += Tick;
        EditorApplication.QueuePlayerLoopUpdate();
        return completion.Task;
    }
}
