using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UIButton = UnityEngine.UI.Button;
using UIImage = UnityEngine.UI.Image;

public class EffectorMenu : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private UIButton pickButton, equipButton, equippedButton, closeButton;
    [SerializeField] private UIImage equippedIcon;
    [SerializeField] private TMP_Text actionLabel, statusLabel;
    [SerializeField] private GameObject detail, selection;
    private static EffectorMenu instance;
    private static int closedFrame = -1;
    private readonly List<Behaviour> suspended = new List<Behaviour>();
    private GameObject ownedEventSystem, previousSelection;
    private float previousScale;
    private bool hasPause;
    private int openedFrame;
    private bool waitForERelease;
    public static bool IsOpen => instance != null;
    public static bool BlocksWorldInput => IsOpen || closedFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; closedFrame = -1; }

    public static void Show()
    {
        if (BlocksWorldInput) return;
        var menu = FindFirstObjectByType<EffectorMenu>(FindObjectsInactive.Include);
        if (menu != null) { menu.gameObject.SetActive(true); return; }
        var prefab = Resources.Load<EffectorMenu>("Effector/EffectorMenu");
        if (prefab != null) Instantiate(prefab);
    }

    private void Awake()
    {
        pickButton.onClick.AddListener(SelectEcho);
        equippedButton.onClick.AddListener(() => Focus(equippedButton));
        equipButton.onClick.AddListener(ToggleEquip);
        closeButton.onClick.AddListener(Close);
        foreach (var button in new[] { pickButton, equippedButton, equipButton, closeButton })
            TrackFocus(button);
    }

    private void OnEnable()
    {
        instance = this;
        openedFrame = Time.frameCount;
        waitForERelease = Keyboard.current != null && Keyboard.current.eKey.isPressed;
        if (EventSystem.current == null)
            ownedEventSystem = new GameObject("EffectorEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        previousSelection = EventSystem.current.currentSelectedGameObject;
        EffectorEquipment.Changed += Refresh;
        var player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            // 먼저 히트스톱의 시간 소유권을 반환한 후 메뉴가 일시정지를 소유합니다.
            Suspend(player.GetComponent<PlayerHitStop>());
            Suspend(player.GetComponent<PlayerAttack>());
            Suspend(player.GetComponent<PlayerChordStrike>());
            Suspend(player.GetComponent<PlayerGuitarSpin>());
            Suspend(player);
        }
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        hasPause = true;
        Refresh();
        SelectEcho();
    }

    private void Suspend(Behaviour behaviour)
    {
        if (behaviour == null || !behaviour.enabled) return;
        suspended.Add(behaviour);
        behaviour.enabled = false;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
        // 메뉴를 열었던 E 입력은 선택 입력으로 재사용하지 않습니다.
        if (waitForERelease)
        {
            if (!keyboard.eKey.isPressed) waitForERelease = false;
            return;
        }
        if (Time.frameCount <= openedFrame || !keyboard.eKey.wasPressedThisFrame) return;
        var selected = EventSystem.current.currentSelectedGameObject;
        if (selected == null || !selected.transform.IsChildOf(transform)) return;
        var button = selected.GetComponent<UIButton>();
        if (button != null && button.IsInteractable()) button.onClick.Invoke();
    }

    private void TrackFocus(UIButton button)
    {
        var trigger = button.gameObject.AddComponent<EventTrigger>();
        var selected = new EventTrigger.Entry { eventID = EventTriggerType.Select };
        selected.callback.AddListener(_ => ShowFocus(button));
        trigger.triggers.Add(selected);
        var pointed = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        pointed.callback.AddListener(_ => { if (button.IsInteractable()) Focus(button); });
        trigger.triggers.Add(pointed);
    }

    private void Focus(UIButton button)
    {
        EventSystem.current.SetSelectedGameObject(button.gameObject);
        ShowFocus(button);
    }

    private void ShowFocus(UIButton button)
    {
        var rect = (RectTransform)selection.transform;
        rect.SetParent(button.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.SetAsLastSibling();
    }

    public void SelectEcho()
    {
        detail.SetActive(true);
        Focus(pickButton);
    }

    public void ToggleEquip()
    {
        if (EffectorEquipment.HasEchoPick) EffectorEquipment.Unequip();
        else EffectorEquipment.EquipEcho();
    }

    public void Unequip() => EffectorEquipment.Unequip();

    private void Refresh()
    {
        bool equipped = EffectorEquipment.HasEchoPick;
        equippedIcon.enabled = equipped;
        equippedButton.interactable = equipped;
        statusLabel.text = equipped ? "딜레이\n장착 중" : "장착된 이펙터 없음";
        actionLabel.text = equipped ? "해제" : "장착";
        Navigate(pickButton, equipped ? equippedButton : closeButton, null, null, equipButton);
        Navigate(equippedButton, closeButton, pickButton, null, equipButton);
        Navigate(equipButton, equipped ? equippedButton : pickButton, null, pickButton, null);
        Navigate(closeButton, null, equipped ? equippedButton : pickButton, null, equipButton);
        if (!equipped && EventSystem.current.currentSelectedGameObject == equippedButton.gameObject)
            Focus(pickButton);
    }

    private static void Navigate(UIButton button, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right
        };
    }

    public void Close() => gameObject.SetActive(false);

    private void OnDisable()
    {
        EffectorEquipment.Changed -= Refresh;
        if (hasPause)
        {
            Time.timeScale = previousScale;
            hasPause = false;
            foreach (var behaviour in suspended) if (behaviour != null) behaviour.enabled = true;
            suspended.Clear();
        }
        if (instance == this) { instance = null; closedFrame = Time.frameCount; }
        if (ownedEventSystem != null) Destroy(ownedEventSystem);
        else if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
        ownedEventSystem = previousSelection = null;
    }

#if UNITY_EDITOR
    // 에디터에서만 작성하며 실제 게임에서는 저장된 프리팹을 사용합니다.
    public void BuildLayout(Sprite icon, TMP_FontAsset uiFont, Sprite roundedPanel)
    {
        font = uiFont;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();

        var dimmer = Image("ScreenDimmer", transform, new Rect(), null);
        Stretch(dimmer.rectTransform, Vector2.zero, Vector2.one);
        dimmer.color = new Color(0, 0, 0, .8f);
        dimmer.raycastTarget = true;
        closeButton = Button("Back", transform, new Rect(16, 20, 76, 80));
        Label("Arrow", closeButton.transform, new Rect(0, 0, 76, 80), "<", 68);
        var title = Label("ScreenTitle", transform, new Rect(96, 20, 800, 80), "이펙터 교체", 56);
        title.alignment = TextAlignmentOptions.MidlineLeft;

        equippedButton = Button("EquippedEffector", transform, new Rect(56, 172, 192, 270));
        equippedIcon = Image("Icon", equippedButton.transform, new Rect(28, 8, 136, 164), icon);
        statusLabel = Label("EquippedState", equippedButton.transform, new Rect(-16, 184, 224, 80), "", 32);

        var viewport = Image("InventoryViewport", transform, new Rect(), null);
        Stretch(viewport.rectTransform, new Vector2(.02f, .08f), new Vector2(.70f, .54f));
        viewport.color = Color.clear;
        viewport.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = new GameObject("InventoryGrid", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewport.transform, false);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0, 1);
        content.anchoredPosition = content.sizeDelta = Vector2.zero;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.cellSize = new Vector2(192, 216);
        grid.spacing = new Vector2(24, 28);
        grid.padding = new RectOffset(8, 8, 8, 8);
        var fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport.rectTransform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 50;
        pickButton = Button("Delay", content, new Rect(0, 0, 192, 216));
        Image("Icon", pickButton.transform, new Rect(28, 8, 136, 164), icon);
        Label("Name", pickButton.transform, new Rect(0, 176, 192, 40), "딜레이", 34);

        var panel = Image("Details", transform, new Rect(), roundedPanel);
        Stretch(panel.rectTransform, new Vector2(.715f, .145f), new Vector2(.985f, .975f));
        panel.type = UIImage.Type.Sliced;
        panel.color = new Color32(112, 112, 112, 255);
        detail = panel.gameObject;
        var heading = Label("Title", panel.transform, new Rect(), "딜레이", 60);
        heading.alignment = TextAlignmentOptions.TopLeft;
        var description = Label("Description", panel.transform, new Rect(),
            "공격 후 0.25초 뒤에 잔상이 나타나 다시 공격합니다.\n\n잔상은 원래 공격의 25% 피해를 입힙니다.", 32);
        description.alignment = TextAlignmentOptions.TopLeft;
        description.lineSpacing = 12f;
        Stretch(heading.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(40, -132), new Vector2(-40, -42));
        Stretch(description.rectTransform, Vector2.zero, Vector2.one, new Vector2(40, 40), new Vector2(-40, -206));
        equipButton = Button("EquipToggle", transform, new Rect());
        Stretch((RectTransform)equipButton.transform, new Vector2(.755f, .035f), new Vector2(.945f, .125f));
        var actionColors = equipButton.colors;
        actionColors.normalColor = new Color32(35, 59, 77, 255);
        actionColors.highlightedColor = actionColors.selectedColor = new Color32(42, 103, 145, 255);
        actionColors.pressedColor = new Color32(24, 70, 100, 255);
        equipButton.colors = actionColors;
        actionLabel = Label("ActionLabel", equipButton.transform, new Rect(), "장착", 44);
        Stretch(actionLabel.rectTransform, Vector2.zero, Vector2.one);

        var help = Label("Controls", transform, new Rect(), "방향키 이동   Enter / E 선택   Esc 뒤로", 24);
        Stretch(help.rectTransform, new Vector2(.025f, .015f), new Vector2(.70f, .065f));
        help.alignment = TextAlignmentOptions.MidlineLeft;

        selection = new GameObject("Selection", typeof(RectTransform));
        selection.transform.SetParent(pickButton.transform, false);
        Stretch((RectTransform)selection.transform, Vector2.zero, Vector2.one);
        foreach (var edge in new[] { "Top", "Bottom", "Left", "Right" })
        {
            var line = Image(edge, selection.transform, new Rect(), null);
            line.color = new Color32(49, 87, 255, 255);
            bool horizontal = edge == "Top" || edge == "Bottom";
            var min = edge == "Top" ? Vector2.up : edge == "Right" ? Vector2.right : Vector2.zero;
            var max = edge == "Bottom" ? Vector2.right : edge == "Left" ? Vector2.up : Vector2.one;
            var inset = horizontal ? new Vector2(0, 4) : new Vector2(4, 0);
            bool farEdge = edge == "Top" || edge == "Right";
            Stretch(line.rectTransform, min, max, farEdge ? -inset : Vector2.zero, farEdge ? Vector2.zero : inset);
        }
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin = default, Vector2 offsetMax = default)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private static void Place(RectTransform rect, Rect bounds)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
        rect.sizeDelta = bounds.size;
    }

    private static UIImage Image(string name, Transform parent, Rect bounds, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(UIImage)).GetComponent<UIImage>();
        image.transform.SetParent(parent, false);
        Place(image.rectTransform, bounds);
        image.sprite = sprite;
        image.preserveAspect = sprite != null;
        image.raycastTarget = false;
        return image;
    }

    private static UIButton Button(string name, Transform parent, Rect bounds)
    {
        var image = Image(name, parent, bounds, null);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<UIButton>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = colors.disabledColor = Color.clear;
        colors.highlightedColor = colors.selectedColor = new Color(1, 1, 1, .06f);
        colors.pressedColor = new Color(1, 1, 1, .15f);
        button.colors = colors;
        return button;
    }

    private TMP_Text Label(string name, Transform parent, Rect bounds, string value, float size)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        Place(label.rectTransform, bounds);
        label.font = font;
        label.text = value;
        label.fontSize = size;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }
#endif
}
