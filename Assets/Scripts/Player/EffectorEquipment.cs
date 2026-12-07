using System;
using UnityEngine;

// 단일 슬롯: 씬을 바꾸거나 게임을 다시 열어도 장착 상태를 유지합니다.
public static class EffectorEquipment
{
    private const string SaveKey = "Equipment.Effector";
    public const string EchoPickId = "echo";
    public static string EquippedId => PlayerPrefs.GetString(SaveKey, "");
    public static bool HasEchoPick => EquippedId == EchoPickId;
    public static event Action Changed;
    public static Sprite EchoIcon => Resources.Load<Sprite>("Effector/DelayPedal");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents() => Changed = null;

    public static void EquipEcho() => Set(EchoPickId);
    public static void Unequip() => Set("");

    private static void Set(string id)
    {
        if (EquippedId == id) return;
        PlayerPrefs.SetString(SaveKey, id);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
