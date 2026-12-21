using System.Collections.Generic;
using UnityEngine;

// 짧은 궤적을 재사용해 회전 중 오브젝트를 새로 만들지 않는다.
internal sealed class Boss2EffectLines
{
    private const float FullTurn = 2f * Mathf.PI;
    private static readonly AnimationCurve Taper = new AnimationCurve(
        new Keyframe(0, .04f), new Keyframe(.75f, 1), new Keyframe(1, .12f));
    private static readonly AnimationCurve Uniform = AnimationCurve.Constant(0f, 1f, 1f);
    private static readonly AnimationCurve StreakWidth = AnimationCurve.Linear(0f, .16f, 1f, 1f);

    private readonly SpriteRenderer reference;
    private readonly Material material;
    private readonly Transform parent;
    private readonly List<LineRenderer> lines = new List<LineRenderer>();
    private int used;

    internal Boss2EffectLines(Transform parent, SpriteRenderer reference, Material material)
    {
        this.parent = parent;
        this.reference = reference;
        this.material = material;
    }

    internal static Color Danger => new Color(1f, .32f, .16f);
    internal static Color Wind => new Color(.53f, .92f, 1f);
    internal static Color Spark => new Color(1f, .76f, .34f);

    internal void Arc(Vector2 center, Vector2 radii, float angle, float sweep, float width,
        Color color, int order, bool taper = true, Quaternion? plane = null)
    {
        int points = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(sweep) * 8f) + 1);
        LineRenderer line = Line(points, width, color, order, taper);
        Quaternion rotation = plane ?? Quaternion.identity;
        for (int i = 0; i < points; i++)
        {
            float a = angle + sweep * i / (points - 1);
            Vector3 point = new Vector3(Mathf.Cos(a) * radii.x, Mathf.Sin(a) * radii.y, 0f);
            line.SetPosition(i, center + (Vector2)(rotation * point));
        }
    }

    internal void Ring(Vector2 center, Vector2 radii, float width, Color color, int order)
        => Arc(center, radii, 0f, FullTurn, width, color, order, false);

    internal void Streak(Vector2 from, Vector2 to, float width, Color color, int order)
    {
        LineRenderer line = Line(2, width, color, order, false);
        line.startColor = Alpha(color, 0f);
        line.widthCurve = StreakWidth;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
    }

    internal void Outline(Vector2 lower, Vector2 upper, float width, Color color, int order)
    {
        LineRenderer line = Line(5, width, color, order, false);
        line.SetPosition(0, lower);
        line.SetPosition(1, new Vector2(lower.x, upper.y));
        line.SetPosition(2, upper);
        line.SetPosition(3, new Vector2(upper.x, lower.y));
        line.SetPosition(4, lower);
    }

    internal void EndFrame()
    {
        for (int i = used; i < lines.Count; i++) lines[i].enabled = false;
        used = 0;
    }

    internal static Color Alpha(Color color, float opacity)
    {
        color.a = Mathf.Clamp01(opacity);
        return color;
    }

    private LineRenderer Line(int points, float width, Color color, int order, bool taper)
    {
        if (used == lines.Count)
        {
            var line = new GameObject("Boss 2 effect").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = material != null ? material : reference.sharedMaterial;
            line.sortingLayerID = reference.sortingLayerID;
            lines.Add(line);
        }

        LineRenderer result = lines[used++];
        result.enabled = true;
        result.sortingOrder = reference.sortingOrder + order;
        result.positionCount = points;
        result.widthCurve = taper ? Taper : Uniform;
        result.widthMultiplier = width;
        result.startColor = result.endColor = color;
        return result;
    }
}
