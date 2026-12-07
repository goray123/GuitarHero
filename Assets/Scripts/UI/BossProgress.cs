using UnityEngine;

public static class BossProgress
{
    public static string SaveKey(string sceneName) => "Boss.Cleared." + sceneName;
    public static bool IsCleared(string sceneName) => PlayerPrefs.GetInt(SaveKey(sceneName), 0) == 1;

    public static void MarkCleared(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName) || IsCleared(sceneName)) return;
        PlayerPrefs.SetInt(SaveKey(sceneName), 1);
        PlayerPrefs.Save();
    }
}
