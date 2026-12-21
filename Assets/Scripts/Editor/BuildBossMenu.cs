using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class BuildBossMenu
{
    public const string PrefabPath = "Assets/Resources/UI/BossSelectionMenu.prefab";

    [MenuItem("Tools/Guitar Hero/Build Boss Menu")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before building the boss menu.");
        var lobby = SceneManager.GetSceneByPath("Assets/Scenes/Lobby.unity");
        if (lobby.isLoaded && lobby.isDirty) throw new InvalidOperationException("Save the lobby before building the boss menu.");
        var portrait = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Characters/Boss1/Animations/Sprites/Idle/Idle.png");
        var boss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Boss1.prefab").GetComponent<Boss1Health>();
        var boss2 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Boss2/Prefabs/Boss2.prefab").GetComponent<Boss2Combat>();
        var boss2Portrait = AssetDatabase.LoadAllAssetsAtPath("Assets/Characters/Boss2/Sprites/Idle/idle.png")
            .OfType<Sprite>().First();
        var entries = new[]
        {
            new EffectorMenu.BossEntry
            {
                displayName = boss.DisplayName,
                subtitle = "중장갑 전투 병기",
                location = "공장",
                description = "미사일 포격과 강력한 돌진으로\n빈틈을 압박하는 중장갑 병기.",
                difficulty = 2,
                objectives = new[]
                {
                    $"{Boss1Encounter.StarTimeLimitSeconds / 60}분 이내에 처치",
                    $"보스에게 {Boss1Encounter.StarMaxHits}회 이하로 피격",
                    "미사일에 한 번도 맞지 않기"
                },
                portrait = portrait,
                flipPortrait = true,
                sceneName = "Boss01_Arena"
            },
            new EffectorMenu.BossEntry
            {
                displayName = boss2.DisplayName,
                subtitle = Boss2Combat.Epithet,
                location = "공사 현장",
                description = "긴 팔다리와 관절형 꼬리로\n날렵한 연격을 날리는 특수 기동형 로봇",
                difficulty = 3,
                objectives = new[]
                {
                    "3분 이내에 처치",
                    "보스에게 3회 이하로 피격",
                    "점프를 하지 않고 처치 (스킬로 공중에 뜨는 것은 가능)"
                },
                portrait = boss2Portrait,
                sceneName = "SteelFrame_Backdrop"
            }
        };
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Effector/EffectorFont.asset");
        if (font == null) throw new Exception("Missing shared menu font.");
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("BossSelectionMenu", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, preview);
            root.AddComponent<EffectorMenu>().BuildBossLayout(entries, font,
                AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
            if (!saved) throw new Exception("Could not save boss selection prefab.");
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }

        bool opened = !lobby.isLoaded;
        if (opened) lobby = EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity", OpenSceneMode.Additive);
        try
        {
            var objects = lobby.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Transform>(true)).ToArray();
            var board = objects.Select(x => x.GetComponent<LobbyInteraction>()).First(x => x != null &&
                new SerializedObject(x).FindProperty("sceneToLoad").stringValue == "Boss01_Arena");
            var settings = new SerializedObject(board);
            settings.FindProperty("opensBossMenu").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var menu = objects.Select(x => x.GetComponent<EffectorMenu>()).FirstOrDefault(x => x != null && x.IsBossMenu);
            if (menu == null)
                menu = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), lobby))
                    .GetComponent<EffectorMenu>();
            menu.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu.gameObject);
            EditorSceneManager.MarkSceneDirty(lobby);
            if (!EditorSceneManager.SaveScene(lobby)) throw new Exception("Could not save the lobby.");
        }
        finally { if (opened) EditorSceneManager.CloseScene(lobby, true); }
        AssetDatabase.SaveAssets();
        Debug.Log("Built boss selection: three-column portraits, shared menu controls and lobby board connection.");
    }

    public static void WritePreviews()
    {
        foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(2560, 1080), new Vector2Int(1920, 1440) })
            WritePreview(size.x, size.y);
    }

    private static void WritePreview(int width, int height)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var target = new RenderTexture(width, height, 24);
        var prior = RenderTexture.active;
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
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Temp/BossSelection");
                File.WriteAllBytes($"Temp/BossSelection/preview-{width}x{height}.png", image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
        }
        finally
        {
            RenderTexture.active = prior;
            EditorSceneManager.ClosePreviewScene(scene);
            Object.DestroyImmediate(target);
        }
    }
}
