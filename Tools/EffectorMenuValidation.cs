// Play 모드에서: unity command script run --project-path . -- --file Tools/EffectorMenuValidation.cs --entry EffectorMenuValidation.Run
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

public static class EffectorMenuValidation
{
    private static int passed;
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception("FAIL: " + message);
        passed++;
    }

    private static void Move(MoveDirection direction)
    {
        var system = EventSystem.current;
        ExecuteEvents.Execute(system.currentSelectedGameObject,
            new AxisEventData(system) { moveDir = direction }, ExecuteEvents.moveHandler);
    }

    private static void Submit() => ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,
        new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);

    public static string Layout()
    {
        if (Application.isPlaying) throw new Exception("Run layout validation in Edit mode.");
        passed = 0;
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Effector/EffectorMenu.prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
            root.GetComponent<CanvasScaler>().enabled = false;
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var grid = root.GetComponentInChildren<GridLayoutGroup>();
            var item = grid.transform.GetChild(0).gameObject;
            Check(grid.transform.childCount == 1, "Saved prefab contains exactly one real effector");
            for (int i = 1; i < 13; i++) Object.Instantiate(item, grid.transform);
            foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(2560, 1080), new Vector2(1920, 1440) })
            {
                ((RectTransform)root.transform).sizeDelta = size;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
                var first = (RectTransform)grid.transform.GetChild(0);
                for (int i = 0; i < 13; i++)
                {
                    var cell = (RectTransform)grid.transform.GetChild(i);
                    var expected = first.anchoredPosition + new Vector2((i % 6) * 216, -(i / 6) * 244);
                    Check(Vector2.Distance(cell.anchoredPosition, expected) < .1f, "Six aligned items per row at " + size + ", cell " + i);
                }
                Check(((RectTransform)grid.transform.parent).rect.width >= 1288, "Six columns fit inside the inventory at " + size);
            }
            return "PASS: " + passed + " layout checks with 13 temporary items at 16:9, ultrawide and 4:3";
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
    }

    public static string Run()
    {
        if (!Application.isPlaying || EffectorMenu.IsOpen) throw new Exception("Run in Play mode with the menu closed.");
        passed = 0;
        bool hadSave = PlayerPrefs.HasKey("Equipment.Effector");
        string saved = EffectorEquipment.EquippedId;
        float scale = Time.timeScale;
        var player = Object.FindFirstObjectByType<PlayerMovement>();
        bool movementEnabled = player != null && player.enabled;
        EffectorMenu menu = null;
        var sceneMenu = Object.FindObjectsByType<EffectorMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(x => !x.IsSkillMenu && !x.IsBossMenu);
        try
        {
            EffectorEquipment.Unequip();
            var npc = Object.FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.None)
                .First(x => new UnityEditor.SerializedObject(x).FindProperty("opensEffectorMenu").boolValue);
            npc.Interact();
            menu = Object.FindFirstObjectByType<EffectorMenu>();
            Check(menu != null && EffectorMenu.BlocksWorldInput, "Lobby interaction opens the menu and blocks world input");
            Check(menu == sceneMenu, "Opening reuses the menu saved in the lobby hierarchy");
            Check(Mathf.Approximately(menu.transform.Find("ScreenDimmer").GetComponent<Image>().color.a, .8f),
                "Background dimmer opacity is 80 percent");
            Check(Time.timeScale == 0 && (player == null || !player.enabled), "Menu pauses and suspends player controls");
            var grid = menu.GetComponentInChildren<GridLayoutGroup>();
            var item = grid.GetComponentInChildren<Button>();
            var equipped = menu.transform.Find("EquippedEffector").GetComponent<Button>();
            var action = menu.transform.Find("EquipToggle").GetComponent<Button>();
            var outline = menu.GetComponentsInChildren<RectTransform>().First(x => x.name == "Selection");
            var actionLabel = action.GetComponentInChildren<TMP_Text>();
            Check(grid.constraintCount == 6 && grid.transform.childCount == 1, "Inventory has six columns and only the real delay item");
            Check(EventSystem.current.currentSelectedGameObject == item.gameObject && outline.parent == item.transform,
                "Inventory item receives initial blue focus");
            Check(!equipped.interactable && actionLabel.text == "장착", "Empty equipped slot is skipped and action offers equip");
            Move(MoveDirection.Up);
            Check(EventSystem.current.currentSelectedGameObject.name == "Back", "Up skips an empty equipped slot");
            Move(MoveDirection.Down);
            Submit();
            Check(EventSystem.current.currentSelectedGameObject == action.gameObject && outline.parent == action.transform,
                "Selecting an inventory item reaches equip button and moves the blue border");
            Check(!EffectorEquipment.HasEchoPick, "Moving focus does not equip");
            Submit();
            Check(EffectorEquipment.HasEchoPick && equipped.interactable && actionLabel.text == "해제",
                "Submit equips and updates slot and action label");
            Check(grid.transform.childCount == 1 && item.gameObject.activeSelf, "Equipping keeps the owned item in the list");
            var effect = player == null ? null : player.GetComponent<PlayerEffector>();
            Check(effect == null || effect.IsOn, "Equip activates the existing combat effect");
            Move(MoveDirection.Left);
            Move(MoveDirection.Up);
            Check(EventSystem.current.currentSelectedGameObject == equipped.gameObject && outline.parent == equipped.transform,
                "Up reaches the equipped item");
            Submit();
            Check(EffectorEquipment.HasEchoPick, "Inspecting the equipped item does not unequip it");
            Move(MoveDirection.Right);
            Submit();
            Check(!EffectorEquipment.HasEchoPick && !equipped.interactable && actionLabel.text == "장착",
                "Submit unequips and leaves the inventory item available");
            Check(effect == null || !effect.IsOn, "Unequip disables the combat effect");
            Move(MoveDirection.Left);
            Check(EventSystem.current.currentSelectedGameObject == item.gameObject, "Left returns from action to inventory");
            var hud = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Equipped Effector");
            Check(EffectorEquipment.EchoIcon != null && (hud == null || hud.sprite == EffectorEquipment.EchoIcon),
                "Menu and combat HUD use the generated delay pedal sprite");
            menu.Close();
            Check(!EffectorMenu.IsOpen && Mathf.Approximately(Time.timeScale, scale) &&
                (player == null || player.enabled == movementEnabled), "Closing restores time and player control");
            Check(menu != null && !menu.gameObject.activeSelf, "Closing keeps the inactive menu in the hierarchy");
            return "PASS: " + passed + " menu, focus, navigation, equipment, combat and close checks";
        }
        finally
        {
            if (menu != null && menu.gameObject.activeSelf) menu.Close();
            if (saved == EffectorEquipment.EchoPickId) EffectorEquipment.EquipEcho();
            else EffectorEquipment.Unequip();
            if (hadSave) PlayerPrefs.SetString("Equipment.Effector", saved);
            else PlayerPrefs.DeleteKey("Equipment.Effector");
            PlayerPrefs.Save();
        }
    }
}
