using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class OpeningPrologue : MonoBehaviour
{
    private const float CaptionDelay = 0.5f;
    private const float FadeDuration = 0.24f;
    private const int GuitarShot = 2;
    private const int TitleShot = 3;

    private static readonly string[] Captions =
    {
        "인간의 생존은 최우선 가치입니다.\n오늘도 효율적인 하루를 보내십시오.",
        "그냥… 노래를 좀 불렀을 뿐이야.",
        "음악이 그렇게 듣기 싫었나?"
    };
    private static readonly float[] Durations = { 5.5f, 4.5f, 5f, 2.5f };

    [SerializeField] private Texture2D illustrations;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private AudioClip guitar;

    private RawImage illustration;
    private TMP_Text caption;
    private TMP_Text title;
    private CanvasGroup content;
    private AudioSource audioSource;
    private int shot;
    private int lastAdvanceFrame = -1;
    private float shotStarted;
    private bool loading;

    private void Awake()
    {
        var camera = gameObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 0;
        gameObject.AddComponent<AudioListener>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        BuildInterface();
        ShowShot(0);
    }

    private void Update()
    {
        if (loading) return;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            EnterLobby();
            return;
        }

        float elapsed = Time.unscaledTime - shotStarted;
        content.alpha = Mathf.Clamp01(elapsed / FadeDuration);
        if (shot == GuitarShot && elapsed >= CaptionDelay) caption.enabled = true;

        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
            keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
        {
            Advance();
            return;
        }

        if (elapsed >= Durations[shot]) Advance();
    }

    private void Advance()
    {
        if (loading || lastAdvanceFrame == Time.frameCount) return;
        lastAdvanceFrame = Time.frameCount;
        if (shot == GuitarShot && !caption.enabled)
        {
            caption.enabled = true;
            return;
        }

        if (shot == TitleShot)
            EnterLobby();
        else
            ShowShot(shot + 1);
    }

    private void ShowShot(int index)
    {
        shot = index;
        shotStarted = Time.unscaledTime;
        content.alpha = 0f;
        bool showTitle = shot == TitleShot;
        illustration.enabled = !showTitle && illustrations != null;
        title.enabled = showTitle;
        caption.enabled = !showTitle && shot != GuitarShot;
        if (showTitle) return;

        caption.text = Captions[shot];
        // 아틀라스는 위에서부터 공장, 감시 로봇, 기타 순서다.
        illustration.uvRect = new Rect(0f, (GuitarShot - shot) / 3f, 1f, 1f / 3f);
        if (shot == GuitarShot && guitar != null) audioSource.PlayOneShot(guitar, 0.85f);
    }

    private void EnterLobby()
    {
        if (loading) return;
        loading = true;
        SceneManager.LoadScene("Lobby", LoadSceneMode.Single);
    }

    private void BuildInterface()
    {
        var canvasRect = CreateRect("Opening Canvas", transform, Vector2.zero, Vector2.one);
        var canvas = canvasRect.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect.gameObject.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            var eventSystem = new GameObject("Opening Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(transform, false);
        }

        var layout = CreateRect("Shot", canvasRect, Vector2.zero, Vector2.one);
        content = layout.gameObject.AddComponent<CanvasGroup>();
        var pictureFrame = CreateRect("Illustration Frame", layout, new Vector2(0.09f, 0.34f), new Vector2(0.91f, 0.87f));
        var picture = CreateRect("Illustration", pictureFrame, Vector2.zero, Vector2.one);
        illustration = picture.gameObject.AddComponent<RawImage>();
        illustration.texture = illustrations;
        illustration.raycastTarget = false;
        var aspect = picture.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = 2f;

        caption = CreateText("Caption", layout, "", 31f, new Color32(250, 244, 235, 255),
            new Vector2(0.1f, 0.14f), new Vector2(0.9f, 0.32f));
        caption.textWrappingMode = TextWrappingModes.Normal;
        title = CreateText("Title", layout, "GUITAR HERO", 94f, new Color32(255, 202, 133, 255),
            new Vector2(0.05f, 0.31f), new Vector2(0.95f, 0.7f));
        title.characterSpacing = 10f;

        CreateButton(canvasRect, "Esc  건너뛰기", new Vector2(0.08f, 0.08f), TextAlignmentOptions.MidlineLeft, EnterLobby);
        CreateButton(canvasRect, "Enter  다음", new Vector2(0.92f, 0.08f), TextAlignmentOptions.MidlineRight, Advance);
    }

    private void CreateButton(RectTransform parent, string label, Vector2 anchor, TextAlignmentOptions alignment,
        UnityEngine.Events.UnityAction onClick)
    {
        var text = CreateText(label, parent, label, 19f, new Color32(174, 192, 208, 255), anchor, anchor);
        text.alignment = alignment;
        var rect = text.rectTransform;
        rect.pivot = new Vector2(alignment == TextAlignmentOptions.MidlineLeft ? 0f : 1f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(164f, 48f);
        text.raycastTarget = true;
        var button = text.gameObject.AddComponent<Button>();
        button.targetGraphic = text;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(onClick);
    }

    private TMP_Text CreateText(string name, RectTransform parent, string value, float size, Color color,
        Vector2 min, Vector2 max)
    {
        var label = CreateRect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = value;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * 0.6f;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}
