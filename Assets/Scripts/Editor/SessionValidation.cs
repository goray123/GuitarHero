using System;
using System.Collections.Generic;
using System.Reflection;

public static class SessionValidation
{
    public static int[] GetSkills() => new[] { SkillEquipment.AtSlot(0), SkillEquipment.AtSlot(1) };

    public static void SetSkills(params int[] skills)
    {
        for (int i = 0; i < SkillEquipment.SkillCount; i++) SkillEquipment.Unequip(i);
        foreach (int skill in skills)
            if (skill >= 0) SkillEquipment.TryEquip(skill);
    }

    public static void SetEffector(string id)
    {
        if (string.IsNullOrEmpty(id)) EffectorEquipment.Unequip();
        else EffectorEquipment.Equip(id);
    }

    public static Action IsolateBossProgress(params string[] scenes)
    {
        var field = typeof(BossProgress).GetField("cleared", BindingFlags.NonPublic | BindingFlags.Static);
        var progress = (Dictionary<string, BossStars>)field.GetValue(null);
        var original = new Dictionary<string, BossStars>();
        foreach (string scene in scenes)
            if (progress.Remove(scene, out var stars)) original.Add(scene, stars);

        return () =>
        {
            foreach (string scene in scenes)
            {
                if (original.TryGetValue(scene, out var stars)) progress[scene] = stars;
                else progress.Remove(scene);
            }
        };
    }
}
