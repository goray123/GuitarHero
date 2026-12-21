using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(BossClearMenu))]
public sealed class BossClearPresentation : MonoBehaviour
{
    private const float StarStart = .56f;
    private const float StarSpacing = .10f;
    private const float ActionsStart = .89f;
    private const float RevealDuration = 1.15f;

    [SerializeField] private Image backdrop;
    [SerializeField] private TMP_Text bossName;
    [SerializeField] private RectTransform underline, starRow;
    [SerializeField] private CanvasGroup heading, record, actions;

    internal void Play(string defeatedBoss, BossStars earnedStars)
    {
        bossName.text = defeatedBoss;
        var stars = new BossStarIcon[BossProgress.StarCount];
        for (int i = 0; i < stars.Length; i++)
        {
            float x = (i - (stars.Length - 1) * .5f) * 58f;
            stars[i] = BossStarIcon.Create("RunStar" + i, starRow, new Vector2(.5f, .5f), new Vector2(x, 0f), 36f);
            stars[i].SetEarned(BossProgress.HasStar(earnedStars, i));
        }

        actions.interactable = actions.blocksRaycasts = false;
        StartCoroutine(Reveal(stars));
    }

    private IEnumerator Reveal(BossStarIcon[] stars)
    {
        var headingRect = (RectTransform)heading.transform;
        var recordRect = (RectTransform)record.transform;
        var actionsRect = (RectTransform)actions.transform;
        Vector2 headingPosition = headingRect.anchoredPosition;
        Vector2 recordPosition = recordRect.anchoredPosition;
        Vector2 actionsPosition = actionsRect.anchoredPosition;
        Color tint = backdrop.color;
        double start = Time.unscaledTimeAsDouble;

        while (true)
        {
            float elapsed = (float)(Time.unscaledTimeAsDouble - start);
            backdrop.color = new Color(tint.r, tint.g, tint.b, tint.a * Ease(elapsed, 0f, .40f));

            heading.alpha = Ease(elapsed, .10f, .32f);
            headingRect.anchoredPosition = headingPosition + Vector2.up * (16f * (1f - heading.alpha));
            headingRect.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, heading.alpha);
            underline.localScale = new Vector3(Ease(elapsed, .15f, .34f), 1f, 1f);

            record.alpha = Ease(elapsed, .39f, .29f);
            recordRect.anchoredPosition = recordPosition + Vector2.down * (12f * (1f - record.alpha));
            for (int i = 0; i < stars.Length; i++)
            {
                float progress = Ease(elapsed, StarStart + StarSpacing * i, .20f);
                stars[i].canvasRenderer.SetAlpha(progress);
                stars[i].rectTransform.localScale = Vector3.one * (stars[i].Earned
                    ? Mathf.Lerp(.55f, 1f, progress) + .22f * Mathf.Sin(Mathf.PI * progress)
                    : 1f);
            }

            actions.alpha = Ease(elapsed, ActionsStart, RevealDuration - ActionsStart);
            actionsRect.anchoredPosition = actionsPosition + Vector2.down * (14f * (1f - actions.alpha));
            if (elapsed >= RevealDuration) break;
            yield return null;
        }

        actions.interactable = actions.blocksRaycasts = true;
        GetComponent<BossClearMenu>().EnableLobbyInput();
    }

    private static float Ease(float elapsed, float delay, float duration) =>
        Mathf.SmoothStep(0f, 1f, (elapsed - delay) / duration);
}
