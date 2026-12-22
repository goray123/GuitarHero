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
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SkillMenuValidation
{
    private const string Pending = "SkillMenuValidation.Pending";
    private static int passed;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL: " + message);
        passed++;
        Debug.Log("PASS: " + message);
    }

    static SkillMenuValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            RunChecks();
        };
    }

    public static void Layout()
    {
        passed = 0;
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Skills/SkillMenu.prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
            var menu = root.GetComponent<EffectorMenu>();
            Check(menu.IsSkillMenu, "Saved menu uses skill equipment mode");
            var grid = root.GetComponentInChildren<GridLayoutGroup>();
            Check(grid.constraintCount == 6 && grid.transform.childCount == SkillEquipment.SkillCount, "Six-column inventory shows every skill");
            Check(root.transform.Find("EquippedSkill1") != null && root.transform.Find("EquippedSkill2") != null,
                "Exactly two equipped slots are saved");
            Check(Mathf.Approximately(root.transform.Find("ScreenDimmer").GetComponent<Image>().color.a, .8f), "Same 80 percent dimmer");
            root.GetComponent<CanvasScaler>().enabled = false;
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(2560, 1080), new Vector2(1920, 1440) })
            {
                ((RectTransform)root.transform).sizeDelta = size;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
                CheckSkillTags(menu);
                var first = (RectTransform)grid.transform.GetChild(0);
                for (int i = 0; i < SkillEquipment.SkillCount; i++)
                {
                    var cell = (RectTransform)grid.transform.GetChild(i);
                    Check(Vector2.Distance(cell.anchoredPosition, first.anchoredPosition + Vector2.right * i * 216) < .1f,
                        "Skill grid aligns at " + size + ", item " + i);
                    Check(cell.Find("Name").GetComponent<TMP_Text>().text == SkillEquipment.Name(i), "Requested skill name " + i);
                    var name = cell.Find("Name").GetComponent<TMP_Text>();
                    name.ForceMeshUpdate();
                    Check(!name.isTextOverflowing, "Full skill name fits its inventory cell");
                    Check(cell.Find("Icon").GetComponent<Image>().sprite == SkillEquipment.Icon(i), "Distinct pick sprite " + i);
                    Check(cell.Cast<Transform>().Count(x => x.name == "Key") == 1, "One key label per pick");
                }
            }
            for (int i = 0; i < SkillEquipment.SkillCount; i++)
            {
                var image = new Texture2D(2, 2);
                image.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(SkillEquipment.Icon(i))));
                Check(image.width == 128 && image.height == 128 && image.GetPixel(0, 0).a == 0 && image.GetPixel(64, 64).a == 1,
                    "Pick art has a transparent background and solid center: " + i);
                Object.DestroyImmediate(image);
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        Debug.Log("PASS: " + passed + " skill layout and asset checks.");
    }

    private static void CheckSkillTags(EffectorMenu menu)
    {
        string[][] expected =
        {
            new[] { "캔슬", "캔슬 가능", "데미지", "이동" },
            new[] { "캔슬", "데미지", "이동" },
            new[] { "캔슬 가능", "데미지", "방어" },
            new[] { "데미지", "버스트딜" }
        };
        var details = menu.transform.Find("Details");
        var title = (RectTransform)details.Find("Title");
        var description = (RectTransform)details.Find("Description");
        for (int skill = 0; skill < expected.Length; skill++)
        {
            Call(menu, "RefreshSkillTags", skill);
            var row = (RectTransform)details.Find("SkillTags");
            var badges = row.Cast<RectTransform>().ToArray();
            var visible = badges.Where(badge => badge.gameObject.activeSelf).ToArray();
            Check(visible.Select(badge => badge.Find("Label").GetComponent<TMP_Text>().text).SequenceEqual(expected[skill]),
                "The selected skill shows its tag labels in order: " + SkillEquipment.Name(skill));
            Check(badges.Select(badge => badge.GetComponent<Image>().color).Distinct().Count() == 6,
                "All six skill tags have distinct colors");
            Canvas.ForceUpdateCanvases();
            Check(visible.All(badge =>
            {
                var label = badge.Find("Label").GetComponent<TMP_Text>();
                label.ForceMeshUpdate();
                float right = badge.anchoredPosition.x + badge.rect.width;
                float bottom = row.anchoredPosition.y + badge.anchoredPosition.y - badge.rect.height;
                return !label.isTextOverflowing && right <= title.rect.width && bottom >= description.offsetMax.y;
            }), "Skill tags fit above the description: " + SkillEquipment.Name(skill));
        }
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity");
        SessionState.SetBool(Pending, true);
        OpeningPlayMode.EnterCurrentSceneForValidation();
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

    private static object Call(object owner, string name, params object[] args) =>
        owner.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(owner, args);
    private static bool Requested(object owner) => (bool)owner.GetType().GetField("requested", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(owner);
    private static void Move(MoveDirection direction) => ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,
        new AxisEventData(EventSystem.current) { moveDir = direction }, ExecuteEvents.moveHandler);
    private static void Submit() => ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,
        new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);

    private static async Task ChooseLeaderOption(LobbyInteraction leader, string option)
    {
        leader.Interact();
        var dialogue = Object.FindFirstObjectByType<NpcDialogue>();
        Check(dialogue != null && EffectorMenu.BlocksWorldInput && !EffectorMenu.IsOpen,
            "Leader opens dialogue choices and pauses world input");
        var box = dialogue.transform.Find("Dialogue Box");
        var left = box.Find("로봇들에 대해 듣기");
        var right = box.Find("연주스킬교체");
        var greeting = box.GetComponentsInChildren<TMP_Text>().Single(x => x.text == "무슨 일이야? 필요한 게 있으면 말해.");
        Canvas.ForceUpdateCanvases();
        var leftBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(box, left);
        var rightBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(box, right);
        var greetingBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(box, greeting.rectTransform);
        Check(leftBounds.max.x < rightBounds.min.x && Mathf.Approximately(leftBounds.center.y, rightBounds.center.y) &&
            greetingBounds.min.y > leftBounds.max.y, "Leader greeting appears above two side-by-side choices");
        Check(box.GetComponent<Image>().color.a is > 0f and < 1f, "Dialogue panel is translucent");
        await NextFrame();
        box.Find(option).GetComponent<Button>().onClick.Invoke();
        await NextFrame();
    }

    private static void StationSigns(PlayerMovement player)
    {
        var start = player.transform.position;
        try
        {
            foreach (var station in Object.FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.None))
            {
                var sign = station.transform.Find("Station Sign");
                Check(sign.GetComponentInChildren<TMP_Text>(true).color == Color.white &&
                    sign.GetComponentsInChildren<Image>(true).Length == 0, "Station name is white text with no background");
                player.transform.position = station.GetComponent<BoxCollider2D>().bounds.center;
                Call(station, "Update");
                Check(sign.gameObject.activeInHierarchy, "Station sign appears in interaction range");
                player.transform.position = start + Vector3.up * 100f;
                Call(station, "Update");
                Check(!sign.gameObject.activeInHierarchy, "Station sign disappears outside interaction range");
            }
        }
        finally { player.transform.position = start; }
    }

    private static async void RunChecks()
    {
        var previousSkills = SessionValidation.GetSkills();
        EffectorMenu menu = null;
        int exit = 0;
        passed = 0;
        try
        {
            await NextFrame();
            Check(SkillEquipment.IsEquipped(0) && SkillEquipment.IsEquipped(1) && !SkillEquipment.IsEquipped(2), "New sessions default to A and S");
            SessionValidation.SetSkills();
            Check(!SkillEquipment.TryEquip(-1) && !SkillEquipment.TryEquip(SkillEquipment.SkillCount), "Invalid skill IDs are rejected");
            float scale = Time.timeScale;
            var player = Object.FindFirstObjectByType<PlayerMovement>();
            StationSigns(player);
            bool enabled = player.enabled;
            var menus = Object.FindObjectsByType<EffectorMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var sceneMenu = menus.First(x => x.IsSkillMenu);
            var zone = Object.FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.None).First(x => x.name == "연주 스킬 교체 구역");
            await ChooseLeaderOption(zone, "로봇들에 대해 듣기");
            var briefing = Object.FindFirstObjectByType<NpcDialogue>();
            Check(briefing != null && !EffectorMenu.IsOpen &&
                briefing.GetComponentsInChildren<TMP_Text>().Any(x => x.text == "다음  [E]"),
                "First choice starts the robot briefing with E to advance");
            Call(briefing, "Close");
            await NextFrame();
            await ChooseLeaderOption(zone, "연주스킬교체");
            menu = Object.FindObjectsByType<EffectorMenu>(FindObjectsSortMode.None).Single();
            Check(menu == sceneMenu && EffectorMenu.BlocksWorldInput, "NPC opens saved skill menu and blocks the world");
            Check(Time.timeScale == 0 && !player.enabled, "Menu pauses and suspends player controls");
            Check(EventSystem.current.currentSelectedGameObject.name == "Skill_0", "Initial focus is the first pick");
            Move(MoveDirection.Up);
            Check(EventSystem.current.currentSelectedGameObject.name == "Back", "Empty equipped slots are skipped");
            Move(MoveDirection.Down);
            Move(MoveDirection.Right); Move(MoveDirection.Right);
            Check(SkillEquipment.EquippedCount == 0 &&
                menu.transform.Find("Details/Title").GetComponent<TMP_Text>().text == "기타 스핀", "Focus previews a skill without equipping it");
            Check(menu.transform.Find("Details/SkillTags/방어").gameObject.activeSelf &&
                !menu.transform.Find("Details/SkillTags/이동").gameObject.activeSelf, "Focus replaces the visible tags");
            Submit();
            Check(SkillEquipment.IsEquipped(2) && SkillEquipment.Key(2) == "A" &&
                EventSystem.current.currentSelectedGameObject.name == "Skill_2", "One submit equips the skill in A and keeps focus");
            var firstPick = menu.transform.Find("InventoryViewport/InventoryGrid/Skill_0").gameObject;
            ExecuteEvents.Execute(firstPick, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                ExecuteEvents.pointerClickHandler);
            Check(SkillEquipment.Key(0) == "S" && SkillEquipment.EquippedCount == 2, "One click equips a different skill in S");
            Check(menu.transform.Find("EquippedSkill1/EquippedState").GetComponent<TMP_Text>().text.Contains("기타 스핀\nA") &&
                menu.transform.Find("EquippedSkill2/EquippedState").GetComponent<TMP_Text>().text.Contains("코드 스트라이크\nS"),
                "Equipped slots display the assigned keys");
            EventSystem.current.SetSelectedGameObject(menu.transform.Find("InventoryViewport/InventoryGrid/Skill_1").gameObject);
            Check(menu.transform.Find("Details/EquipmentState").GetComponent<TMP_Text>().text == "장착 슬롯 가득 참", "Full inventory explains why equip is blocked");
            Submit();
            Check(!SkillEquipment.IsEquipped(1) && SkillEquipment.EquippedCount == 2, "Third skill cannot be equipped");
            Move(MoveDirection.Up);
            Check(EventSystem.current.currentSelectedGameObject.name == "EquippedSkill1", "Up reaches first equipped slot");
            Move(MoveDirection.Right);
            Check(EventSystem.current.currentSelectedGameObject.name == "EquippedSkill2", "Both equipped slots are navigable");
            Submit();
            Check(!SkillEquipment.IsEquipped(0) && SkillEquipment.EquippedCount == 1, "Unequip updates state and removes empty-slot focus");
            Check(EventSystem.current.currentSelectedGameObject.name == "Skill_0", "Removing focused equipped slot returns to its owned pick");
            Submit();
            Check(SkillEquipment.AtSlot(0) == 2 && SkillEquipment.AtSlot(1) == 0,
                "Equipment keeps the current selection order");
            menu.Close();
            Check(!EffectorMenu.IsOpen && !menu.gameObject.activeSelf && Time.timeScale == scale && player.enabled == enabled,
                "Close keeps menu in hierarchy and restores pause and controls");
            await NextFrame();
            await ChooseLeaderOption(zone, "연주스킬교체");
            Check(menu.gameObject.activeSelf && menu.transform.Find("SkillCount").GetComponent<TMP_Text>().text == "장착 스킬 2 / 2",
                "Reopening restores both equipped skills");
            menu.Close();
            await NextFrame();
            var chord = player.GetComponent<PlayerChordStrike>();
            Call(chord, "RequestSkill", true);
            Check(!Requested(chord), "Unequipped S does not reserve an attack");
            Call(chord, "RequestSkill", false);
            Check(Requested(chord), "Equipped A still reserves its attack");
            chord.enabled = false; chord.enabled = true;
            var spin = player.GetComponent<PlayerGuitarSpin>();
            SkillEquipment.Unequip(2);
            Call(spin, "RequestSpin");
            Check(!Requested(spin) && !(bool)Call(spin, "CanBegin", Time.time), "Unequipped D is rejected at request and activation");
            SkillEquipment.TryEquip(2);
            var effector = menus.Single(x => !x.IsSkillMenu && !x.IsBossMenu);
            var technician = Object.FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.None)
                .Single(x => x.name == "이펙터 교체 구역");
            technician.Interact();
            Check(effector.gameObject.activeSelf && !menu.gameObject.activeSelf, "Pedal technician opens the effector menu");
            Check(EventSystem.current.currentSelectedGameObject.name == "Delay", "Existing effector focus remains intact");
            effector.Close();
            await NextFrame();
            InputSlots(player);
            GuitarHud(player);
            Directory.CreateDirectory("Temp/SkillMenu");
            File.WriteAllText("Temp/SkillMenu/play-results.txt", "PASS: " + passed + " menu, equipment, navigation, combat and guitar HUD checks.");
            Debug.Log("PASS: " + passed + " skill menu play checks.");
        }
        catch (Exception error) { Debug.LogException(error); exit = 1; }
        finally
        {
            if (menu != null && menu.gameObject.activeSelf) menu.Close();
            SessionValidation.SetSkills(previousSkills);
            if (Application.isBatchMode) EditorApplication.Exit(exit);
            else EditorApplication.isPlaying = false;
        }
    }

    private static void GuitarHud(PlayerMovement player)
    {
        var ui = player.GetComponent<PlayerRhythmGaugeUI>();
        var chord = player.GetComponent<PlayerChordStrike>();
        var spin = player.GetComponent<PlayerGuitarSpin>();
        var rock = player.GetComponent<PlayerRockAndRoll>();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var guitar = ((GameObject)typeof(PlayerRhythmGaugeUI).GetField("hudRoot", flags).GetValue(ui)).transform.Find("Guitar");
        var chordTime = typeof(PlayerChordStrike).GetField("nextUseTime", flags);
        var airTime = typeof(PlayerChordStrike).GetField("nextDownwardUseTime", flags);
        var spinTime = typeof(PlayerGuitarSpin).GetField("nextUseTime", flags);
        var rockTime = typeof(PlayerRockAndRoll).GetField("nextUseTime", flags);
        object oldChord = chordTime.GetValue(chord), oldAir = airTime.GetValue(chord), oldSpin = spinTime.GetValue(spin);
        object oldRock = rockTime.GetValue(rock);
        try
        {
            chordTime.SetValue(chord, Time.time + 4f);
            airTime.SetValue(chord, Time.time + 1.5f);
            spinTime.SetValue(spin, Time.time + 3f);
            rockTime.SetValue(rock, Time.time + 15f);
            float[] fractions = { 4f / 7f, 1.5f / 7f, 3f / 20f, .5f };
            string[] times = { "4.0", "1.5", "3.0", "15.0" };
            for (int first = 0; first < SkillEquipment.SkillCount; first++)
                for (int second = 0; second < SkillEquipment.SkillCount; second++)
                {
                    if (first == second) continue;
                    SessionValidation.SetSkills();
                    SkillEquipment.TryEquip(first);
                    SkillEquipment.TryEquip(second);
                    for (int slot = 0; slot < SkillEquipment.Capacity; slot++)
                    {
                        string key = SkillEquipment.SlotKey(slot);
                        int skill = slot == 0 ? first : second;
                        var icon = guitar.Find("Skill " + key).GetComponent<Image>();
                        var cooldown = guitar.Find("Skill Cooldown " + key).GetComponent<Image>();
                        var timer = guitar.Find("Skill Timer " + key).GetComponent<TMP_Text>();
                        timer.ForceMeshUpdate();
                        Check(icon.enabled && icon.sprite == SkillEquipment.Icon(skill), "Guitar " + key + " follows equipped skill " + skill);
                        Check(Mathf.Abs(cooldown.fillAmount - fractions[skill]) < .001f, "Guitar cooldown follows skill rather than slot");
                        Check(timer.enabled && timer.text == times[skill] && !timer.isTextOverflowing, "Guitar timer shows readable remaining seconds");
                        Check(guitar.Find("Skill Key " + key).GetComponent<TMP_Text>().text == key, "Guitar slot shows its input key");
                        Check(cooldown.type == Image.Type.Filled && cooldown.fillMethod == Image.FillMethod.Radial360 &&
                            !cooldown.fillClockwise, "Cooldown reveals the icon clockwise");
                        Check(icon.rectTransform.anchorMin.x > cooldown.rectTransform.anchorMin.x &&
                            icon.rectTransform.anchorMax.x < cooldown.rectTransform.anchorMax.x, "Skill icon stays inside its guitar box");
                    }
                    SkillEquipment.Unequip(first);
                    Check(guitar.Find("Skill A").GetComponent<Image>().sprite == SkillEquipment.Icon(second) &&
                        !guitar.Find("Skill S").GetComponent<Image>().enabled &&
                        !guitar.Find("Skill Timer S").GetComponent<TMP_Text>().enabled &&
                        guitar.Find("Skill Cooldown S").GetComponent<Image>().fillAmount == 0f,
                        "Unequipping moves the remaining skill to A and clears the empty S box");
                    SkillEquipment.Unequip(second);
                }
            SkillEquipment.TryEquip(SkillEquipment.ChordStrike);
            chordTime.SetValue(chord, Time.time - 1f);
            Call(ui, "RefreshCooldowns");
            Check(chord.GetCooldownRemaining(false) == 0f &&
                guitar.Find("Skill Cooldown A").GetComponent<Image>().fillAmount == 0f &&
                !guitar.Find("Skill Timer A").GetComponent<TMP_Text>().enabled,
                "Cooldown completion fully reveals the icon and hides the timer");
            Check(guitar.GetComponentsInChildren<Graphic>().All(x => !x.raycastTarget), "Guitar skills do not block gameplay input");
        }
        finally
        {
            chordTime.SetValue(chord, oldChord);
            airTime.SetValue(chord, oldAir);
            spinTime.SetValue(spin, oldSpin);
            rockTime.SetValue(rock, oldRock);
        }
    }

    private static void InputSlots(PlayerMovement player)
    {
        var previousBackground = InputSystem.settings.backgroundBehavior;
        var previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var chord = player.GetComponent<PlayerChordStrike>();
        var spin = player.GetComponent<PlayerGuitarSpin>();
        var rock = player.GetComponent<PlayerRockAndRoll>();
        var body = player.GetComponent<Rigidbody2D>();
        var attack = player.GetComponent<PlayerAttack>();
        void Keys(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }
        void ResetSkills()
        {
            Keys();
            chord.enabled = false;
            spin.enabled = false;
            rock.enabled = false;
            foreach (var field in new[] { "nextUseTime", "nextDownwardUseTime" })
                typeof(PlayerChordStrike).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(chord, 0f);
            typeof(PlayerGuitarSpin).GetField("nextUseTime", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(spin, 0f);
            typeof(PlayerRockAndRoll).GetField("nextUseTime", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rock, 0f);
            chord.enabled = true;
            spin.enabled = true;
            rock.enabled = true;
        }
        void CheckDive(Key key)
        {
            bool faceLeft = key == Key.S;
            float direction = faceLeft ? -1f : 1f;
            var sprite = player.GetComponent<SpriteRenderer>();
            var animator = player.GetComponent<Animator>();
            var labOverdrive = typeof(PlayerEffector).GetProperty("LabOverdriveEnabled", BindingFlags.Static | BindingFlags.NonPublic);
            bool previousOverdrive = (bool)labOverdrive.GetValue(null);
            Keys(key);
            Check(!rock.BlocksActions, "Rock and Roll rejects input on the ground");
            Keys();
            var previousSimulation = Physics2D.simulationMode;
            int landings = 0;
            void OnLanding(Vector2 point, bool isRockAndRoll) { if (isRockAndRoll) landings++; }
            PlayerHealth MakeTarget(float offset)
            {
                Bounds bounds = player.GetComponent<BoxCollider2D>().bounds;
                var target = new GameObject("Rock and Roll test target");
                target.transform.position = new Vector2(bounds.center.x + offset, bounds.min.y + 0.4f);
                var hurtbox = target.AddComponent<BoxCollider2D>();
                hurtbox.size = Vector2.one * 0.4f;
                hurtbox.isTrigger = true;
                return target.AddComponent<PlayerHealth>();
            }
            var rearTarget = MakeTarget(-direction);
            var frontTarget = MakeTarget(direction);
            var farTarget = MakeTarget(direction * 4f);
            RockAndRollGroundImpact impact = null;
            attack.SlamLanded += OnLanding;
            try
            {
                labOverdrive.SetValue(null, faceLeft);
                Physics2D.simulationMode = SimulationMode2D.Script;
                Call(player, "Update");
                sprite.flipX = faceLeft;
                body.position += Vector2.up * 2f;
                body.linearVelocity = Vector2.up * 5f;
                Physics2D.Simulate(Time.fixedDeltaTime);
                float now = Time.time;
                Keys(key);
                Check(Requested(rock) && !Requested(chord) && !Requested(spin), $"{key} reserves the assigned aerial dive");
                if (key == Key.A) Keys(); // A는 탭, S는 착지까지 누른 채로 검사
                Call(rock, "UpdateDive", now);
                Call(player, "UpdateMovement", now);
                animator.Update(0f);
                Check(rock.IsPresenting && Mathf.Abs(body.linearVelocity.y) < 1f &&
                    animator.GetCurrentAnimatorStateInfo(0).IsName("PlayerRockAndRoll") && sprite.sprite.name == "RockAndRoll_Brace",
                    "Rock and Roll starts with its dedicated aerial windup pose");
                float diveTime = now + 0.16f;
                Call(rock, "UpdateDive", diveTime);
                Call(player, "UpdateMovement", diveTime);
                Check(rock.IsPresenting && body.linearVelocity == Vector2.down * 20f &&
                    rock.CooldownRemaining == 0f && landings == 0 && frontTarget.CurrentHealth == frontTarget.MaxHealth &&
                    rearTarget.CurrentHealth == rearTarget.MaxHealth, "A single press starts the vertical dive without damage in the air");
                Keys(key == Key.A ? Key.S : Key.A, Key.X, Key.Z, Key.C, Key.RightArrow);
                Call(attack, "UpdateAttack", now);
                Check(!Requested(chord) && !Requested(spin) && !attack.IsAttacking && !player.IsSliding,
                    "The dive blocks other actions");
                if (key == Key.S) Keys(Key.S);
                for (int i = 0; i < 20 && !player.IsOnGround; i++)
                {
                    Call(player, "UpdateMovement", diveTime);
                    Physics2D.Simulate(Time.fixedDeltaTime);
                }
                Check(player.IsOnGround, "The dive reaches solid ground through physics");
                float expectedHealth = Mathf.Max(0f, frontTarget.MaxHealth - attack.BasicAttackDamage * 10f);
                Call(rock, "UpdateDive", diveTime);
                Call(rock, "UpdateDive", diveTime);
                Check(landings == 1 && Mathf.Abs(rock.CooldownRemaining - 30.16f) < 0.001f,
                    "Ground contact triggers a single impact and starts the cooldown");
                Check(Mathf.Approximately(frontTarget.CurrentHealth, expectedHealth) &&
                    Mathf.Approximately(rearTarget.CurrentHealth, rearTarget.MaxHealth) &&
                    Mathf.Approximately(farTarget.CurrentHealth, faceLeft ? expectedHealth : farTarget.MaxHealth),
                    "Landing damages only the facing side and Overdrive extends its reach");
                impact = Object.FindFirstObjectByType<RockAndRollGroundImpact>();
                Check(impact != null && (impact.transform.position.x - body.position.x) * direction > 1f &&
                    impact.GetComponentsInChildren<SpriteRenderer>().Count(renderer => renderer.sprite.name == "RockAndRollNotePillar") == 3,
                    "Three red note pillars spawn in front of the player");
                Call(rock, "UpdateDive", now + 1f);
                Check(!rock.BlocksActions, "Landing recovery releases the action lock");
                Keys();
                body.position += Vector2.up;
                body.linearVelocity = Vector2.zero;
                Physics2D.Simulate(Time.fixedDeltaTime);
                Keys(key);
                Check(!Requested(rock), "Cooldown blocks another aerial dive");
                for (int i = 0; i < 30 && !player.IsOnGround; i++)
                    Physics2D.Simulate(Time.fixedDeltaTime);
                Check(player.IsOnGround, "Player returns to the ground for the next slot");
            }
            finally
            {
                labOverdrive.SetValue(null, previousOverdrive);
                Physics2D.simulationMode = previousSimulation;
                attack.SlamLanded -= OnLanding;
                if (impact != null) Object.DestroyImmediate(impact.gameObject);
                Object.DestroyImmediate(rearTarget.gameObject);
                Object.DestroyImmediate(frontTarget.gameObject);
                Object.DestroyImmediate(farTarget.gameObject);
            }
        }
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var floor = GameObject.Find("LobbyGround").GetComponent<BoxCollider2D>();
            body.position += Vector2.up * (floor.bounds.max.y - player.GetComponent<BoxCollider2D>().bounds.min.y + .002f);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            Check(player.IsOnGround, "Player is grounded for real input checks");
            for (int first = 0; first < SkillEquipment.SkillCount; first++)
                for (int second = 0; second < SkillEquipment.SkillCount; second++)
                {
                    if (first == second) continue;
                    SessionValidation.SetSkills();
                    SkillEquipment.TryEquip(first);
                    SkillEquipment.TryEquip(second);
                    Check(SkillEquipment.AtSlot(0) == first && SkillEquipment.AtSlot(1) == second,
                        $"Selection order survives storage: {first}, {second}");
                    foreach (var key in new[] { Key.A, Key.S, Key.D })
                    {
                        ResetSkills();
                        int skill = key == Key.A ? first : key == Key.S ? second : -1;
                        Keys(key);
                        if (skill == SkillEquipment.GuitarSpin)
                        {
                            Check(Requested(spin) && !Requested(chord), $"{key} reserves assigned spin");
                            Call(spin, "UpdateSpin", Time.time);
                            Check(spin.IsSpinning, $"{key} starts and holds spin");
                            var other = key == Key.A ? Key.S : Key.A;
                            Keys(key, other);
                            if (SkillEquipment.AtSlot(key == Key.A ? 1 : 0) == SkillEquipment.ChordStrike)
                            {
                                Call(chord, "UpdateSkill", Time.time);
                                Check(!spin.BlocksActions && chord.BlocksActions && spin.CooldownRemaining > 0f,
                                    "Chord Strike interrupts spin and starts its cooldown");
                            }
                            else
                            {
                                Keys(key);
                                Check(spin.IsSpinning, "Releasing the other slot does not stop spin");
                            }
                            Keys();
                            Check(!spin.BlocksActions, "Releasing the assigned key stops spin");
                        }
                        else if (skill == SkillEquipment.RockAndRoll)
                            CheckDive(key);
                        else if (skill >= 0)
                        {
                            bool downward = (bool)typeof(PlayerChordStrike).GetField("requestedDownward", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(chord);
                            Check(Requested(chord) && !Requested(spin) && downward == (skill == SkillEquipment.AirShot),
                                $"{key} reserves assigned note skill {skill}");
                            Call(chord, "UpdateSkill", Time.time);
                            Check(chord.BlocksActions, $"{key} starts assigned note skill {skill}");
                        }
                        else Check(!chord.BlocksActions && !spin.BlocksActions && !rock.BlocksActions, "D cannot use any skill");
                    }
                    ResetSkills();
                    SkillEquipment.Unequip(first);
                    Check(SkillEquipment.AtSlot(0) == second && SkillEquipment.AtSlot(1) == -1 &&
                        SkillEquipment.Key(first) == "미장착", "Removing A moves the remaining skill to A and leaves S empty");
                    Keys(Key.S);
                    Check(!chord.BlocksActions && !spin.BlocksActions && !rock.BlocksActions, "Empty S slot cannot activate a skill");
                    ResetSkills();
                }
        }
        finally
        {
            Keys();
            chord.enabled = false; chord.enabled = true;
            spin.enabled = false; spin.enabled = true;
            rock.enabled = false; rock.enabled = true;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput;
        }
    }
}
