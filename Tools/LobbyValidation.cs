// Unity CLI: script run --file Tools/LobbyValidation.cs --entry LobbyValidation.Run
// 편집 모드에서 저장된 연결만 확인하며 Play 모드를 시작하지 않는다.
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class LobbyValidation
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL: " + message);
        Debug.Log("PASS: " + message);
    }

    public static string Run()
    {
        Check(!EditorApplication.isPlaying, "Validation stays in Edit mode");
        Check(SceneManager.GetActiveScene().path == "Assets/Scenes/Lobby.unity", "Lobby scene is open");
        var player = Object.FindFirstObjectByType<PlayerMovement>();
        var dummy = Object.FindFirstObjectByType<TrainingDummy>();
        Check(player != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(player) == "Assets/Prefabs/Player.prefab",
            "Lobby uses the existing player prefab");
        Check(dummy != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(dummy) == "Assets/Prefabs/TrainingDummy.prefab",
            "Lobby uses the existing training dummy prefab");
        var zones = Object.FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.None).OrderBy(x => x.transform.position.x).ToArray();
        Check(zones.Length == 3 && zones[0].name == "연주 스킬 교체 구역" && zones[1].name == "의뢰 게시판 구역" && zones[2].name == "이펙터 교체 구역",
            "Skills, board and effector follow the reference order");
        Check(dummy.transform.position.x < player.transform.position.x && player.transform.position.x < zones[0].transform.position.x,
            "Training area is left of the initial player spawn");
        var ground = GameObject.Find("LobbyGround").GetComponent<BoxCollider2D>();
        float floorY = ground.bounds.max.y;
        for (int i = 0; i < zones.Length; i++)
        {
            var settings = new SerializedObject(zones[i]);
            var area = zones[i].GetComponent<BoxCollider2D>();
            var art = zones[i].GetComponentInChildren<SpriteRenderer>();
            var sign = zones[i].GetComponentInChildren<TMP_Text>(true);
            string name = settings.FindProperty("interactionName").stringValue;
            Check(area.isTrigger && sign != null && sign.text == name, "Each clickable station has a matching label and does not block movement");
            Check(art != null && art.sprite != null && AssetDatabase.GetAssetPath(art.sprite) == "Assets/Environment/Lobby/WorkshopStations.png" &&
                Mathf.Abs(art.bounds.min.y - floorY) < .02f && area.OverlapPoint(art.bounds.center) &&
                area.OverlapPoint(sign.transform.position), "Station art stands on the floor and its sign and sprite share the click area");
            Check(settings.FindProperty("sceneToLoad").stringValue == (i == 1 ? "Boss01_Arena" : ""),
                "Only the board keeps the boss arena reference");
            Check(settings.FindProperty("opensBossMenu").boolValue == (i == 1),
                "Only the board opens boss selection");
            Check(!settings.FindProperty("allowUpArrow").boolValue &&
                (settings.FindProperty("allowEKey").boolValue || settings.FindProperty("opensSkillMenu").boolValue || settings.FindProperty("opensEffectorMenu").boolValue),
                "Lobby interactions use nearby E and pointer input");
        }
        var enabledScenes = EditorBuildSettings.scenes.Where(x => x.enabled).ToArray();
        Check(enabledScenes.Length >= 2 && enabledScenes[0].path == "Assets/Scenes/Opening.unity" &&
            enabledScenes[1].path == "Assets/Scenes/Lobby.unity" &&
            enabledScenes.Any(x => x.path == "Assets/Scenes/Boss01_Arena.unity"),
            "Build starts at the opening and includes the lobby and boss arena");
        var follow = Object.FindFirstObjectByType<CityCameraFollow>();
        var cameraSettings = new SerializedObject(follow);
        Check(cameraSettings.FindProperty("target").objectReferenceValue == player.transform &&
            cameraSettings.FindProperty("viewCamera").objectReferenceValue == Camera.main &&
            Mathf.Approximately(Camera.main.orthographicSize, 6f), "Camera frames nearly the full lobby at 16:9");
        Check(Camera.main.transform.parent == follow.transform, "Camera shake remains separate from camera tracking");
        var backdrop = GameObject.Find("Workshop Backdrop").GetComponent<SpriteRenderer>();
        var framing = follow.HorizontalBounds;
        float verticalHalfSize = Camera.main.orthographicSize;
        float widestHalfSize = verticalHalfSize * 2560f / 1080f;
        Check(AssetDatabase.GetAssetPath(backdrop.sprite) == "Assets/Environment/Lobby/DistortionHideoutBackdrop.png" &&
            backdrop.bounds.min.x <= framing.x + .01f && backdrop.bounds.max.x >= framing.y - .01f &&
            backdrop.bounds.size.x >= widestHalfSize * 2f &&
            backdrop.bounds.min.y < follow.transform.position.y - verticalHalfSize &&
            backdrop.bounds.max.y > follow.transform.position.y + verticalHalfSize,
            "Hideout art covers all camera positions through 2560x1080");
        // 그림의 노란 보행선은 상단에서 573픽셀 아래에 있다.
        float backdropFloorY = backdrop.bounds.max.y - backdrop.bounds.size.y * (573f / 819f);
        Check(Mathf.Abs(backdropFloorY - floorY) < 0.02f, "Hideout art aligns with the existing walkable floor");
        Check(Mathf.Abs(player.GetComponent<BoxCollider2D>().bounds.min.y - floorY) < 0.03f &&
            Mathf.Abs(dummy.GetComponent<BoxCollider2D>().bounds.min.y - floorY) < 0.03f,
            "Player and dummy stand at floor height");
        Check(GameObject.Find("LeftBoundary") != null && GameObject.Find("RightBoundary") != null, "Both lobby boundaries exist");
        Check(!SceneManager.GetActiveScene().isDirty, "Lobby is saved");
        return "PASS: saved lobby layout, prefab references, click settings, camera, floor and build scenes (Edit mode only)";
    }
}
