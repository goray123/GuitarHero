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
            Check(root.GetComponent<EffectorMenu>().IsSkillMenu, "Saved menu uses skill equipment mode");
            var grid = root.GetComponentInChildren<GridLayoutGroup>();
            Check(grid.constraintCount == 6 && grid.transform.childCount == 3, "Same six-column inventory with three real skills");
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
                var first = (RectTransform)grid.transform.GetChild(0);
                for (int i = 0; i < 3; i++)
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
            for (int i = 0; i < 3; i++)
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

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity");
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

    private static object Call(object owner, string name, params object[] args) =>
        owner.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(owner, args);
    private static bool Requested(object owner) => (bool)owner.GetType().GetField("requested", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(owner);
    private static void Move(MoveDirection direction) => ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,
        new AxisEventData(EventSystem.current) { moveDir = direction }, ExecuteEvents.moveHandler);
    private static void Submit() => ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,
        new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);

    private static async void RunChecks()
    {
        bool hadSave = PlayerPrefs.HasKey(SkillEquipment.SaveKey);
        int saved = PlayerPrefs.GetInt(SkillEquipment.SaveKey);
        EffectorMenu menu = null;
        int exit = 0;
        passed = 0;
        try
        {
            await NextFrame();
            PlayerPrefs.DeleteKey(SkillEquipment.SaveKey);
            Check(SkillEquipment.IsEquipped(0) && SkillEquipment.IsEquipped(1) && !SkillEquipment.IsEquipped(2), "New saves default to A and S");
            PlayerPrefs.SetInt(SkillEquipment.SaveKey, 0);
            Check(!SkillEquipment.TryEquip(-1) && !SkillEquipment.TryEquip(3), "Invalid skill IDs are rejected");
            float scale = Time.timeScale;
            var player = Object.FindFirstObjectByType<PlayerMovement>();
            bool enabled = player.enabled;
            var menus = Object.FindObjectsByType<EffectorMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var sceneMenu = menus.First(x => x.IsSkillMenu);
            var zone = Object.FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.None).First(x => x.name == "연주 스킬 교체 구역");
            zone.Interact();
            menu = Object.FindObjectsByType<EffectorMenu>(FindObjectsSortMode.None).Single();
            Check(menu == sceneMenu && EffectorMenu.BlocksWorldInput, "NPC opens saved skill menu and blocks the world");
            Check(Time.timeScale == 0 && !player.enabled, "Menu pauses and suspends player controls");
            Check(EventSystem.current.currentSelectedGameObject.name == "Skill_A", "Initial focus is the first pick");
            Move(MoveDirection.Up);
            Check(EventSystem.current.currentSelectedGameObject.name == "Back", "Empty equipped slots are skipped");
            Move(MoveDirection.Down);
            Move(MoveDirection.Right); Move(MoveDirection.Right);
            Submit();
            Check(EventSystem.current.currentSelectedGameObject.name == "EquipToggle", "Submitting an owned skill moves focus to the action button");
            Check(SkillEquipment.EquippedCount == 0, "Selecting a skill does not equip it before confirmation");
            Move(MoveDirection.Left);
            Check(EventSystem.current.currentSelectedGameObject.name == "Skill_D", "Left returns to the skill chosen for confirmation");
            Submit();
            Check(menu.transform.Find("Details/Title").GetComponent<TMP_Text>().text == "기타 스핀", "Focus updates skill details");
            Submit();
            Check(SkillEquipment.IsEquipped(2) && SkillEquipment.EquippedCount == 1, "Submit equips selected D skill");
            EventSystem.current.SetSelectedGameObject(menu.transform.Find("InventoryViewport/InventoryGrid/Skill_A").gameObject);
            menu.ToggleEquip();
            Check(SkillEquipment.IsEquipped(0) && SkillEquipment.EquippedCount == 2, "A and D fill two distinct slots");
            EventSystem.current.SetSelectedGameObject(menu.transform.Find("InventoryViewport/InventoryGrid/Skill_S").gameObject);
            Check(menu.transform.Find("EquipToggle/ActionLabel").GetComponent<TMP_Text>().text == "슬롯 가득 참", "Full inventory explains why equip is blocked");
            menu.ToggleEquip();
            Check(!SkillEquipment.IsEquipped(1) && SkillEquipment.EquippedCount == 2, "Third skill cannot be equipped");
            Move(MoveDirection.Up);
            Check(EventSystem.current.currentSelectedGameObject.name == "EquippedSkill1", "Up reaches first equipped slot");
            Move(MoveDirection.Right);
            Check(EventSystem.current.currentSelectedGameObject.name == "EquippedSkill2", "Both equipped slots are navigable");
            menu.ToggleEquip();
            Check(!SkillEquipment.IsEquipped(2) && SkillEquipment.EquippedCount == 1, "Unequip updates state and removes empty-slot focus");
            Check(EventSystem.current.currentSelectedGameObject.name == "Skill_D", "Removing focused equipped slot returns to its owned pick");
            menu.ToggleEquip();
            Check(SkillEquipment.IsEquipped(2) && PlayerPrefs.GetInt(SkillEquipment.SaveKey) == 5, "Equipment persists for the next scene and restart");
            menu.Close();
            Check(!EffectorMenu.IsOpen && !menu.gameObject.activeSelf && Time.timeScale == scale && player.enabled == enabled,
                "Close keeps menu in hierarchy and restores pause and controls");
            await NextFrame();
            zone.Interact();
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
            var effector = menus.First(x => !x.IsSkillMenu);
            EffectorMenu.Show();
            Check(effector.gameObject.activeSelf && !menu.gameObject.activeSelf, "Existing effector entry still opens its own menu");
            Check(EventSystem.current.currentSelectedGameObject.name == "Delay", "Existing effector focus remains intact");
            bool hadEffector = EffectorEquipment.HasEchoPick;
            Submit();
            Check(EventSystem.current.currentSelectedGameObject.name == "EquipToggle" && EffectorEquipment.HasEchoPick == hadEffector,
                "Selecting an owned effector moves to its action without changing equipment");
            effector.Close();
            Directory.CreateDirectory("Temp/SkillMenu");
            File.WriteAllText("Temp/SkillMenu/play-results.txt", "PASS: " + passed + " menu, equipment, navigation and combat checks.");
            Debug.Log("PASS: " + passed + " skill menu play checks.");
        }
        catch (Exception error) { Debug.LogException(error); exit = 1; }
        finally
        {
            if (menu != null && menu.gameObject.activeSelf) menu.Close();
            if (hadSave) PlayerPrefs.SetInt(SkillEquipment.SaveKey, saved);
            else PlayerPrefs.DeleteKey(SkillEquipment.SaveKey);
            PlayerPrefs.Save();
            if (Application.isBatchMode) EditorApplication.Exit(exit);
            else EditorApplication.isPlaying = false;
        }
    }
}
