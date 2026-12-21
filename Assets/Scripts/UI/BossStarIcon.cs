using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class BossStarIcon : MaskableGraphic
{
    private const int PointCount = 10;
    public bool Earned { get; private set; }

    public void SetEarned(bool earned)
    {
        if (Earned == earned) return;
        Earned = earned;
        SetVerticesDirty();
    }

    public static BossStarIcon Create(string name, Transform parent, Vector2 anchor, Vector2 position, float size)
    {
        var icon = new GameObject(name, typeof(RectTransform), typeof(BossStarIcon)).GetComponent<BossStarIcon>();
        var rect = icon.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = Vector2.one * size;
        icon.raycastTarget = false;
        return icon;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = GetPixelAdjustedRect();
        float radius = Mathf.Min(rect.width, rect.height) * .5f;
        Color32 tint = Earned ? new Color32(255, 208, 112, 255) : new Color32(219, 215, 209, 255);

        for (int i = 0; i < PointCount; i++)
        {
            float angle = Mathf.PI * (.5f - i * .2f);
            float length = i % 2 == 0 ? radius : radius * .46f;
            var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
            mesh.AddVert(rect.center + point, tint, Vector2.zero);
            mesh.AddVert(Earned ? rect.center : rect.center + point * .74f, tint, Vector2.zero);
        }

        for (int i = 0; i < PointCount; i++)
        {
            int outer = i * 2;
            int next = (i + 1) % PointCount * 2;
            mesh.AddTriangle(outer, next, outer + 1);
            if (!Earned) mesh.AddTriangle(outer + 1, next, next + 1);
        }
    }
}
