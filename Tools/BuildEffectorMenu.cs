// unity command script run --project-path . -- --file Tools/BuildEffectorMenu.cs --entry BuildEffectorMenu.Run
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildEffectorMenu
{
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
            root.AddComponent<EffectorMenu>().BuildLayout(icon, font, panel);
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Effector/EffectorMenu.prefab", out bool saved);
            if (!saved) throw new Exception("Could not save the effector menu prefab.");
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        return "Saved effector menu: six-column grid, blue focus, equipped slot, details and equip toggle.";
    }
}
