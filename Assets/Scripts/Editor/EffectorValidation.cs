using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// 빈 로비에서 Run을 실행하면 플레이 검사 후 원래 편집 상태로 돌아온다.
[InitializeOnLoad]
public static class EffectorValidation
{
    private const string Pending = "EffectorValidation.Pending";
    private static readonly List<string> results = new List<string>();
    private static readonly List<GameObject> created = new List<GameObject>();
    private static FieldInfo Field(object owner, string name) => owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    private static void Set(object owner, string name, object value) => Field(owner, name).SetValue(owner, value);
    private static T Get<T>(object owner, string name) => (T)Field(owner, name).GetValue(owner);
    private static object Call(object owner, string name, params object[] args) => owner.GetType()
        .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, args);
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception("FAIL: " + message);
        results.Add("PASS: " + message);
    }
    private static void Near(float value, float expected, string message) =>
        Check(Mathf.Abs(value - expected) < 0.001f, message + " (" + value + ")");

    static EffectorValidation()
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
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("저장된 로비의 편집 모드에서 실행하세요.");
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
        return completion.Task;
    }

    private static void Keys(Keyboard keyboard, params Key[] keys)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        InputSystem.Update();
    }

    private static Boss1Health Target(Vector2 position, float hp = 200f)
    {
        var root = new GameObject("Effector validation target", typeof(BoxCollider2D));
        created.Add(root);
        root.transform.position = position;
        root.GetComponent<BoxCollider2D>().isTrigger = true;
        root.GetComponent<BoxCollider2D>().size = Vector2.one * 0.3f;
        var target = root.AddComponent<Boss1Health>();
        typeof(Boss1Health).GetProperty("CurrentHealth").SetValue(target, hp);
        return target;
    }

    private static void Prime(PlayerEffector effect)
    {
        EffectorEquipment.Unequip();
        EffectorEquipment.Equip(EffectorEquipment.OverdriveId);
        for (int i = 0; i < 3; i++) Check(!effect.RegisterSkillUse(), "Overdrive charge " + (i + 1));
        Check(effect.IsOverdriveReady, "Third use readies the fourth");
    }

    private static async void RunChecks()
    {
        results.Clear();
        created.Clear();
        bool hadEffector = PlayerPrefs.HasKey("Equipment.Effector");
        string savedEffector = EffectorEquipment.EquippedId;
        bool hadSkills = PlayerPrefs.HasKey(SkillEquipment.SaveKey);
        int savedSkills = PlayerPrefs.GetInt(SkillEquipment.SaveKey);
        var background = InputSystem.settings.backgroundBehavior;
        var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        Keyboard keyboard = null;
        float previousScale = Time.timeScale;
        try
        {
            await NextFrame();
            EffectorEquipment.Unequip();
            EffectorMenu.Show();
            var menu = Object.FindObjectsByType<EffectorMenu>(FindObjectsSortMode.None).Single(x => !x.IsSkillMenu && !x.IsBossMenu);
            var grid = menu.GetComponentInChildren<GridLayoutGroup>();
            Check(grid.transform.childCount == 4, "Saved lobby menu lists four effectors");
            Check(menu.transform.Find("EquipToggle") == null, "Effector cards are the only inventory actions");
            for (int i = 0; i < EffectorEquipment.Ids.Length; i++)
            {
                var item = grid.transform.GetChild(i).GetComponent<Button>();
                EventSystem.current.SetSelectedGameObject(item.gameObject);
                Check(!EffectorEquipment.HasEffector, "Focus alone does not equip");
                item.onClick.Invoke();
                Check(EffectorEquipment.EquippedId == EffectorEquipment.Ids[i] &&
                    EventSystem.current.currentSelectedGameObject == item.gameObject, "Equip in one action and retain focus on " + EffectorEquipment.Ids[i]);
                Check(menu.transform.Find("Details/Title").GetComponent<TMP_Text>().text == EffectorEquipment.Name(EffectorEquipment.Ids[i]), "Selected description matches equipment");
                item.onClick.Invoke();
                Check(!EffectorEquipment.HasEffector, "Unequip " + EffectorEquipment.Ids[i]);
            }
            var distortion = grid.transform.GetChild(1).GetComponent<Button>();
            var equippedSlot = menu.transform.Find("EquippedEffector").GetComponent<Button>();
            distortion.onClick.Invoke();
            equippedSlot.onClick.Invoke();
            Check(!EffectorEquipment.HasEffector && EventSystem.current.currentSelectedGameObject == distortion.gameObject,
                "Unequipping from the slot restores focus to the matching item");
            menu.Close();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerPrefs.SetInt(SkillEquipment.SaveKey, 3);
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"), new Vector3(1000f, 50f), Quaternion.identity);
            created.Add(player);
            player.GetComponent<PlayerHitStop>().enabled = false;
            player.GetComponent<PlayerRhythmGaugeUI>().enabled = false;
            var rhythm = player.GetComponent<PlayerRhythmGauge>();
            var effect = player.GetComponent<PlayerEffector>();
            var health = player.GetComponent<PlayerHealth>();
            var movement = player.GetComponent<PlayerMovement>();
            var attack = player.GetComponent<PlayerAttack>();
            var chord = player.GetComponent<PlayerChordStrike>();
            var spin = player.GetComponent<PlayerGuitarSpin>();
            var rockAndRoll = player.GetComponent<PlayerRockAndRoll>();
            var body = player.GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;

            float cooldownEnd = Time.time + 30f;
            Set(movement, "nextSlideTime", cooldownEnd);
            Set(chord, "nextUseTime", cooldownEnd);
            Set(chord, "nextDownwardUseTime", cooldownEnd);
            Set(spin, "nextUseTime", cooldownEnd);
            Set(rockAndRoll, "nextUseTime", cooldownEnd);
            Keys(keyboard, Key.F1);
            Check(movement.SlideCooldownFraction == 0f && chord.GetCooldownRemaining(false) == 0f &&
                chord.GetCooldownRemaining(true) == 0f && spin.CooldownRemaining == 0f && rockAndRoll.CooldownRemaining == 0f,
                "F1 clears all five cooldowns even for unequipped skills");
            Set(chord, "nextUseTime", cooldownEnd);
            Keys(keyboard, Key.F1);
            Check(chord.GetCooldownRemaining(false) > 0f, "Holding F1 does not keep clearing cooldowns");
            Keys(keyboard);
            Keys(keyboard, Key.F1);
            Check(chord.GetCooldownRemaining(false) == 0f, "F1 clears a new cooldown on the next press");
            Keys(keyboard);

            Check(!effect.IsOverdriveReady, "Laboratory overdrive starts off");
            Keys(keyboard, Key.F2);
            Check(!EffectorEquipment.HasOverdrive && effect.IsOverdriveReady && effect.RegisterSkillUse() && effect.RegisterSkillUse(),
                "F2 grants repeated enhancement without equipping Overdrive");
            rhythm.ResetGauge();
            Keys(keyboard, Key.F2);
            Check(effect.IsOverdriveReady, "Overdrive stays on through a life reset and while F2 is held");
            Keys(keyboard);
            Keys(keyboard, Key.F2);
            Check(!effect.IsOverdriveReady && !effect.RegisterSkillUse(), "A second F2 press restores normal Overdrive rules");
            Keys(keyboard);

            EffectorEquipment.Equip(EffectorEquipment.DistortionId);
            var speeds = new[] { .75f, 1f, 1f, 1f };
            var damages = new[] { 1f, 1.125f, 1.25f, 1.5f };
            for (int stage = 0; stage < 4; stage++)
            {
                Call(rhythm, "SetGauge", stage * 250f);
                Near(rhythm.AttackSpeedMultiplier, speeds[stage], "Distortion speed stage " + stage);
                Near(rhythm.DistortionDamageMultiplier, damages[stage], "Distortion damage stage " + stage);
            }
            Call(attack, "StartAttack", Time.time, 0f);
            Near(attack.CurrentAttackDamageMultiplier, 1.5f, "Basic attack snapshots converted damage");
            Call(rhythm, "SetGauge", 700f);
            rhythm.RecordConfirmedDamage(attack.CurrentDamage);
            Near(rhythm.CurrentGauge, 812.5f, "Basic hit rewards the attack's snapshotted 1.5x distortion bonus");
            attack.CancelForSkill();
            var notePrefab = Get<ChordNoteProjectile>(chord, "notePrefab");
            var note = Object.Instantiate(notePrefab, player.transform.position, Quaternion.identity);
            created.Add(note.gameObject);
            note.Launch(player.transform, 1f, 0f, 0f, 0f, 10f, 10f, 5f, ~0, 0, 0);
            Near(Get<float>(note, "damage"), 7.5f, "Projectile receives distortion bonus");
            Call(rhythm, "SetGauge", 500f);
            var noteTarget = Target(body.position + Vector2.right * 10f);
            Call(note, "TryContact", noteTarget.GetComponent<Collider2D>(), (Vector2)noteTarget.transform.position, Vector2.right);
            Near(rhythm.CurrentGauge, 570.3125f, "Note hit rewards the damage snapshotted at launch");
            Object.DestroyImmediate(note.gameObject);

            EffectorEquipment.Equip(EffectorEquipment.FuzzId);
            health.TryTakeDamage(50f);
            for (int stage = 0; stage < 4; stage++)
            {
                Call(rhythm, "SetGauge", stage * 250f);
                var target = Target(body.position + Vector2.right * 10f);
                float beforeHealth = health.CurrentHealth;
                float gauge = rhythm.CurrentGauge;
                effect.RecordHit(target, 10f);
                Call(effect, "AdvanceFuzz", Time.time + 0.125f);
                Check(target.CurrentHealth < 200f && target.CurrentHealth > 195f, "Fuzz applies successive ticks");
                Call(effect, "AdvanceFuzz", Time.time + 0.25f);
                float total = 10f * new[] { .2f, .25f, .33f, .5f }[stage];
                Near(200f - target.CurrentHealth, total, "Fuzz total stage " + stage);
                Near(health.CurrentHealth - beforeHealth, total * .5f, "Fuzz healing stage " + stage);
                Near(rhythm.CurrentGauge, gauge + total * 9.375f, "Fuzz rewards its damage");
            }
            Call(rhythm, "SetGauge", 0f);
            var stacked = Target(body.position + Vector2.right * 12f);
            effect.RecordHit(stacked, 10f);
            effect.RecordHit(stacked, 10f);
            Call(effect, "AdvanceFuzz", Time.time + .25f);
            Near(200f - stacked.CurrentHealth, 4f, "Independent dots stack");
            var almostDead = Target(body.position + Vector2.right * 14f, .1f);
            float beforeOverkill = health.CurrentHealth;
            effect.RecordHit(almostDead, 100f);
            Call(effect, "AdvanceFuzz", Time.time + .25f);
            Near(health.CurrentHealth - beforeOverkill, .05f, "Overkill cannot inflate life steal");
            var cleared = Target(body.position + Vector2.right * 16f);
            effect.RecordHit(cleared, 100f);
            EffectorEquipment.Unequip();
            Call(effect, "AdvanceFuzz", Time.time + 1f);
            Near(cleared.CurrentHealth, 200f, "Unequip clears pending dots");
            health.Heal(float.PositiveInfinity);
            Check(health.CurrentHealth < health.MaxHealth, "Invalid healing is rejected");
            health.Heal(1000f);
            Near(health.CurrentHealth, health.MaxHealth, "Healing clamps to maximum");

            Prime(effect);
            Keys(keyboard, Key.UpArrow, Key.RightArrow);
            Call(movement, "StartSlide", Time.time);
            Check(movement.IsEnhancedSliding && effect.OverdriveUses == 0, "Fourth slide consumes enhancement in midair");
            Vector2 direction = Get<Vector2>(movement, "enhancedSlideDirection");
            Near(direction.x, Mathf.Sqrt(.5f), "Diagonal slide is normalized");
            Check(!health.TryTakeDamage(10f), "Enhanced slide is invulnerable");
            var slideTarget = Target((Vector2)player.GetComponent<Collider2D>().bounds.center + direction * .65f);
            Physics2D.SyncTransforms();
            Call(movement, "DamageSlidePath", direction * 1f);
            Call(movement, "DamageSlidePath", direction * 1f);
            Near(200f - slideTarget.CurrentHealth, attack.BasicAttackDamage, "Slide sweeps fast path and hits each target once");
            var wall = new GameObject("Effector validation wall", typeof(BoxCollider2D));
            created.Add(wall);
            Vector2 slideCenter = player.GetComponent<Collider2D>().bounds.center;
            wall.transform.position = slideCenter + Vector2.right * 1.2f;
            wall.GetComponent<BoxCollider2D>().size = new Vector2(.05f, 6f);
            var behindWall = Target(slideCenter + direction * 2.5f);
            Physics2D.SyncTransforms();
            float permittedDistance = (float)Call(movement, "DamageSlidePath", direction * 3f);
            Check(permittedDistance < 2f, "Thin wall limits enhanced slide travel");
            Near(behindWall.CurrentHealth, 200f, "Slide does not damage enemies behind walls");
            Object.DestroyImmediate(wall);
            movement.CancelForSkill();
            Check(!movement.IsEnhancedSliding, "Cancel ends slide protection");
            Keys(keyboard);

            Prime(effect);
            Set(chord, "nextUseTime", Time.time + 100f);
            Call(chord, "RequestSkill", false);
            Call(chord, "UpdateSkill", Time.time);
            Check(effect.IsOverdriveReady && !chord.BlocksActions, "Rejected cooldown input preserves enhancement");
            Set(chord, "nextUseTime", 0f);
            int notesBefore = Object.FindObjectsByType<ChordNoteProjectile>(FindObjectsSortMode.None).Length;
            Call(chord, "RequestSkill", false);
            Call(chord, "UpdateSkill", Time.time);
            Check(Object.FindObjectsByType<ChordNoteProjectile>(FindObjectsSortMode.None).Length - notesBefore == 8, "Enhanced chord emits eight notes");
            Near(Get<float>(chord, "distance"), Get<float>(chord, "recoilDistance") * 1.5f, "Enhanced chord increases recoil");
            Call(chord, "UpdateSkill", Time.time + 1f);

            Prime(effect);
            Call(attack, "StartAttack", Time.time, 0f);
            Check(attack.IsAttacking, "Attack running before air-shot cancel");
            var existingNotes = new HashSet<ChordNoteProjectile>(Object.FindObjectsByType<ChordNoteProjectile>(FindObjectsSortMode.None));
            Call(chord, "RequestSkill", true);
            Call(chord, "UpdateSkill", Time.time);
            Check(!attack.IsAttacking && effect.OverdriveUses == 0, "Enhanced air shot cancels attack and consumes charge");
            float apex = Get<float>(chord, "startedAt") + Get<float>(chord, "duration");
            float shotInterval = Get<float>(chord, "airShotNoteInterval");
            float aimAngle = Get<float>(chord, "downwardAimAngle");
            float halfSpread = Get<float>(chord, "spreadAngle") * 0.5f;
            int startingNoteCount = existingNotes.Count;
            for (int i = 0; i < 3; i++)
            {
                float fireAt = apex + i * shotInterval;
                Call(chord, "UpdateSkill", fireAt - 0.001f);
                Check(Object.FindObjectsByType<ChordNoteProjectile>(FindObjectsSortMode.None).Length == existingNotes.Count,
                    "Enhanced Air Shot waits until volley " + (i + 1) + " is due");
                Call(chord, "UpdateSkill", fireAt);
                var volley = Object.FindObjectsByType<ChordNoteProjectile>(FindObjectsSortMode.None)
                    .Where(existingNotes.Add).ToArray();
                Check(volley.Length == 3, "Enhanced Air Shot fires three notes in volley " + (i + 1));
                var angles = volley.Select(note =>
                {
                    var path = Get<Vector2[]>(note, "path");
                    Vector2 end = path[path.Length - 1];
                    Check(end.y < 0f && Mathf.Sign(end.x) == Get<float>(chord, "facing"),
                        "Enhanced Air Shot note travels down in the locked aiming direction");
                    Check(Get<bool>(note.GetComponent<ChordNoteVisual>(), "overdrive"), "Volley note uses the Overdrive visual");
                    return Mathf.Atan2(-end.y, Mathf.Abs(end.x)) * Mathf.Rad2Deg;
                }).OrderBy(angle => angle).ToArray();
                for (int lane = 0; lane < angles.Length; lane++)
                    Near(angles[lane], aimAngle + (lane - 1) * halfSpread, "Each volley covers all three aim angles");
                Check(chord.BlocksActions == (i < 2), "Enhanced Air Shot releases movement on the third volley");
            }
            Check(existingNotes.Count - startingNoteCount == 9, "Enhanced Air Shot emits nine notes total");

            Prime(effect);
            PlayerPrefs.SetInt(SkillEquipment.SaveKey, 4);
            Keys(keyboard, Key.A, Key.UpArrow, Key.RightArrow);
            Call(spin, "UpdateSpin", Time.time);
            Check(spin.IsEnhanced, "Enhanced spin starts in midair");
            Near(spin.AttackRadius, Get<float>(spin, "attackRadius") * 1.5f, "Enhanced spin expands attack radius");
            Call(movement, "UpdateMovement", Time.time);
            Near(body.linearVelocity.magnitude, movement.MoveSpeed, "Enhanced spin flies at normal speed diagonally");
            Keys(keyboard);
            Call(spin, "UpdateSpin", Time.time);
            Check(!spin.IsSpinning && effect.OverdriveUses == 0, "Channel release stops once without charging per tick");
            Check(!effect.RegisterSkillUse() && effect.OverdriveUses == 1, "Next cycle begins after enhancement");
            EffectorEquipment.Unequip();
            Check(effect.OverdriveUses == 0, "Equipment change resets charge");
            Prime(effect);
            rhythm.ResetGauge();
            Check(!effect.IsOverdriveReady, "Restart immediately invalidates old charge");
            Check(!effect.RegisterSkillUse() && effect.OverdriveUses == 1, "New life starts a fresh charge cycle");
            Set(health, "invulnerableUntil", 0d);
            health.TryTakeDamage(1000f);
            health.Heal(100f);
            Check(health.IsDead && !effect.RegisterSkillUse(), "Life steal cannot resurrect or charge a dead player");
            results.Add("PASS: all effector checks complete");
        }
        catch (Exception error)
        {
            results.Add("FAIL: " + error);
            Debug.LogException(error);
        }
        finally
        {
            foreach (var menu in Object.FindObjectsByType<EffectorMenu>(FindObjectsSortMode.None)) menu.Close();
            foreach (var root in created) if (root != null) Object.DestroyImmediate(root);
            foreach (var note in Object.FindObjectsByType<ChordNoteProjectile>(FindObjectsSortMode.None))
                if (note.transform.position.x > 900f) Object.DestroyImmediate(note.gameObject);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            EffectorEquipment.Unequip();
            if (hadEffector) PlayerPrefs.SetString("Equipment.Effector", savedEffector); else PlayerPrefs.DeleteKey("Equipment.Effector");
            if (hadSkills) PlayerPrefs.SetInt(SkillEquipment.SaveKey, savedSkills); else PlayerPrefs.DeleteKey(SkillEquipment.SaveKey);
            PlayerPrefs.Save();
            Time.timeScale = previousScale;
            Directory.CreateDirectory("Temp/EffectorValidation");
            File.WriteAllLines("Temp/EffectorValidation/results.txt", results);
            Debug.Log(string.Join("\n", results));
            EditorApplication.isPlaying = false;
        }
    }
}
