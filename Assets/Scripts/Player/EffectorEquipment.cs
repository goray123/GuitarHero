using System;
using UnityEngine;

// 단일 슬롯: 씬을 바꾸거나 게임을 다시 열어도 장착 상태를 유지합니다.
public static class EffectorEquipment
{
    private const string SaveKey = "Equipment.Effector";
    public const string EchoPickId = "echo";
    public const string DistortionId = "distortion", OverdriveId = "overdrive", FuzzId = "fuzz";
    public static readonly string[] Ids = { EchoPickId, DistortionId, OverdriveId, FuzzId };
    public static string EquippedId => PlayerPrefs.GetString(SaveKey, "");
    public static bool HasEchoPick => EquippedId == EchoPickId;
    public static bool HasDistortion => EquippedId == DistortionId;
    public static bool HasOverdrive => EquippedId == OverdriveId;
    public static bool HasFuzz => EquippedId == FuzzId;
    public static bool HasEffector => Array.IndexOf(Ids, EquippedId) >= 0;
    public static event Action Changed;
    public static Sprite EchoIcon => Resources.Load<Sprite>("Effector/DelayPedal");
    public static Sprite Icon(string id) => id switch
    {
        EchoPickId => EchoIcon,
        DistortionId => Resources.Load<Sprite>("Effector/DistortionPedal"),
        OverdriveId => Resources.Load<Sprite>("Effector/OverdrivePedal"),
        FuzzId => Resources.Load<Sprite>("Effector/FuzzPedal"),
        _ => null
    };
    public static string Name(string id) => id == DistortionId ? "디스토션" : id == OverdriveId ? "오버드라이브" : id == FuzzId ? "퍼즈" : "딜레이";
    public static Color Tint(string id) => id == DistortionId ? new Color32(255, 210, 60, 255) :
        id == OverdriveId ? new Color32(255, 130, 65, 255) : id == FuzzId ? new Color32(200, 120, 255, 255) : Color.white;

    public static Color? EquippedPedalColor => EquippedId switch
    {
        EchoPickId => (Color)new Color32(52, 152, 219, 255),
        DistortionId => (Color)new Color32(231, 76, 60, 255),
        OverdriveId => (Color)new Color32(230, 162, 60, 255),
        FuzzId => (Color)new Color32(155, 89, 182, 255),
        _ => null
    };
    public static string Description(string id) => id == DistortionId
        ? "공격속도 증가 효과를 받지 않는 대신 증가분의 40%만큼 공격력과 적중 시 리듬 획득량이 증가합니다.\n\nLow 단계의 공격속도 감소는 유지됩니다."
        : id == OverdriveId ? "슬라이드를 포함해 스킬을 3회 사용하면 다음 사용이 강화됩니다.\n\n슬라이드: 전방향 무적 돌진\n코드 스트라이크: 음표 8개·넓은 범위와 반동\n에어 샷: 동작 캔슬·3방향 3연사(총 9발)\n기타 스핀: 전방향 비행·범위 증가"
        : id == FuzzId ? "평타·스킬 적중마다 0.25초 동안 추가 피해를 입힙니다.\n\n추가 피해: 리듬 단계별 20 / 25 / 33 / 50%\n실제 추가 피해의 50%만큼 체력을 회복합니다.\n\n여러 적중의 추가 피해는 독립적으로 중첩됩니다."
        : "공격 후 0.25초 뒤에 잔상이 나타나 다시 공격합니다.\n\n잔상은 원래 공격의 25% 피해를 입힙니다.";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents() => Changed = null;

    public static void EquipEcho() => Set(EchoPickId);
    public static void Equip(string id) { if (Array.IndexOf(Ids, id) >= 0) Set(id); }
    public static void Unequip() => Set("");

    private static void Set(string id)
    {
        if (EquippedId == id) return;
        PlayerPrefs.SetString(SaveKey, id);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
