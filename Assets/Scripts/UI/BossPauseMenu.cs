using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-200)]
public sealed class BossPauseMenu : MonoBehaviour
{
    private static BossPauseMenu activeMenu;
    public static bool IsPaused => activeMenu != null && activeMenu.paused;
    public static double Realtime => Time.realtimeSinceStartupAsDouble -
        (activeMenu != null ? activeMenu.PauseDuration : 0d);

    private PlayerHealth player;
    private Func<bool> inCombat;
    private GameObject overlay, previousSelection;
    private EventSystem events;
    private Button resumeButton;
    private bool paused, loading, previousAudioPause;
    private float previousScale;
    private double pausedAt, totalPaused;

    private double PauseDuration => totalPaused + (paused ? Time.realtimeSinceStartupAsDouble - pausedAt : 0d);

    public void Initialize(PlayerHealth health, Func<bool> canPause)
    {
        player = health;
        inCombat = canPause;
        activeMenu = this;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (loading || keyboard == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (paused) Resume();
            else if (player != null && !player.IsDead && inCombat() && !EffectorMenu.IsOpen) Open();
            return;
        }

        if (paused && keyboard.eKey.wasPressedThisFrame &&
            events.currentSelectedGameObject != null &&
            events.currentSelectedGameObject.TryGetComponent(out Button selected))
            selected.onClick.Invoke();
    }

    private void Open()
    {
        if (overlay == null) BuildOverlay();

        events = EventSystem.current;
        if (events == null)
        {
            var eventObject = new GameObject("Pause EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventObject.transform.SetParent(transform, false);
            eventObject.GetComponent<InputSystemUIInputModule>().deselectOnBackgroundClick = false;
            events = eventObject.GetComponent<EventSystem>();
        }
        previousSelection = events.currentSelectedGameObject;

        pausedAt = Time.realtimeSinceStartupAsDouble;
        previousScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        paused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        overlay.SetActive(true);
        events.SetSelectedGameObject(resumeButton.gameObject);
    }

    private void Resume()
    {
        if (!paused || loading) return;
        ReleasePause();
        overlay.SetActive(false);
    }

    private void ReleasePause()
    {
        if (!paused) return;
        totalPaused = PauseDuration;
        paused = false;
        // 씬 종료 중 히트스톱이 먼저 해제되면 이미 복구된 배속을 유지한다.
        if (Time.timeScale == 0f) Time.timeScale = previousScale;
        AudioListener.pause = previousAudioPause;
        if (events != null) events.SetSelectedGameObject(previousSelection);
    }

    private void Load(string scene)
    {
        if (!paused || loading || !Application.CanStreamedLevelBeLoaded(scene)) return;
        loading = true;
        // 씬이 내려갈 때까지 전투를 멈춰 둔다.
        SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
    }

    private void OnDisable()
    {
        ReleasePause();
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnDestroy()
    {
        if (activeMenu == this) activeMenu = null;
    }

    private void BuildOverlay()
    {
        overlay = new GameObject("Boss Pause Menu", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 490;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var dim = CreateRect("Backdrop", overlay.transform, Vector2.zero, Vector2.one);
        dim.gameObject.AddComponent<Image>().color = new Color(.02f, .02f, .04f, .8f);

        var center = Vector2.one * .5f;
        var panel = CreateRect("Panel", dim, center, center);
        panel.sizeDelta = new Vector2(520f, 398f);
        panel.gameObject.AddComponent<Image>().color = new Color32(25, 23, 32, 255);

        var accent = CreateRect("Accent", panel, Vector2.up, Vector2.one);
        accent.offsetMin = new Vector2(0f, -4f);
        accent.gameObject.AddComponent<Image>().color = new Color32(239, 177, 93, 255);

        var font = Resources.Load<TMP_FontAsset>("Effector/EffectorFont");
        var title = CreateRect("Title", panel, center, center);
        title.anchoredPosition = new Vector2(0f, 128f);
        title.sizeDelta = new Vector2(440f, 64f);
        AddLabel(title, font, "일시정지", 46f);

        resumeButton = AddButton(panel, font, "게임 재개", 36f, Resume);
        var retry = AddButton(panel, font, "재도전", -46f, () => Load(gameObject.scene.name));
        var lobby = AddButton(panel, font, "로비로 돌아가기", -128f, () => Load("Lobby"));
        SetNavigation(resumeButton, lobby, retry);
        SetNavigation(retry, resumeButton, lobby);
        SetNavigation(lobby, retry, resumeButton);
    }

    private static Button AddButton(RectTransform panel, TMP_FontAsset font, string text, float y, UnityEngine.Events.UnityAction click)
    {
        var center = Vector2.one * .5f;
        var rect = CreateRect(text, panel, center, center);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(432f, 64f);
        var image = rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = new ColorBlock
        {
            normalColor = new Color32(52, 47, 62, 255),
            highlightedColor = new Color32(84, 65, 66, 255),
            selectedColor = new Color32(140, 83, 39, 255),
            pressedColor = new Color32(95, 57, 37, 255),
            colorMultiplier = 1f,
            fadeDuration = .1f
        };
        AddLabel(rect, font, text, 30f);
        button.onClick.AddListener(click);
        return button;
    }

    private static void SetNavigation(Button button, Button up, Button down)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down
        };
    }

    private static void AddLabel(RectTransform parent, TMP_FontAsset font, string text, float size)
    {
        var label = CreateRect("Label", parent, Vector2.zero, Vector2.one).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(255, 242, 224, 255);
        label.raycastTarget = false;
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
