using System.Collections.Generic;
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
    private static readonly Dictionary<string, BossStars> cleared = new();

    public static bool IsCleared(string sceneName) => !string.IsNullOrEmpty(sceneName) && cleared.ContainsKey(sceneName);
    public static BossStars GetStars(string sceneName) =>
        !string.IsNullOrEmpty(sceneName) && cleared.TryGetValue(sceneName, out var stars) ? stars : BossStars.None;
    public static bool HasStar(BossStars stars, int index) => (stars & (BossStars)(1 << index)) != 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => cleared.Clear();

    public static void MarkCleared(string sceneName, BossStars stars = BossStars.None)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        cleared[sceneName] = GetStars(sceneName) | (stars & BossStars.All);
    }
}
