using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BuildSkillMenu
{
    private const string PrefabPath = "Assets/Resources/Skills/SkillMenu.prefab";

    [MenuItem("Tools/Guitar Hero/Build Skill Menu")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        Directory.CreateDirectory("Assets/Resources/Skills");
        var icons = new[] { SkillEquipment.Icon(SkillEquipment.ChordStrike), SkillEquipment.Icon(SkillEquipment.AirShot),
            SkillEquipment.Icon(SkillEquipment.GuitarSpin),
            SkillEquipment.Icon(SkillEquipment.RockAndRoll) ?? MakeIcon(SkillEquipment.RockAndRoll, "RockAndRoll") };
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("SkillMenu", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, preview);
            root.AddComponent<EffectorMenu>().BuildSkillLayout(icons,
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Effector/EffectorFont.asset"),
                AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
            if (!saved) throw new Exception("Could not save the skill menu.");
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }

        var lobby = SceneManager.GetSceneByPath("Assets/Scenes/Lobby.unity");
        bool opened = !lobby.isLoaded;
        if (opened) lobby = EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity", OpenSceneMode.Additive);
        if (lobby.isDirty) throw new Exception("Save the lobby before rebuilding its skill menu.");
        var objects = lobby.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Transform>(true)).ToArray();
        var zone = objects.First(x => x.name == "연주 스킬 교체 구역").GetComponent<LobbyInteraction>();
        var settings = new SerializedObject(zone);
        settings.FindProperty("opensSkillMenu").boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        var menu = objects.Select(x => x.GetComponent<EffectorMenu>()).FirstOrDefault(x => x != null && x.IsSkillMenu);
        if (menu == null)
            menu = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), lobby))
                .GetComponent<EffectorMenu>();
        menu.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(menu.gameObject);
        EditorSceneManager.MarkSceneDirty(lobby);
        if (!EditorSceneManager.SaveScene(lobby)) throw new Exception("Could not save lobby.");
        if (opened) EditorSceneManager.CloseScene(lobby, true);
        AssetDatabase.SaveAssets();
        Debug.Log("Built skill picks, shared effector layout and inactive lobby skill menu.");
    }

    public static void RunBatch()
    {
        try
        {
            Run();
            SkillMenuValidation.Layout();
            WritePreview(1920, 1080);
            WritePreview(2560, 1080);
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }

    private static Sprite MakeIcon(int skill, string name)
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var outline = new System.Collections.Generic.List<Vector2>();
        var points = new[] { new Vector2(64, 7), new Vector2(10, 91), new Vector2(64, 116), new Vector2(118, 91), new Vector2(64, 7) };
        var handles = new[] { new Vector2(45, 16), new Vector2(10, 55), new Vector2(8, 112), new Vector2(35, 120),
            new Vector2(93, 120), new Vector2(120, 112), new Vector2(118, 55), new Vector2(83, 16) };
        for (int c = 0; c < 4; c++)
            for (int step = 0; step < 24; step++)
            {
                float t = step / 24f, u = 1f - t;
                outline.Add(u * u * u * points[c] + 3 * u * u * t * handles[c * 2] +
                    3 * u * t * t * handles[c * 2 + 1] + t * t * t * points[c + 1]);
            }
        var colors = new[] { new Color32(234, 167, 54, 255), new Color32(65, 192, 214, 255),
            new Color32(181, 117, 232, 255), new Color32(225, 95, 103, 255) };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + .5f, y + .5f);
                bool inside = false;
                float distance = float.MaxValue;
                for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
                {
                    var a = outline[i]; var b = outline[j];
                    if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                    var ab = b - a;
                    distance = Mathf.Min(distance, Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)));
                }
                if (!inside) continue;
                Color fill = Color.Lerp((Color)colors[skill] * .55f, colors[skill], y / 128f);
                fill.a = 1;
                pixels[y * size + x] = distance < 3 ? new Color32(20, 26, 38, 255) :
                    distance < 5 ? (Color32)Color.Lerp(colors[skill], Color.white, .55f) : (Color32)fill;
            }
        texture.SetPixels32(pixels);
        Color ink = new Color32(250, 247, 230, 255);
        if (skill == 0)
        {
            Note(texture, 49, 71, ink); Note(texture, 79, 80, ink);
            Line(texture, 30, 62, 39, 65, 2, ink); Line(texture, 27, 77, 37, 77, 2, ink);
        }
        else if (skill == 1)
        {
            Note(texture, 55, 92, ink);
            foreach (int x in new[] { 41, 64, 87 })
            {
                Line(texture, x, 71, x - 7, 50, 2, ink);
                Line(texture, x - 7, 50, x - 12, 59, 2, ink);
                Line(texture, x - 7, 50, x + 2, 55, 2, ink);
            }
        }
        else if (skill == SkillEquipment.GuitarSpin)
        {
            for (int angle = 25; angle < 315; angle += 3)
            {
                float a = angle * Mathf.Deg2Rad, b = (angle + 3) * Mathf.Deg2Rad;
                Line(texture, 64 + Mathf.Cos(a) * 32, 76 + Mathf.Sin(a) * 26,
                    64 + Mathf.Cos(b) * 32, 76 + Mathf.Sin(b) * 26, 2, ink);
            }
            Line(texture, 90, 86, 96, 89, 3, ink); Line(texture, 96, 89, 97, 98, 3, ink);
            Disc(texture, 55, 65, 10, ink); Disc(texture, 65, 73, 7, ink);
            Line(texture, 59, 69, 78, 90, 3, ink); Line(texture, 76, 88, 81, 94, 4, ink);
            Line(texture, 51, 61, 62, 72, 1, colors[skill]);
        }
        else
        {
            // 기타와 크게 퍼지는 타격선을 픽 안에 배치합니다.
            Disc(texture, 53, 57, 12, ink);
            Disc(texture, 61, 65, 8, ink);
            Line(texture, 58, 62, 80, 86, 4, ink);
            Line(texture, 79, 84, 87, 92, 4, ink);
            Line(texture, 49, 53, 59, 63, 2, colors[skill]);
            Line(texture, 33, 64, 42, 87, 2, ink);
            Line(texture, 42, 87, 59, 99, 2, ink);
            Line(texture, 68, 48, 90, 56, 2, ink);
            Line(texture, 78, 65, 98, 78, 2, ink);
        }
        texture.Apply();
        string path = "Assets/Resources/Skills/" + name + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void Note(Texture2D image, int x, int y, Color color)
    {
        Disc(image, x - 4, y - 12, 5, color);
        Line(image, x, y - 12, x, y + 9, 2, color);
        Line(image, x, y + 9, x + 9, y + 5, 2, color);
    }

    private static void Line(Texture2D image, float x1, float y1, float x2, float y2, int radius, Color color)
    {
        int steps = Mathf.CeilToInt(Vector2.Distance(new Vector2(x1, y1), new Vector2(x2, y2)) * 2);
        for (int i = 0; i <= steps; i++)
            Disc(image, Mathf.RoundToInt(Mathf.Lerp(x1, x2, i / (float)Mathf.Max(1, steps))),
                Mathf.RoundToInt(Mathf.Lerp(y1, y2, i / (float)Mathf.Max(1, steps))), radius, color);
    }

    private static void Disc(Texture2D image, int x, int y, int radius, Color color)
    {
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
                if (dx * dx + dy * dy <= radius * radius && x + dx >= 0 && x + dx < image.width && y + dy >= 0 && y + dy < image.height)
                    image.SetPixel(x + dx, y + dy, color);
    }

    private static void WritePreview(int width, int height)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var target = new RenderTexture(width, height, 24);
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            var canvas = root.GetComponent<Canvas>();
            var cameraObject = new GameObject("PreviewCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.2f, .23f, .28f);
            camera.targetTexture = target;
            camera.scene = scene;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            foreach (var label in root.GetComponentsInChildren<TMP_Text>()) label.ForceMeshUpdate();
            camera.Render();
            var prior = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            Directory.CreateDirectory("Temp/SkillMenu");
            File.WriteAllBytes($"Temp/SkillMenu/preview-{width}x{height}.png", image.EncodeToPNG());
            RenderTexture.active = prior;
            Object.DestroyImmediate(image);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            Object.DestroyImmediate(target);
        }
    }
}
