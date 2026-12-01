using System;
using UnityEngine;

// 스킬 ID와 입력 슬롯을 분리하며, 첫 장착은 A·두 번째 장착은 S입니다.
public static class SkillEquipment
{
    public const int ChordStrike = 0, AirShot = 1, GuitarSpin = 2;
    public const int Capacity = 2, SkillCount = 3;
    public const string SaveKey = "Equipment.Skills";
    private static readonly string[] names = { "코드 스트라이크", "에어 샷", "기타 스핀" };
    // 기존 비트마스크 저장값을 읽으면서 장착 순서도 함께 보존합니다.
    private const int ReversedOrder = 8;
    private static readonly string[] icons = { "ChordStrike", "AirShot", "GuitarSpin" };
    private static readonly string[] descriptions =
    {
        "음표를 부채꼴로 발사하고 뒤로 도약합니다.",
        "제자리에서 뛰어올라 최고점에서 아래로 음표를 발사합니다.",
        "키를 누르는 동안 기타를 회전시켜 주변의 적을 연속 공격합니다.\n\n회전 중에는 받는 피해가 감소합니다."
    };
    public static event Action Changed;
    private static int Loadout
    {
        get
        {
            int mask = PlayerPrefs.GetInt(SaveKey, 3);
            return mask >= 0 && mask < 15 && (mask & 7) != 7 ? mask : 3;
        }
    }
    private static int Mask => Loadout & 7;
    public static int EquippedCount => (IsEquipped(0) ? 1 : 0) + (IsEquipped(1) ? 1 : 0) + (IsEquipped(2) ? 1 : 0);
    public static bool IsEquipped(int skill) => skill >= 0 && skill < SkillCount && (Mask & (1 << skill)) != 0;
    public static string Name(int skill) => names[skill];
    public static string SlotKey(int slot) => slot == 0 ? "A" : "S";
    public static string Key(int skill) => IsEquipped(skill) ? SlotKey(AtSlot(0) == skill ? 0 : 1) : "미장착";
    public static string Description(int skill) => descriptions[skill];
    public static Sprite Icon(int skill) => Resources.Load<Sprite>("Skills/" + icons[skill]);
    public static int AtSlot(int slot)
    {
        for (int i = 0; i < SkillCount; i++)
        {
            int skill = (Loadout & ReversedOrder) != 0 ? SkillCount - 1 - i : i;
            if (IsEquipped(skill) && slot-- == 0) return skill;
        }
        return -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents() => Changed = null;

    public static bool TryEquip(int skill)
    {
        if (skill < 0 || skill >= SkillCount) return false;
        if (IsEquipped(skill)) return true;
        if (EquippedCount >= Capacity) return false;
        int first = AtSlot(0);
        int mask = Mask | (1 << skill);
        Set(first > skill ? mask | ReversedOrder : mask);
        return true;
    }

    public static void Unequip(int skill)
    {
        if (IsEquipped(skill)) Set(Mask & ~(1 << skill));
    }

    private static void Set(int mask)
    {
        PlayerPrefs.SetInt(SaveKey, mask);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
