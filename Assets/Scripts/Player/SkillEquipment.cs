using System;
using UnityEngine;

// 스킬 ID와 입력 슬롯을 분리하며, 첫 장착은 A·두 번째 장착은 S입니다.
public static class SkillEquipment
{
    [Flags]
    public enum Tag
    {
        Cancel = 1 << 0,
        Cancelable = 1 << 1,
        Damage = 1 << 2,
        Movement = 1 << 3,
        Defense = 1 << 4,
        Burst = 1 << 5
    }

    public const int ChordStrike = 0, AirShot = 1, GuitarSpin = 2, RockAndRoll = 3;
    public const int Capacity = 2, SkillCount = 4;
    public const string SaveKey = "Equipment.Skills";
    private static readonly string[] names = { "코드 스트라이크", "에어 샷", "기타 스핀", "락앤롤" };
    // 기존 저장값의 네 번째 비트가 장착 순서이므로 락앤롤은 다섯 번째 비트에 저장합니다.
    private const int ReversedOrder = 8;
    private const int RockAndRollMask = 16;
    private const int SkillMask = 7 | RockAndRollMask;
    private static readonly string[] icons = { "ChordStrike", "AirShot", "GuitarSpin", "RockAndRoll" };
    private static readonly string[] descriptions =
    {
        "기타 코드를 쳐서 음표를 발사하고 뒤로 물러난다.",
        "공중으로 도약해 최고점에서 아래로 음표를 세 발 쏜다.\n\n오버드라이브로 강화되면 다른 동작을 캔슬하고, 세 방향으로 한 발씩 3회 연사한다.",
        "기타를 휘두르며 피해를 입힌다.",
        "공중에서 기타를 들어 바닥을 내려찍는다. 전방 지면에서 붉은 음표 기둥이 솟아 큰 피해를 준다.\n\n오버드라이브로 강화되면 공격 범위가 넓어진다."
    };
    public static event Action Changed;
    private static int Loadout
    {
        get
        {
            int mask = PlayerPrefs.GetInt(SaveKey, 3);
            return (mask & ~(SkillMask | ReversedOrder)) == 0 && CountSkills(mask & SkillMask) <= Capacity ? mask : 3;
        }
    }
    private static int Mask => Loadout & SkillMask;
    private static int SkillBit(int skill) => skill == RockAndRoll ? RockAndRollMask : 1 << skill;
    private static int CountSkills(int mask)
    {
        int count = 0;
        for (; mask != 0; mask &= mask - 1) count++;
        return count;
    }
    public static int EquippedCount => CountSkills(Mask);
    public static bool IsEquipped(int skill) => skill >= 0 && skill < SkillCount && (Mask & SkillBit(skill)) != 0;
    public static string Name(int skill) => names[skill];
    public static string SlotKey(int slot) => slot == 0 ? "A" : "S";
    public static string Key(int skill) => IsEquipped(skill) ? SlotKey(AtSlot(0) == skill ? 0 : 1) : "미장착";
    public static string Description(int skill) => descriptions[skill];
    public static Tag Tags(int skill) => skill switch
    {
        ChordStrike => Tag.Cancel | Tag.Cancelable | Tag.Damage | Tag.Movement,
        AirShot => Tag.Cancel | Tag.Damage | Tag.Movement,
        GuitarSpin => Tag.Cancelable | Tag.Damage | Tag.Defense,
        RockAndRoll => Tag.Damage | Tag.Burst,
        _ => 0
    };
    public static Sprite Icon(int skill) => Resources.Load<Sprite>("Skills/" + icons[skill]);
    public static int AtSlot(int slot)
    {
        int loadout = Loadout;
        for (int i = 0; i < SkillCount; i++)
        {
            int skill = (loadout & ReversedOrder) != 0 ? SkillCount - 1 - i : i;
            if ((loadout & SkillBit(skill)) != 0 && slot-- == 0) return skill;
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
        int mask = Mask | SkillBit(skill);
        Set(first > skill ? mask | ReversedOrder : mask);
        return true;
    }

    public static void Unequip(int skill)
    {
        if (IsEquipped(skill)) Set(Mask & ~SkillBit(skill));
    }

    private static void Set(int mask)
    {
        PlayerPrefs.SetInt(SaveKey, mask);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
