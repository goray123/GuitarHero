// ./Tools/ValidateCombatFeel.ps1 -Suite GuitarSpin
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class GuitarSpinValidation
{
    private const string Pending = "GuitarSpinValidation.Pending";
    private static readonly List<string> Results = new List<string>();
    private static FieldInfo Field(object owner, string name) => owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    private static T Get<T>(object owner, string name) => (T)Field(owner, name).GetValue(owner);
    private static void Set(object owner, string name, object value) => Field(owner, name).SetValue(owner, value);
    private static object Call(object owner, string name, params object[] args) =>
        owner.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, args);
    private static void Check(bool condition, string message) => Results.Add((condition ? "PASS: " : "FAIL: ") + message);
    private static void Near(float actual, float expected, string message) =>
        Check(Mathf.Abs(actual - expected) < 0.001f, message + " (actual " + actual + ", expected " + expected + ")");

    static GuitarSpinValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            RunChecks();
        };
    }

    public static void Run()
    {
        Application.runInBackground = true;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Keys(Keyboard keyboard, params Key[] keys)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        InputSystem.Update();
    }

    private static GuitarSpinValidationTarget Target(string name, Vector2 position, bool duplicate = false)
    {
        var target = new GameObject(name, typeof(BoxCollider2D)).AddComponent<GuitarSpinValidationTarget>();
        target.transform.position = position;
        target.GetComponent<BoxCollider2D>().size = Vector2.one * 0.2f;
        target.GetComponent<BoxCollider2D>().isTrigger = true;
        if (duplicate)
        {
            var child = new GameObject("Second Collider", typeof(BoxCollider2D));
            child.transform.SetParent(target.transform, false);
            child.GetComponent<BoxCollider2D>().size = Vector2.one * 0.2f;
            child.GetComponent<BoxCollider2D>().isTrigger = true;
        }
        return target;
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

    private static async void RunChecks()
    {
        int exitCode = 0;
        bool hadSkills = PlayerPrefs.HasKey(SkillEquipment.SaveKey);
        int savedSkills = PlayerPrefs.GetInt(SkillEquipment.SaveKey);
        Keyboard keyboard = null;
        var previousBackground = InputSystem.settings.backgroundBehavior;
        var previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        try
        {
            PlayerPrefs.SetInt(SkillEquipment.SaveKey, 5);
            await NextFrame();
            Physics2D.simulationMode = SimulationMode2D.Script;
            // 헤드리스 에디터에는 포커스를 줄 Game View가 없다.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            var floor = new GameObject("Floor", typeof(BoxCollider2D));
            floor.transform.position = new Vector2(0f, -0.5f);
            floor.GetComponent<BoxCollider2D>().size = new Vector2(40f, 1f);
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
            var movement = player.GetComponent<PlayerMovement>();
            var body = player.GetComponent<Rigidbody2D>();
            var spin = player.GetComponent<PlayerGuitarSpin>();
            var visual = player.GetComponent<PlayerGuitarSpinVisual>();
            var health = player.GetComponent<PlayerHealth>();
            var attack = player.GetComponent<PlayerAttack>();
            var chord = player.GetComponent<PlayerChordStrike>();
            var rhythm = player.GetComponent<PlayerRhythmGauge>();
            player.GetComponent<PlayerHitStop>().enabled = false;
            player.GetComponent<PlayerRhythmGaugeUI>().enabled = false;
            Check(spin != null && visual != null, "Player prefab includes the skill and visual");
            var frames = Get<Sprite[]>(visual, "spinFrames");
            Check(frames.Length == 4 && Array.TrueForAll(frames, frame => frame != null &&
                AssetDatabase.GetAssetPath(frame) == "Assets/Characters/Player/PC_MainSheet.png"),
                "Every spin pose uses the current guitarist, with no legacy ninja sprites");
            Near(Get<float>(spin, "maximumDuration"), 5f, "Maximum duration is 5 seconds");
            Near(Get<float>(spin, "cooldownTime"), 20f, "Cooldown is 20 seconds after ending");
            Near(Get<float>(spin, "hitInterval"), 0.5f, "Tick interval is 0.5 seconds");
            body.position = new Vector2(0f, 2f);
            for (int i = 0; i < 120; i++)
            {
                Call(movement, "UpdateMovement", Time.time);
                Physics2D.Simulate(Time.fixedDeltaTime);
            }
            Check(movement.IsOnGround, "Validation player settles onto bare floor");
            Vector2 origin = spin.Center;
            var left = Target("Left", origin + Vector2.left, true);
            var right = Target("Right", origin + Vector2.right);
            var outside = Target("Outside", origin + Vector2.right * 3f);
            Physics2D.SyncTransforms();
            Keys(keyboard, Key.S);
            Check(spin.BlocksActions && !spin.IsSpinning, "Real S press reserves skill before the physics step");
            float start = Time.time;
            float expectedDamage = attack.BasicAttackDamage * 0.5f;
            Call(spin, "UpdateSpin", start);
            Check(spin.IsSpinning, "Holding S starts channel on ground");
            Near(left.TotalDamage, expectedDamage, "Left target takes one tick despite two colliders");
            Near(right.TotalDamage, expectedDamage, "Right target takes the same tick");
            Near(outside.TotalDamage, 0f, "Outside target takes no damage");
            Near(health.CurrentHealth, health.MaxHealth, "Spin never damages its owner");
            Near(rhythm.CurrentGauge, 2f * expectedDamage * 9.375f, "Successful skill ticks award rhythm based on damage to each target");
            Call(spin, "UpdateSpin", start + 0.49f);
            Near(left.TotalDamage, expectedDamage, "No damage between ticks");
            Call(spin, "UpdateSpin", start + 0.5f);
            Near(left.TotalDamage, 2f * expectedDamage, "Next tick damages each target once again");
            Set(rhythm, "currentGauge", 750f);
            Call(spin, "UpdateSpin", start + 1f);
            Near(left.TotalDamage, 3f * expectedDamage, "Fever leaves skill damage unchanged");

            Keys(keyboard, Key.S, Key.RightArrow, Key.Z, Key.C, Key.X, Key.D, Key.DownArrow);
            Call(movement, "Update");
            Call(movement, "UpdateMovement", Time.time);
            Call(attack, "UpdateAttack", Time.time);
            Call(chord, "UpdateSkill", Time.time);
            Check(!Get<bool>(movement, "jumpRequested") && !Get<bool>(movement, "slideRequested") &&
                !movement.IsSliding && !movement.IsCrouching, "Jump, dash and crouch are blocked during spin");
            Check(!attack.IsAttacking && !Get<bool>(attack, "attackRequested") && !chord.BlocksActions,
                "Basic attacks are blocked during spin");
            Near(body.linearVelocity.x, Get<float>(movement, "moveSpeed") * 0.5f, "Sideways movement runs at 50 percent");
            Near(body.linearVelocity.y, 0f, "Jump input cannot launch the player");
            Call(visual, "LateUpdate");
            Check(Get<GameObject>(visual, "visualRoot").activeSelf, "Spin effects appear");
            Near(player.transform.rotation.eulerAngles.z, 0f, "Physics body remains upright");
            await CheckVisuals(player, spin, visual);

            float eventDamage = 0f;
            health.Damaged += hit => eventDamage = hit.Damage;
            health.ResetHealth();
            Check(health.TryTakeDamage(new AttackHit(20f, origin, Vector2.left, 0)), "Incoming hit is accepted during spin");
            Near(health.CurrentHealth, 90f, "20 incoming damage becomes 10 during spin");
            Near(eventDamage, 10f, "Damage event reports the reduced amount");
            Check(!health.TryTakeDamage(20f), "Existing post-hit invulnerability still prevents duplicate damage");
            Check(spin.IsSpinning, "Nonlethal damage does not cancel channel");
            Call(visual, "LateUpdate");
            var feedback = player.GetComponent<PlayerDamageEffects>();
            Call(feedback, "LateUpdate");
            var flash = Get<SpriteRenderer>(feedback, "flashSprite");
            Check(flash.enabled && flash.sprite == visual.BodyRenderer.sprite &&
                Quaternion.Angle(flash.transform.rotation, visual.BodyRenderer.transform.rotation) < 0.001f,
                "Incoming damage flashes the current spinning pose and rotation");
            Call(feedback, "StopFlash");
            Call(feedback, "UpdateBlink", 0.15f);
            Call(visual, "LateUpdate");
            Check(player.GetComponent<SpriteRenderer>().forceRenderingOff && !visual.BodyRenderer.enabled,
                "Invulnerability blinking also hides the spinning body");

            Keys(keyboard);
            Check(!spin.IsSpinning && !spin.BlocksActions, "Releasing S stops immediately without another physics step");
            Near(Get<float>(spin, "nextUseTime"), Time.time + 20f, "Release starts the 20 second cooldown");
            Near(spin.DamageTakenMultiplier, 1f, "Release immediately removes damage reduction");
            Call(visual, "LateUpdate");
            Check(!Get<GameObject>(visual, "visualRoot").activeSelf, "Release hides spin effects");
            Check(player.GetComponent<SpriteRenderer>().enabled, "Release restores normal character rendering");
            Check(player.GetComponent<SpriteRenderer>().forceRenderingOff,
                "Ending spin preserves active invulnerability blinking instead of overriding it");
            Call(movement, "UpdateMovement", Time.time);
            Call(attack, "UpdateAttack", Time.time);
            Check(!movement.IsSliding && !attack.IsAttacking && !chord.BlocksActions,
                "Blocked inputs do not activate after release");
            health.ResetHealth();
            health.TryTakeDamage(20f);
            Near(health.CurrentHealth, 80f, "Damage outside spin remains unmodified");
            Keys(keyboard, Key.S);
            Check(!spin.BlocksActions, "S cannot restart during cooldown");
            Keys(keyboard);
            Set(spin, "nextUseTime", 0f);
            Keys(keyboard, Key.S);
            Call(spin, "UpdateSpin", start);
            Check(spin.IsSpinning, "Fresh press starts again after cooldown");
            Call(spin, "UpdateSpin", start + 5f);
            Check(!spin.IsSpinning, "Holding S ends at maximum duration");
            Near(Get<float>(spin, "nextUseTime"), start + 25f, "Maximum duration starts cooldown at its end");
            Set(spin, "nextUseTime", 0f);
            Call(spin, "UpdateSpin", start + 20f);
            Check(!spin.BlocksActions, "Continued hold cannot automatically start another channel");

            Keys(keyboard);
            body.position = new Vector2(0f, 8f);
            Physics2D.SyncTransforms();
            Physics2D.Simulate(Time.fixedDeltaTime);
            Keys(keyboard, Key.S);
            Call(spin, "UpdateSpin", Time.time);
            Check(!spin.BlocksActions, "Airborne S press cannot start or reserve the skill");
            body.position = new Vector2(0f, 0.9f);
            body.linearVelocity = Vector2.zero;
            Keys(keyboard);
            for (int i = 0; i < 60; i++) Physics2D.Simulate(Time.fixedDeltaTime);
            Check(movement.IsOnGround, "Player lands for cancellation checks");
            Keys(keyboard, Key.A);
            Keys(keyboard, Key.A, Key.S);
            Check(chord.BlocksActions && !spin.BlocksActions, "S cannot interrupt an A skill request");
            chord.enabled = false;
            chord.enabled = true;
            Keys(keyboard);
            Keys(keyboard, Key.S);
            Call(spin, "UpdateSpin", Time.time);
            Check(spin.IsSpinning, "Channel starts before focus-loss check");
            Call(spin, "OnApplicationFocus", false);
            Check(!spin.BlocksActions && spin.DamageTakenMultiplier == 1f, "Focus loss removes channel and protection");
            Keys(keyboard);
            Set(spin, "nextUseTime", 0f);
            Keys(keyboard, Key.S);
            Call(spin, "UpdateSpin", Time.time);
            health.ResetHealth();
            health.TryTakeDamage(1000f);
            Check(health.IsDead && !spin.BlocksActions, "Lethal damage immediately ends channel");
            Keys(keyboard);
            health.ResetHealth();
            Set(spin, "nextUseTime", 0f);
            Keys(keyboard, Key.S);
            Call(spin, "UpdateSpin", Time.time);
            Call(visual, "LateUpdate");
            visual.enabled = false;
            Check(player.GetComponent<SpriteRenderer>().enabled && !Get<GameObject>(visual, "visualRoot").activeSelf,
                "Disabling the visual restores the animated character and hides all effects");
            player.GetComponent<SpriteRenderer>().enabled = false;
            visual.enabled = true;
            Call(visual, "LateUpdate");
            visual.enabled = false;
            Check(!player.GetComponent<SpriteRenderer>().enabled, "Cleanup preserves a character that was already hidden");
            player.GetComponent<SpriteRenderer>().enabled = true;
            visual.enabled = true;
            spin.enabled = false;
            Call(visual, "LateUpdate");
            Check(!spin.BlocksActions && spin.DamageTakenMultiplier == 1f, "Disabling skill clears all action locks and protection");
            Keys(keyboard);
            spin.enabled = true;
            Check(!spin.BlocksActions, "Re-enabling never restores a stale channel");
        }
        catch (Exception exception) { Results.Add("FAIL: " + exception); exitCode = 1; }
        finally
        {
            if (hadSkills) PlayerPrefs.SetInt(SkillEquipment.SaveKey, savedSkills);
            else PlayerPrefs.DeleteKey(SkillEquipment.SaveKey);
            PlayerPrefs.Save();
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput;
            if (Results.Exists(result => result.StartsWith("FAIL:"))) exitCode = 1;
            Time.timeScale = 1f;
            Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            string report = string.Join("\n", Results);
            File.WriteAllText(Path.Combine(Application.dataPath, "../guitar-spin-results.txt"), report);
            Debug.Log(report);
            EditorApplication.Exit(exitCode);
        }
    }

    private static async Task CheckVisuals(GameObject player, PlayerGuitarSpin spin, PlayerGuitarSpinVisual visual)
    {
        var source = player.GetComponent<SpriteRenderer>();
        var body = Get<SpriteRenderer>(visual, "body");
        Sprite animatedSprite = source.sprite;
        bool facing = source.flipX;
        Vector3 playerScale = player.transform.localScale;
        Check(!source.enabled && !source.forceRenderingOff && body.enabled, "A separate spinning body leaves the Animator and damage blink state intact");
        Check(player.transform.Find("Guitar Spin Storm/Spinning Guitar") == null,
            "The weapon stays in the character's hands instead of orbiting as a detached prop");
        Camera camera = null;
        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
        {
            foreach (var burst in Object.FindObjectsByType<ElectricHitBurst>(FindObjectsSortMode.None))
                burst.gameObject.SetActive(false);
            camera = new GameObject("Spin Preview", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 1.85f;
            camera.transform.position = (Vector3)spin.Center + Vector3.back * 10f;
            camera.backgroundColor = new Color(0.045f, 0.055f, 0.085f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            var light = new GameObject("Spin Preview Light").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            await NextFrame();
            animatedSprite = source.sprite;
        }
        float turns = Get<float>(visual, "turnsPerSecond");
        float fullWidth = 0f;
        bool firstFlip = false;
        for (int phase = 0; phase < 8; phase++)
        {
            Set(visual, "elapsed", (1f + phase / 8f) / turns - Time.deltaTime);
            Call(visual, "LateUpdate");
            if (phase == 0) { fullWidth = body.transform.lossyScale.x; firstFlip = body.flipX; }
            if (phase == 2) Check(body.transform.lossyScale.x < fullWidth * 0.6f, "Quarter turn foreshortens the body and held guitar");
            if (phase == 4) Check(body.flipX != firstFlip, "Half turn reverses the character's facing");
            if (camera != null) Capture(camera, "spin-phase-" + phase);
        }
        Check(source.sprite == animatedSprite && source.flipX == facing && player.transform.localScale == playerScale,
            "Rotation never replaces the Animator sprite, facing or physics transform");
        var front = Get<Mesh>(visual, "frontMesh");
        var back = Get<Mesh>(visual, "backMesh");
        Check(front.triangles.Length > 0 && back.triangles.Length > 0, "Storm ribbons wrap both in front of and behind the character");
        float widest = 0f;
        bool finite = true;
        foreach (Vector3 point in front.vertices)
        {
            widest = Mathf.Max(widest, Mathf.Abs(point.x));
            finite &= !float.IsNaN(point.x) && !float.IsNaN(point.y) && !float.IsInfinity(point.x) && !float.IsInfinity(point.y);
        }
        Check(finite && widest <= spin.AttackRadius + 0.08f && widest > spin.AttackRadius * 0.9f,
            "Finite storm geometry reaches the actual attack radius without an oversized halo");
        var notes = Get<SpriteRenderer[]>(visual, "notes");
        Check(Array.Exists(notes, note => note.sortingOrder < source.sortingOrder) &&
            Array.Exists(notes, note => note.sortingOrder > source.sortingOrder), "Orbiting notes use depth around the waist");
        Vector3 before = player.transform.position;
        player.transform.position += Vector3.right * 2f;
        Physics2D.SyncTransforms();
        Call(visual, "LateUpdate");
        Check(Vector2.Distance(Get<GameObject>(visual, "visualRoot").transform.position, spin.Center) < 0.001f &&
            Vector3.Distance(body.transform.position, player.transform.position) < 0.001f, "Moving the player carries the body and storm together");
        player.transform.position = before;
        Physics2D.SyncTransforms();
        source.sprite = Get<Sprite[]>(visual, "spinFrames")[0];
        visual.enabled = false;
        Check(source.sprite == Get<Sprite[]>(visual, "spinFrames")[0], "Cleanup preserves the latest Animator sprite instead of restoring a stale frame");
        source.sprite = animatedSprite;
        source.flipX = true;
        player.transform.localScale = new Vector3(1.4f, 0.8f, 1f);
        visual.enabled = true;
        Call(visual, "LateUpdate");
        Set(visual, "elapsed", 0.5f / turns - Time.deltaTime);
        Call(visual, "LateUpdate");
        Check(!body.flipX && source.flipX && body.sprite != null, "Left-facing spin reverses correctly without altering the source facing");
        Near(Get<GameObject>(visual, "visualRoot").transform.lossyScale.x, 1f, "Storm radius remains in world units under a scaled player");
        Near(body.transform.lossyScale.y, 0.8f, "Spinning body preserves the character's original height scale");
        visual.enabled = false;
        player.transform.localScale = playerScale;
        source.flipX = facing;
        Physics2D.SyncTransforms();
        visual.enabled = true;
        Call(visual, "LateUpdate");
    }

    private static void Capture(Camera camera, string name)
    {
        var texture = new RenderTexture(960, 600, 24);
        texture.Create();
        RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = texture;
        var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        image.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath, "../" + name + ".png"), image.EncodeToPNG());
        RenderTexture.active = previous;
        Object.Destroy(image);
        texture.Release();
        Object.Destroy(texture);
    }
}

public class GuitarSpinValidationTarget : Damageable
{
    public float TotalDamage { get; private set; }
    public override bool TryTakeDamage(float damage)
    {
        if (damage <= 0f) return false;
        TotalDamage += damage;
        return true;
    }
}
