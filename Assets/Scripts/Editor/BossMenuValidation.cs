using System;
using System.Collections.Generic;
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
public static class BossMenuValidation
{
    private const string Pending = "BossMenuValidation.Pending";
    private const string Arena = "Boss01_Arena";
    private const string Prerequisite = "BossMenuValidation.Prerequisite";
    private static readonly List<string> results = new List<string>();

    static BossMenuValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            RunChecks();
        };
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL: " + message);
        results.Add("PASS: " + message);
    }

    public static string Layout()
    {
        results.Clear();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BuildBossMenu.PrefabPath), scene);
            Check(root.GetComponent<EffectorMenu>().IsBossMenu, "Saved prefab is a boss selection menu");
            Check(root.transform.Find("EquippedEffector") == null, "Boss selection has no equipment slot");
            Check(root.transform.Find("EquipToggle") == null, "Boss selection uses the cards as challenge buttons");
            Check(Mathf.Approximately(root.transform.Find("ScreenDimmer").GetComponent<Image>().color.a, .8f), "Shared 80 percent background dimmer");
            var grid = root.GetComponentInChildren<GridLayoutGroup>();
            Check(grid.constraintCount == 3 && grid.transform.childCount == 2, "Three-column grid contains both bosses");
            var firstIcon = grid.transform.Find("Boss_0/Icon").GetComponent<Image>();
            var secondIcon = grid.transform.Find("Boss_1/Icon").GetComponent<Image>();
            var portrait = root.transform.Find("Details/Portrait").GetComponent<Image>();
            Check(AssetDatabase.GetAssetPath(firstIcon.sprite).EndsWith("/Boss1/Animations/Sprites/Idle/Idle.png") &&
                firstIcon.rectTransform.localScale.x == -1f && portrait.sprite == firstIcon.sprite &&
                portrait.rectTransform.localScale.x == -1f, "Boss 1 uses the mirrored standing sprite in both views");
            Check(AssetDatabase.GetAssetPath(secondIcon.sprite).EndsWith("/Boss2/Sprites/Idle/idle.png") &&
                secondIcon.rectTransform.localScale.x == 1f, "Boss 2 keeps its original portrait and orientation");
            var difficulty = root.transform.Find("Details/Difficulty").GetComponent<TMP_Text>();
            var objectives = root.transform.Find("Details/Objectives");
            Check(difficulty.text == "난이도  ◆◆" && difficulty.font.HasCharacter('◆', true, true), "The difficulty row uses supported diamond glyphs");
            Check(objectives.GetComponentsInChildren<BossStarIcon>().Length == BossProgress.StarCount, "Each objective has a star");
            Check(Boss1Encounter.EvaluateStars(180, 2, false) == BossStars.All &&
                Boss1Encounter.EvaluateStars(180.01, 3, true) == BossStars.None &&
                Boss1Encounter.EvaluateStars(1, 3, false) == (BossStars.FastClear | BossStars.NoMissileHits),
                "Time and hit limits are inclusive and the three goals are evaluated independently");
            var item = grid.transform.GetChild(0).gameObject;
            for (int i = grid.transform.childCount; i < 4; i++) Object.Instantiate(item, grid.transform);
            root.GetComponent<CanvasScaler>().enabled = false;
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(2560, 1080), new Vector2(1920, 1440) })
            {
                ((RectTransform)root.transform).sizeDelta = size;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
                Check(IsCenteredHorizontally(firstIcon.rectTransform) && IsCenteredHorizontally(portrait.rectTransform),
                    "Mirrored Boss 1 portraits are centered in both panels at " + size);
                var first = (RectTransform)grid.transform.GetChild(0);
                for (int i = 0; i < 4; i++)
                {
                    var cell = (RectTransform)grid.transform.GetChild(i);
                    var expected = first.anchoredPosition + new Vector2(i % 3 * 384, -(i / 3) * 448);
                    Check(Vector2.Distance(cell.anchoredPosition, expected) < .1f, "Three-column layout at " + size + ", cell " + i);
                    Check(cell.Cast<Transform>().Count(x => x.name == "State") == 1, "One status label per card");
                    var stars = cell.GetComponentsInChildren<BossStarIcon>(true);
                    Check(stars.Length == BossProgress.StarCount, "Three star slots per card");
                    var status = cell.Find("State").GetComponent<TMP_Text>();
                    status.text = "클리어";
                    var statusRect = status.rectTransform;
                    float statusBottom = statusRect.localPosition.y + statusRect.rect.yMin;
                    Check(stars.All(star => statusBottom > star.rectTransform.localPosition.y + star.rectTransform.rect.yMax),
                        "Clear status stays above all stars at " + size + ", cell " + i);
                }
                Check(((RectTransform)grid.transform.parent).rect.width >= 1144, "Three large cards fit at " + size);
                foreach (var label in root.GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Check(!label.isTextOverflowing, "Text fits at " + size + ": " + label.name);
                }
                Check(grid.transform.parent.GetComponent<RectTransform>().anchorMax.x < root.transform.Find("Details").GetComponent<RectTransform>().anchorMin.x,
                    "List and details do not overlap at " + size);
            }
            var menus = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<EffectorMenu>(true));
            Check(menus.Count(x => x.IsBossMenu && !x.gameObject.activeSelf) == 1, "Lobby saves one inactive reusable boss menu");
            Check(EditorBuildSettings.scenes.Any(x => x.enabled && x.path == "Assets/Scenes/" + Arena + ".unity"), "Selected arena is in build settings");
            Check(EditorBuildSettings.scenes.Any(x => x.enabled && x.path == "Assets/Scenes/SteelFrame_Backdrop.unity"), "Boss2 arena is in build settings");
            string report = "PASS: " + results.Count + " boss menu layout and asset checks.";
            Directory.CreateDirectory("Temp/BossSelection");
            File.WriteAllText("Temp/BossSelection/layout-results.txt", report + "\n" + string.Join("\n", results));
            return report;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static bool IsCenteredHorizontally(RectTransform portrait)
    {
        var panel = (RectTransform)portrait.parent;
        Vector3 center = panel.InverseTransformPoint(portrait.TransformPoint(portrait.rect.center));
        return Mathf.Abs(center.x - panel.rect.center.x) < 0.1f;
    }

    public static void Run()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().name != "Lobby" || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Start from the saved lobby in Edit mode.");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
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

    private static async Task Until(Func<bool> condition, float timeout = 12f)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + timeout;
        while (!condition())
        {
            if (Time.realtimeSinceStartupAsDouble > deadline) throw new Exception("Runtime state timed out.");
            await NextFrame();
        }
    }

    private static async Task Press(Keyboard keyboard, Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        await NextFrame();
        await NextFrame();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await NextFrame();
        await NextFrame();
    }

    private static async void RunChecks()
    {
        results.Clear();
        var keys = new[] { BossProgress.SaveKey(Arena), BossProgress.StarsKey(Arena), BossProgress.SaveKey(Prerequisite) };
        var hadSave = keys.Select(PlayerPrefs.HasKey).ToArray();
        var saves = keys.Select(x => PlayerPrefs.GetInt(x)).ToArray();
        var settings = InputSystem.settings;
        var previousEditorInput = settings.editorInputBehaviorInPlayMode;
        var previousBackground = settings.backgroundBehavior;
        bool previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        EffectorMenu menu = null;
        bool success = false;
        try
        {
            foreach (string key in keys) PlayerPrefs.DeleteKey(key);
            await NextFrame();
            var player = Object.FindFirstObjectByType<PlayerMovement>();
            var body = player.GetComponent<Rigidbody2D>();
            var board = Object.FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.None)
                .First(x => new SerializedObject(x).FindProperty("opensBossMenu").boolValue);
            var sceneMenu = Object.FindObjectsByType<EffectorMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(x => x.IsBossMenu);
            float scale = Time.timeScale;
            body.position = new Vector2(board.transform.position.x, body.position.y);
            body.linearVelocity = Vector2.zero;
            await NextFrame();
            await NextFrame();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            await NextFrame();
            await NextFrame();
            menu = Object.FindFirstObjectByType<EffectorMenu>();
            Check(menu == sceneMenu && menu.IsBossMenu, "Board E opens the saved boss menu");
            Check(Time.timeScale == 0f && !player.enabled && !player.GetComponent<PlayerAttack>().enabled, "Menu pauses time and player combat");
            Check(SceneManager.GetActiveScene().name == "Lobby" && EventSystem.current.currentSelectedGameObject.name == "Boss_0", "Opening E does not select or enter the arena");
            var outline = menu.transform.Find("InventoryViewport/InventoryGrid/Boss_0/Selection");
            Check(outline != null, "Initial blue focus belongs to the boss card");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await NextFrame();
            await NextFrame();
            board.Interact();
            EffectorMenu.ShowSkills();
            Check(Object.FindObjectsByType<EffectorMenu>(FindObjectsSortMode.None).Length == 1 && menu.IsBossMenu, "Open menu blocks board and other menus");
            var otherCard = menu.transform.Find("InventoryViewport/InventoryGrid/Boss_1").gameObject;
            ExecuteEvents.Execute(otherCard, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            Check(EventSystem.current.currentSelectedGameObject.name == "Boss_0" && outline.parent.name == "Boss_0",
                "Hovering another boss leaves keyboard focus on the original card");
            await Press(keyboard, Key.RightArrow);
            Check(SceneManager.GetActiveScene().name == "Lobby" && outline.parent.name == "Boss_1" &&
                menu.transform.Find("Details/Title").GetComponent<TMP_Text>().text == "스피드워커 MONK-2Y" &&
                menu.transform.Find("Details/Subtitle").GetComponent<TMP_Text>().text == "신출귀몰 암살자" &&
                menu.transform.Find("Details/Portrait").localScale.x == 1f, "Navigation previews the second boss without entering combat");
            await Press(keyboard, Key.LeftArrow);
            Check(EventSystem.current.currentSelectedGameObject.name == "Boss_0", "Left returns to the selected boss");
            await Press(keyboard, Key.Escape);
            Check(!EffectorMenu.IsOpen && !sceneMenu.gameObject.activeSelf && player.enabled && Mathf.Approximately(Time.timeScale, scale), "Esc closes and restores time and controls");
            board.Interact();
            Check(Object.FindFirstObjectByType<EffectorMenu>() == sceneMenu, "Reopening reuses the saved instance");
            menu = sceneMenu;
            ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            Check(!EffectorMenu.IsOpen && EffectorMenu.BlocksWorldInput, "Cancel closes and blocks world input for the closing frame");
            board.Interact();
            Check(!EffectorMenu.IsOpen, "Closing input cannot immediately reopen the board");
            await NextFrame();
            foreach (bool skillMenu in new[] { false, true })
            {
                if (skillMenu) EffectorMenu.ShowSkills(); else EffectorMenu.Show();
                var equipment = Object.FindFirstObjectByType<EffectorMenu>();
                Check(equipment != null && !equipment.IsBossMenu && equipment.IsSkillMenu == skillMenu, "Equipment menu still opens its own prefab: " + skillMenu);
                equipment.Close();
                await NextFrame();
            }

            board.Interact();
            menu = sceneMenu;
            var entries = (EffectorMenu.BossEntry[])typeof(EffectorMenu).GetField("bosses", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(menu);
            entries[0].prerequisiteScene = Prerequisite;
            menu.Close();
            await NextFrame();
            board.Interact();
            Check(menu.transform.Find("Details/Title").GetComponent<TMP_Text>().text == "???" &&
                menu.transform.Find("Details/Portrait").GetComponent<Image>().color == Color.black, "Locked boss hides its name and shows a silhouette");
            Check(!menu.transform.Find("Details/Difficulty").gameObject.activeSelf &&
                !menu.transform.Find("Details/Objectives").gameObject.activeSelf, "Locked boss hides difficulty and star goals");
            Check(menu.transform.Find("InventoryViewport/InventoryGrid/Boss_0/State").GetComponent<TMP_Text>().text == "잠김" &&
                menu.transform.Find("Details/Description").GetComponent<TMP_Text>().text.Contains("해금"), "Locked boss explains its unlock condition");
            await Press(keyboard, Key.Enter);
            Check(SceneManager.GetActiveScene().name == "Lobby", "Locked boss cannot be challenged");
            BossProgress.MarkCleared(Prerequisite);
            Check(BossProgress.IsCleared(Prerequisite) && BossProgress.GetStars(Prerequisite) == BossStars.None,
                "An existing clear without star data still unlocks the next boss");
            menu.Close();
            await NextFrame();
            board.Interact();
            Check(menu.transform.Find("InventoryViewport/InventoryGrid/Boss_0/State").GetComponent<TMP_Text>().text == "도전 가능",
                "Clearing prerequisite unlocks the challenge");
            await NextFrame();
            await Press(keyboard, Key.E);
            await Until(() => SceneManager.GetActiveScene().name == Arena);
            await NextFrame();
            Check(!EffectorMenu.IsOpen && Mathf.Approximately(Time.timeScale, scale), "One E press loads the arena and restores time");
            Check(!BossProgress.IsCleared(Arena), "Selecting or entering a boss never marks it cleared");
            player = Object.FindFirstObjectByType<PlayerMovement>();
            Check(player.enabled, "Arena player controls start enabled");
            var encounter = Object.FindFirstObjectByType<Boss1Encounter>();
            var trigger = (Transform)new SerializedObject(encounter).FindProperty("triggerPoint").objectReferenceValue;
            body = player.GetComponent<Rigidbody2D>();
            body.position = new Vector2(trigger.position.x + .2f, body.position.y);
            body.linearVelocity = Vector2.zero;
            await Until(() => encounter.CurrentPhase == Boss1Encounter.Phase.Combat);
            var boss = Object.FindFirstObjectByType<Boss1Health>();
            var bossBody = boss.GetComponent<Rigidbody2D>();
            var hitboxes = boss.GetComponent<Boss1AttackHitboxes>();
            var playerHealth = player.GetComponent<PlayerHealth>();
            var hitStop = player.GetComponent<PlayerHitStop>();
            hitStop.enabled = false;
            float initialHealth = playerHealth.CurrentHealth;
            hitboxes.DeliverHit(player, body.position, Vector2.left, 0.06f, 1);
            float healthAfterFirstHit = playerHealth.CurrentHealth;
            hitboxes.DeliverHit(player, body.position, Vector2.left, 0.06f, 6, AttackHitSource.BossMissile);
            Check(healthAfterFirstHit < initialHealth && playerHealth.CurrentHealth == healthAfterFirstHit,
                "Only the first hit is accepted during damage immunity");
            playerHealth.ResetHealth();
            hitboxes.DeliverHit(player, body.position, Vector2.left, 0.06f, 6, AttackHitSource.BossMissile);
            Check(playerHealth.CurrentHealth < initialHealth, "A missile outside damage immunity applies damage");
            hitStop.enabled = true;
            bossBody.position += Vector2.up * 3f;
            hitStop.StopFor(0.12f);
            boss.TryTakeDamage(boss.MaxHealth);
            Check(encounter.CurrentPhase == Boss1Encounter.Phase.Defeat && BossProgress.IsCleared(Arena) &&
                Object.FindFirstObjectByType<BossClearMenu>() == null && !boss.TryTakeDamage(1f),
                "Defeat saves progress immediately and delays the result menu");
            Check(BossProgress.GetStars(Arena) == (BossStars.FastClear | BossStars.LowHits),
                "Two accepted hits including a missile earn the time and low-hit stars");

            var camera = Object.FindFirstObjectByType<CityCameraFollow>().ViewCamera;
            float combatSize = camera.orthographicSize;
            var art = boss.GetComponent<Boss1SlamSpriteVisual>();
            var frames = new HashSet<string>();
            bool sawZoom = false;
            bool sawSlowMotion = false;
            bool sawExplosion = false;
            await Until(() =>
            {
                sawZoom |= camera.orthographicSize < combatSize * 0.9f;
                sawSlowMotion |= Mathf.Approximately(Time.timeScale, scale * 0.3f) && !player.enabled;
                var sprite = art.BodyRenderer?.sprite;
                if (sprite != null) frames.Add(sprite.name);
                var blast = encounter.transform.Find("Boss Defeat Explosions/Boss Core Explosion")?.GetComponent<SpriteRenderer>();
                sawExplosion |= blast != null && blast.enabled && blast.sprite != null;
                return encounter.CurrentPhase == Boss1Encounter.Phase.Cleared;
            });
            var result = Object.FindFirstObjectByType<BossClearMenu>();
            Check(result != null && Time.timeScale == 0f && !player.enabled, "The result pauses gameplay");
            bool presentationReset = Mathf.Approximately(camera.orthographicSize, combatSize) &&
                !bossBody.simulated && Mathf.Abs(boss.transform.position.y - 0.02f) < 0.08f;
            Check(result.GetComponentsInChildren<BossStarIcon>().Select(star => star.Earned).SequenceEqual(new[] { true, true, false }),
                "The result shows the current attempt's stars");
            result.ReturnToLobby();
            await Until(() => SceneManager.GetActiveScene().name == "Lobby");
            await NextFrame();
            await NextFrame();
            Check(Mathf.Approximately(Time.timeScale, scale), "Leaving the clear menu restores gameplay speed");
            EffectorMenu.ShowBosses();
            menu = Object.FindFirstObjectByType<EffectorMenu>();
            Check(menu.transform.Find("InventoryViewport/InventoryGrid/Boss_0/State").GetComponent<TMP_Text>().text == "클리어", "Returning to lobby displays the saved clear status");
            Check(menu.transform.Find("Details/Objectives").GetComponentsInChildren<BossStarIcon>()
                .Select(star => star.Earned).SequenceEqual(new[] { true, true, false }), "The boss detail shows the saved objectives");
            Check(menu.transform.Find("InventoryViewport/InventoryGrid/Boss_0").GetComponentsInChildren<BossStarIcon>()
                .Select(star => star.Earned).SequenceEqual(new[] { true, true, false }), "The boss card shows the saved stars");
            BossProgress.MarkCleared(Arena, BossStars.NoMissileHits);
            BossProgress.MarkCleared(Arena);
            Check(BossProgress.GetStars(Arena) == BossStars.All, "Later clears add stars and preserve earlier goals");
            Check(presentationReset, "Results open after the airborne boss settles and encounter framing is restored");
            Check(sawZoom && sawSlowMotion && sawExplosion &&
                frames.IsSupersetOf(new[] { "Recoil", "Stagger", "Kneel", "Collapsed" }),
                "The defeat sequence plays all four sprites, the camera zoom, slow motion, and the core explosion. " +
                $"Observed zoom={sawZoom}, slow motion={sawSlowMotion}, core explosion={sawExplosion}, sprites={string.Join(", ", frames)}");
            success = true;
        }
        catch (Exception error)
        {
            results.Add(error.ToString());
            Debug.LogException(error);
        }
        finally
        {
            if (menu != null && menu.gameObject.activeSelf) menu.Close();
            InputSystem.RemoveDevice(keyboard);
            settings.editorInputBehaviorInPlayMode = previousEditorInput;
            settings.backgroundBehavior = previousBackground;
            Application.runInBackground = previousRunInBackground;
            for (int i = 0; i < keys.Length; i++)
            {
                if (hadSave[i]) PlayerPrefs.SetInt(keys[i], saves[i]); else PlayerPrefs.DeleteKey(keys[i]);
            }
            PlayerPrefs.Save();
            Directory.CreateDirectory("Temp/BossSelection");
            string report = (success ? "PASS: " : "FAIL: ") + results.Count + " boss selection play checks.\n" + string.Join("\n", results);
            File.WriteAllText("Temp/BossSelection/play-results.txt", report);
            Debug.Log(report);
            EditorApplication.isPlaying = false;
        }
    }
}
