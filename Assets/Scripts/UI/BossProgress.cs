using UnityEngine;

[System.Flags]
public enum BossStars
{
    None = 0,
    FastClear = 1 << 0,
    LowHits = 1 << 1,
    NoMissileHits = 1 << 2,
    NoJump = NoMissileHits,
    All = FastClear | LowHits | NoMissileHits
}

public static class BossProgress
{
    public const int StarCount = 3;

    public static string SaveKey(string sceneName) => "Boss.Cleared." + sceneName;
    public static string StarsKey(string sceneName) => "Boss.Stars." + sceneName;
    public static bool IsCleared(string sceneName) => PlayerPrefs.GetInt(SaveKey(sceneName), 0) == 1;
    public static BossStars GetStars(string sceneName) => (BossStars)PlayerPrefs.GetInt(StarsKey(sceneName), 0) & BossStars.All;
    public static bool HasStar(BossStars stars, int index) => (stars & (BossStars)(1 << index)) != 0;

    public static void MarkCleared(string sceneName, BossStars stars = BossStars.None)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        BossStars previous = GetStars(sceneName);
        BossStars earned = previous | (stars & BossStars.All);
        if (earned == previous && IsCleared(sceneName)) return;
        PlayerPrefs.SetInt(SaveKey(sceneName), 1);
        if (earned != previous) PlayerPrefs.SetInt(StarsKey(sceneName), (int)earned);
        PlayerPrefs.Save();
    }
}
