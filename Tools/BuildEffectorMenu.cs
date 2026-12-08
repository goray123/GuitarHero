// unity command script run --project-path . -- --file Tools/BuildEffectorMenu.cs --entry BuildEffectorMenu.Run
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildEffectorMenu
{
    public static string PlaceInLobby()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before editing the scene.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Lobby.unity") throw new Exception("Open the lobby scene first.");
        const string path = "Assets/Resources/Effector/EffectorMenu.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            contents.transform.Find("ScreenDimmer").GetComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, .8f);
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        var menu = UnityEngine.Object.FindObjectsByType<EffectorMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(x => !x.IsSkillMenu && !x.IsBossMenu);
        if (menu == null)
            menu = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene)).GetComponent<EffectorMenu>();
        menu.gameObject.name = "EffectorMenu";
        menu.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(menu.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save the lobby scene.");
        Selection.activeGameObject = menu.gameObject;
        return "Saved inactive EffectorMenu in the lobby hierarchy, with 80% background opacity.";
    }

    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before rebuilding the prefab.");
        const string iconPath = "Assets/Resources/Effector/DelayPedal.png";
        AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(iconPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
        var icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Effector/EffectorFont.asset");
        var panel = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        if (icon == null || font == null || panel == null) throw new Exception("Missing menu art or font.");
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("EffectorMenu", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, preview);
            var menu = root.AddComponent<EffectorMenu>();
            menu.BuildLayout(icon, font, panel);
            menu.EnsureEffectorChoices();
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Effector/EffectorMenu.prefab", out bool saved);
            if (!saved) throw new Exception("Could not save the effector menu prefab.");
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        return "Saved four effectors: six-column grid, blue focus, equipped slot, details and equip toggle.";
    }
}
