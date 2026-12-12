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

    [SerializeField] private Image backdrop, playerImage;
    [SerializeField] private CanvasGroup result;
    [SerializeField] private TMP_Text healthLabel;

    private Canvas canvas;
    private Color backdropColor;
    private RectTransform resultLayout;
    private Vector2 resultPosition;
    private Vector3 resultScale;
    private float resultOpacity;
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

    internal void Play(PlayerHealth player, int? bossHealthPercent)
    {
        canvas = GetComponent<Canvas>();
        backdropColor = backdrop.color;
        resultLayout = (RectTransform)result.transform;
        resultPosition = resultLayout.anchoredPosition;
        resultScale = resultLayout.localScale;
        resultOpacity = result.alpha;
        result.interactable = false;
        result.blocksRaycasts = false;

        if (bossHealthPercent.HasValue)
            healthLabel.text = healthLabel.text.Replace("{0}", bossHealthPercent.Value.ToString());
        else
            healthLabel.gameObject.SetActive(false);

        frames = Resources.LoadAll<Sprite>("UI/PlayerCollapse");
        Array.Sort(frames, (a, b) => int.Parse(a.name.Substring(a.name.LastIndexOf('_') + 1))
            .CompareTo(int.Parse(b.name.Substring(b.name.LastIndexOf('_') + 1))));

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
            var flip = new Vector3(actor.flipX ? -1f : 1f, actor.flipY ? -1f : 1f, 1f);
            playerImage.rectTransform.localScale = Vector3.Scale(playerImage.rectTransform.localScale, flip);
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

    private void LateUpdate()
    {
        if (playing) Draw((float)(Time.unscaledTimeAsDouble - startedAt));
    }

    private void Draw(float elapsed)
    {
        float focus = Mathf.SmoothStep(0f, 1f, elapsed / FocusSeconds);
        float dim = Mathf.SmoothStep(0f, 1f, (elapsed - 0.08f) / FocusSeconds);
        backdrop.color = new Color(backdropColor.r, backdropColor.g, backdropColor.b, backdropColor.a * dim);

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
        result.alpha = resultOpacity * reveal;
        resultLayout.anchoredPosition = resultPosition + Vector2.down * (18f * (1f - reveal));
        float availableWidth = canvas.pixelRect.width / canvas.scaleFactor;
        float contentWidth = resultLayout.rect.width * Mathf.Abs(resultScale.x);
        resultLayout.localScale = resultScale * (availableWidth < contentWidth ? availableWidth / contentWidth : 1f);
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
