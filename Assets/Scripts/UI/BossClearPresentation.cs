using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(BossClearMenu))]
public sealed class BossClearPresentation : MonoBehaviour
{
    private const float StarStart = .56f;
    private const float StarInterval = .10f;
    private const float StarRiseStart = 1f;
    private const float StarRiseDuration = .25f;
    private const float ObjectiveStart = 1.28f;
    private const float ObjectiveInterval = .17f;
    private const float ObjectiveDuration = .16f;
    private const float ObjectiveRowHeight = 44f;
    private const float ObjectiveRowSpacing = 48f;
    private const float ActionsDuration = .24f;

    [SerializeField] private Image backdrop;
    [SerializeField] private TMP_Text bossName;
    [SerializeField] private RectTransform underline, starRow, objectivesLayout;
    [SerializeField] private CanvasGroup heading, record, actions;

    internal void Play(string defeatedBoss, BossStars earnedStars, string[] objectives)
    {
        bossName.text = defeatedBoss;
        var stars = new BossStarIcon[BossProgress.StarCount];
        for (int i = 0; i < stars.Length; i++)
        {
            float x = (i - (stars.Length - 1) * .5f) * 58f;
            stars[i] = BossStarIcon.Create("RunStar" + i, starRow, new Vector2(.5f, .5f), new Vector2(x, 0f), 36f);
            stars[i].SetEarned(BossProgress.HasStar(earnedStars, i));
        }

        var objectiveRows = new CanvasGroup[objectives?.Length == stars.Length ? stars.Length : 0];
        for (int i = 0; i < objectiveRows.Length; i++)
            objectiveRows[i] = CreateObjectiveRow(i, objectives[i], stars[i].Earned);

        actions.interactable = actions.blocksRaycasts = false;
        StartCoroutine(Reveal(stars, objectiveRows));
    }

    private CanvasGroup CreateObjectiveRow(int index, string condition, bool earned)
    {
        var row = new GameObject($"Objective {index + 1}", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        var layout = (RectTransform)row.transform;
        layout.SetParent(objectivesLayout, false);
        layout.anchorMin = new Vector2(0f, .5f);
        layout.anchorMax = new Vector2(1f, .5f);
        layout.sizeDelta = new Vector2(0f, ObjectiveRowHeight);

        var background = row.GetComponent<Image>();
        background.color = earned ? new Color(.12f, .075f, .04f, .92f) : new Color(.045f, .045f, .06f, .92f);
        background.raycastTarget = false;

        AddObjectiveLabel(layout, "Condition", condition, TextAlignmentOptions.MidlineLeft, 20f, -128f,
            earned ? new Color32(255, 240, 213, 255) : new Color32(219, 215, 209, 255));
        AddObjectiveLabel(layout, "Status", earned ? "달성" : "미달성", TextAlignmentOptions.MidlineRight, 0f, -20f,
            earned ? new Color32(255, 208, 112, 255) : new Color32(186, 183, 191, 255));
        return row.GetComponent<CanvasGroup>();
    }

    private void AddObjectiveLabel(RectTransform row, string label, string text, TextAlignmentOptions align,
        float leftInset, float rightInset, Color color)
    {
        var field = new GameObject(label, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        var layout = field.rectTransform;
        layout.SetParent(row, false);
        layout.anchorMin = Vector2.zero;
        layout.anchorMax = Vector2.one;
        layout.offsetMin = new Vector2(leftInset, 0f);
        layout.offsetMax = new Vector2(rightInset, 0f);
        field.font = bossName.font;
        field.text = text;
        field.richText = false;
        field.color = color;
        field.alignment = align;
        field.fontSize = 26f;
        field.enableAutoSizing = true;
        field.fontSizeMin = 18f;
        field.fontSizeMax = 26f;
        field.textWrappingMode = TextWrappingModes.NoWrap;
        field.overflowMode = TextOverflowModes.Ellipsis;
        field.raycastTarget = false;
    }

    private IEnumerator Reveal(BossStarIcon[] stars, CanvasGroup[] objectiveRows)
    {
        var headingRect = (RectTransform)heading.transform;
        var recordRect = (RectTransform)record.transform;
        var actionsRect = (RectTransform)actions.transform;
        Vector2 headingPosition = headingRect.anchoredPosition;
        Vector2 recordPosition = recordRect.anchoredPosition;
        Vector2 actionsPosition = actionsRect.anchoredPosition;
        Vector2 starPosition = starRow.anchoredPosition;
        float actionsStart = objectiveRows.Length == 0 ? .96f
            : ObjectiveStart + (objectiveRows.Length - 1) * ObjectiveInterval + ObjectiveDuration;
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
            if (objectiveRows.Length > 0)
                starRow.anchoredPosition = starPosition + Vector2.down * (52f * (1f - Ease(elapsed, StarRiseStart, StarRiseDuration)));
            for (int i = 0; i < stars.Length; i++)
            {
                float progress = Ease(elapsed, StarStart + StarInterval * i, .20f);
                stars[i].canvasRenderer.SetAlpha(progress);
                stars[i].rectTransform.localScale = Vector3.one * (stars[i].Earned
                    ? Mathf.Lerp(.55f, 1f, progress) + .22f * Mathf.Sin(Mathf.PI * progress)
                    : 1f);
            }

            for (int i = 0; i < objectiveRows.Length; i++)
            {
                CanvasGroup row = objectiveRows[i];
                float progress = Ease(elapsed, ObjectiveStart + ObjectiveInterval * i, ObjectiveDuration);
                row.alpha = progress;
                float y = ((objectiveRows.Length - 1) * .5f - i) * ObjectiveRowSpacing;
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0f, y - 10f * (1f - progress));
            }

            actions.alpha = Ease(elapsed, actionsStart, ActionsDuration);
            actionsRect.anchoredPosition = actionsPosition + Vector2.down * (14f * (1f - actions.alpha));
            if (elapsed >= actionsStart + ActionsDuration) break;
            yield return null;
        }

        actions.interactable = actions.blocksRaycasts = true;
        GetComponent<BossClearMenu>().EnableLobbyInput();
    }

    private static float Ease(float elapsed, float delay, float duration) =>
        Mathf.SmoothStep(0f, 1f, (elapsed - delay) / duration);
}
