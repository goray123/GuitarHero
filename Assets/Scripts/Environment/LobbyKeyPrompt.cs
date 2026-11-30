using UnityEngine;

public static class LobbyKeyPrompt
{
    public static GameObject Create(Transform parent, Vector2 offset)
    {
        var root = new GameObject("InteractionKeyE", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(parent, false);
        root.transform.localPosition = offset;
        root.transform.localScale = Vector3.one * 0.01f;
        ((RectTransform)root.transform).sizeDelta = new Vector2(44, 44);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 30;
        canvas.overrideSorting = true;
        var image = new GameObject("E", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        image.transform.SetParent(root.transform, false);
        image.rectTransform.sizeDelta = new Vector2(44, 44);
        image.sprite = Resources.Load<Sprite>("Effector/InteractE");
        image.color = new Color(1f, 1f, 1f, 0.75f);
        image.preserveAspect = true;
        image.raycastTarget = false;
        root.SetActive(false);
        return root;
    }
}
