using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class OpeningPlayMode
{
    private const string LobbyPath = "Assets/Scenes/Lobby.unity";
    private const string OpeningPath = "Assets/Scenes/Opening.unity";
    private const string OwnsStartScene = "GuitarHero.OpeningPlayMode.OwnsStartScene";

    static OpeningPlayMode()
    {
        EditorApplication.delayCall += UpdateStartScene;
        EditorSceneManager.activeSceneChangedInEditMode += (_, _) => UpdateStartScene();
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) UpdateStartScene();
        };
    }

    public static void EnterCurrentSceneForValidation()
    {
        ClearOpeningOverride();
        EditorApplication.EnterPlaymode();
    }

    private static void UpdateStartScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (SceneManager.GetActiveScene().path != LobbyPath)
        {
            ClearOpeningOverride();
            return;
        }

        if (EditorSceneManager.playModeStartScene != null) return;
        var opening = AssetDatabase.LoadAssetAtPath<SceneAsset>(OpeningPath);
        if (opening == null) return;
        EditorSceneManager.playModeStartScene = opening;
        SessionState.SetBool(OwnsStartScene, true);
    }

    private static void ClearOpeningOverride()
    {
        if (!SessionState.GetBool(OwnsStartScene, false)) return;
        var startScene = EditorSceneManager.playModeStartScene;
        if (startScene != null && AssetDatabase.GetAssetPath(startScene) == OpeningPath)
            EditorSceneManager.playModeStartScene = null;
        SessionState.EraseBool(OwnsStartScene);
    }
}
