using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PlayerDeathPresentation : MonoBehaviour
{
    private const float FramesPerSecond = 13f;
    private const float FocusSeconds = 0.92f;
    private const float RevealSeconds = 1.02f;
    private const float MenuFadeSeconds = 0.38f;
    private static readonly Color32 Rose = new Color32(244, 113, 126, 255);
    private static readonly Color32 Paper = new Color32(250, 232, 233, 255);

    private Canvas canvas;
    private CanvasGroup result;
    private RectTransform resultLayout;
    private Image backdrop, playerImage;
    private SpriteRenderer actor;
    private Sprite[] frames;
    private Camera view;
    private CityCameraFollow follow;
    private Vector3 startPosition, endPosition, actorPosition;
    private Vector2 actorScale;
    private float startSize, endSize;
    private double startedAt;
    private bool actorWasEnabled, followWasEnabled, playing;

    internal static int? GetRemainingBossHealth(Scene scene)
    {
        foreach (var boss in FindObjectsByType<Boss1Health>(FindObjectsSortMode.None))
            if (boss.gameObject.scene == scene)
                return Mathf.RoundToInt(100f * boss.CurrentHealth / boss.MaxHealth);

        foreach (var boss in FindObjectsByType<Boss2Combat>(FindObjectsSortMode.None))
            if (boss.gameObject.scene == scene)
                return Mathf.RoundToInt(100f * boss.CurrentHealth / boss.MaxHealth);

        return null;
    }

    internal void Play(PlayerHealth player, int? bossHealthPercent, Image dim, GameObject clearPanel,
        TMP_Text heading, TMP_Text healthLabel, Button retry, Button lobby)
    {
        canvas = GetComponent<Canvas>();
        canvas.sortingOrder = 2000;
        GetComponent<CanvasScaler>().matchWidthOrHeight = 1f;
        backdrop = dim;
        backdrop.color = Color.clear;

        var portrait = new GameObject("Player Collapse", typeof(RectTransform), typeof(Image));
        playerImage = portrait.GetComponent<Image>();
        Place(playerImage.rectTransform, transform, 0f, 0f, 0f, 0f);
        playerImage.raycastTarget = false;
        frames = Resources.LoadAll<Sprite>("UI/PlayerCollapse");
        Array.Sort(frames, (a, b) => int.Parse(a.name.Substring(a.name.LastIndexOf('_') + 1))
            .CompareTo(int.Parse(b.name.Substring(b.name.LastIndexOf('_') + 1))));

        BuildResult(clearPanel, heading, healthLabel, retry, lobby, bossHealthPercent);
        FrameActor(player);
        startedAt = Time.unscaledTimeAsDouble;
        playing = true;
        Draw(0f);
    }

    private void FrameActor(PlayerHealth player)
    {
        var shake = player.GetComponent<PlayerHitCameraShake>();
        if (shake != null) shake.enabled = false;
        var feedback = player.GetComponent<PlayerDamageEffects>();
        if (feedback != null) feedback.enabled = false;

        actor = player.GetComponent<SpriteRenderer>();
        actorPosition = player.transform.position;
        Vector3 scale = player.transform.lossyScale;
        actorScale = new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        if (actor != null)
        {
            actorWasEnabled = actor.enabled;
            playerImage.rectTransform.localScale = new Vector3(actor.flipX ? -1f : 1f, actor.flipY ? -1f : 1f, 1f);
            playerImage.sprite = actor.sprite;
            actor.enabled = false;
        }

        view = Camera.main;
        if (view == null) return;
        follow = view.GetComponentInParent<CityCameraFollow>();
        startPosition = view.transform.position;
        startSize = view.orthographicSize;
        if (follow != null)
        {
            followWasEnabled = follow.enabled;
            follow.enabled = false;
        }

        // 마지막 프레임의 몸 중심을 화면 가운데에 둔다.
        endPosition = new Vector3(actorPosition.x + 0.18f * actorScale.x * playerImage.rectTransform.localScale.x,
            actorPosition.y - 0.48f * actorScale.y, startPosition.z);
        endSize = Mathf.Min(startSize * 0.62f, 2.2f * actorScale.y);
    }

    private void BuildResult(GameObject clearPanel, TMP_Text heading, TMP_Text healthLabel,
        Button retry, Button lobby, int? bossHealthPercent)
    {
        var root = new GameObject("Defeat Result", typeof(RectTransform), typeof(CanvasGroup));
        resultLayout = (RectTransform)root.transform;
        Place(resultLayout, transform, 0f, 0f, 0f, 0f);
        result = root.GetComponent<CanvasGroup>();
        result.alpha = 0f;
        result.interactable = false;
        result.blocksRaycasts = false;

        Place(heading.rectTransform, root.transform, 0f, -184f, 600f, 82f);
        heading.text = "패배";
        heading.fontSize = 76f;
        heading.fontStyle = FontStyles.Bold;
        heading.color = Paper;

        var rule = new GameObject("Rose Accent", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Place(rule.rectTransform, root.transform, 0f, -235f, 70f, 2f);
        rule.color = Rose;
        rule.raycastTarget = false;

        Place(healthLabel.rectTransform, root.transform, 0f, -274f, 600f, 54f);
        healthLabel.gameObject.SetActive(bossHealthPercent.HasValue);
        healthLabel.text = $"남은 보스 체력 : <color=#F4717E>{bossHealthPercent}%</color>";
        healthLabel.color = Paper;
        healthLabel.fontSize = 30f;

        Place((RectTransform)retry.transform, root.transform, -147f, -357f, 276f, 70f);
        Place((RectTransform)lobby.transform, root.transform, 147f, -357f, 276f, 70f);
        StyleButton(retry, new Color32(103, 27, 44, 255), new Color32(171, 50, 71, 255));
        StyleButton(lobby, new Color32(30, 24, 33, 255), new Color32(80, 47, 61, 255));
        clearPanel.SetActive(false);
    }

    private static void Place(RectTransform item, Transform parent, float x, float y, float width, float height)
    {
        item.SetParent(parent, false);
        item.anchorMin = item.anchorMax = item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = new Vector2(x, y);
        item.sizeDelta = new Vector2(width, height);
    }

    private static void StyleButton(Button button, Color normal, Color focus)
    {
        var image = (Image)button.targetGraphic;
        image.sprite = null;
        image.color = Color.white;
        var colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = colors.selectedColor = focus;
        colors.pressedColor = Rose;
        colors.colorMultiplier = 1f;
        button.colors = colors;
        var label = button.GetComponentInChildren<TMP_Text>();
        label.color = Paper;
        label.fontSize = 27f;
        label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 254f);
    }

    private void LateUpdate()
    {
        if (playing) Draw((float)(Time.unscaledTimeAsDouble - startedAt));
    }

    private void Draw(float elapsed)
    {
        float focus = Mathf.SmoothStep(0f, 1f, elapsed / FocusSeconds);
        float black = Mathf.SmoothStep(0f, 1f, (elapsed - 0.08f) / FocusSeconds);
        backdrop.color = new Color(0f, 0f, 0f, black);

        if (view != null)
        {
            view.transform.position = Vector3.Lerp(startPosition, endPosition, focus);
            view.orthographicSize = Mathf.Lerp(startSize, endSize, focus);
            var projected = view.WorldToViewportPoint(actorPosition);
            playerImage.rectTransform.anchorMin = playerImage.rectTransform.anchorMax = projected;
        }

        if (frames.Length > 0)
            playerImage.sprite = frames[Mathf.Min((int)(elapsed * FramesPerSecond), frames.Length - 1)];
        if (playerImage.sprite != null)
        {
            float size = view != null ? view.orthographicSize : 2.2f;
            float pixelsPerUnit = canvas.pixelRect.height / (2f * size * canvas.scaleFactor);
            playerImage.rectTransform.sizeDelta = Vector2.Scale(playerImage.sprite.rect.size, actorScale) *
                (pixelsPerUnit / playerImage.sprite.pixelsPerUnit);
        }

        float reveal = Mathf.SmoothStep(0f, 1f, (elapsed - RevealSeconds) / MenuFadeSeconds);
        result.alpha = reveal;
        resultLayout.anchoredPosition = new Vector2(0f, -18f * (1f - reveal));
        float availableWidth = canvas.pixelRect.width / canvas.scaleFactor;
        resultLayout.localScale = Vector3.one * Mathf.Min(1f, availableWidth / 632f);
        if (reveal < 1f || result.interactable) return;
        result.interactable = result.blocksRaycasts = true;
        GetComponent<BossClearMenu>().EnableRetryInput();
    }

    private void OnDestroy()
    {
        if (!playing) return;
        if (actor != null) actor.enabled = actorWasEnabled;
        if (view != null)
        {
            view.transform.position = startPosition;
            view.orthographicSize = startSize;
        }
        if (follow != null) follow.enabled = followWasEnabled;
    }
}
