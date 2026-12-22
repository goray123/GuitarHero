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
    private const float ShotDuration = 3f;
    private const int PanelsPerAtlas = 3;

    // 아틀라스별로 위에서 아래로 정렬된 컷이다.
    private enum Frame
    {
        Factory, Worker, Guitar,
        PocketPlayer, Alarm, Exit
    }

    private static readonly (Frame frame, string caption)[] Shots =
    {
        (Frame.Factory, "인간의 생존은 최우선 가치입니다.\n오늘도 효율적인 하루를 보내십시오."),
        (Frame.PocketPlayer, "분노와 슬픔은 생산성을 저해합니다.\n허가되지 않은 음악의 재생을 중단하십시오."),
        (Frame.Worker, "그냥… 노래를 좀 불렀을 뿐이야."),
        (Frame.Alarm, "비인가 음성 신호 감지.\n해당 작업자를 제거합니다."),
        (Frame.Guitar, "음악이 그렇게 듣기 싫었나?"),
        (Frame.Exit, "난 디스토션이야. 걸을 수 있으면 따라와.\n폐역에 가면 아까 부르던 노래 들려줘.")
    };

    [SerializeField] private Texture2D illustrations;
    [SerializeField] private Texture2D additionalIllustrations;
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
        if (Shots[shot].frame == Frame.Guitar && elapsed >= CaptionDelay) caption.enabled = true;

        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
            keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
        {
            Advance();
            return;
        }

        if (elapsed >= ShotDuration) Advance();
    }

    private void Advance()
    {
        if (loading || lastAdvanceFrame == Time.frameCount) return;
        lastAdvanceFrame = Time.frameCount;
        if (Shots[shot].frame == Frame.Guitar && !caption.enabled)
        {
            caption.enabled = true;
            return;
        }

        if (shot == Shots.Length - 1)
            EnterLobby();
        else
            ShowShot(shot + 1);
    }

    private void ShowShot(int index)
    {
        shot = index;
        shotStarted = Time.unscaledTime;
        content.alpha = 0f;
        var frame = Shots[shot].frame;
        title.enabled = frame == Frame.Exit;
        caption.enabled = frame != Frame.Guitar;
        caption.text = Shots[shot].caption;
        int frameIndex = (int)frame;
        illustration.texture = frameIndex < PanelsPerAtlas ? illustrations : additionalIllustrations;
        illustration.enabled = illustration.texture != null;
        int row = frameIndex % PanelsPerAtlas;
        float panelHeight = 1f / PanelsPerAtlas;
        illustration.uvRect = new Rect(0f, (PanelsPerAtlas - 1 - row) * panelHeight, 1f, panelHeight);
        if (frame == Frame.Guitar && guitar != null) audioSource.PlayOneShot(guitar, 0.85f);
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
        illustration.raycastTarget = false;
        var aspect = picture.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = 2f;

        caption = CreateText("Caption", layout, "", 31f, new Color32(250, 244, 235, 255),
            new Vector2(0.1f, 0.14f), new Vector2(0.9f, 0.32f));
        caption.textWrappingMode = TextWrappingModes.Normal;
        title = CreateText("Title", layout, "GUITAR HERO", 54f, new Color32(255, 202, 133, 255),
            new Vector2(0.05f, 0.875f), new Vector2(0.95f, 0.98f));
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
