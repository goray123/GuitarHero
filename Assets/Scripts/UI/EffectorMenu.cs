using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class EffectorMenu : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private UnityEngine.UI.Button pickButton, equipButton, equippedButton, closeButton;
    [SerializeField] private UnityEngine.UI.Image equippedIcon;
    [SerializeField] private TMP_Text actionLabel, statusLabel;
    [SerializeField] private GameObject detail, selection;
    private static EffectorMenu instance;
    private static int closedFrame = -1;
    private readonly List<Behaviour> suspended = new List<Behaviour>();
    private GameObject ownedEventSystem;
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
        var prefab = Resources.Load<EffectorMenu>("Effector/EffectorMenu");
        if (prefab != null) Instantiate(prefab);
    }

    private void Awake()
    {
        instance = this;
        openedFrame = Time.frameCount;
        waitForERelease = Keyboard.current != null && Keyboard.current.eKey.isPressed;
        if (EventSystem.current == null)
            ownedEventSystem = new GameObject("EffectorEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        pickButton.onClick.AddListener(SelectEcho);
        equippedButton.onClick.AddListener(Unequip);
        equipButton.onClick.AddListener(ToggleEquip);
        closeButton.onClick.AddListener(Close);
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
        SelectEcho();
        EventSystem.current?.SetSelectedGameObject(pickButton.gameObject);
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
        // 메뉴를 열었던 E 입력으로 즉시 장착되지 않게 새 입력만 받습니다.
        if (waitForERelease)
        {
            if (!keyboard.eKey.isPressed) waitForERelease = false;
            return;
        }
        if (Time.frameCount > openedFrame && keyboard.eKey.wasPressedThisFrame && detail.activeSelf)
            ToggleEquip();
    }

    public void SelectEcho() { detail.SetActive(true); selection.SetActive(true); Refresh(); }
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
        statusLabel.text = equipped ? "장착 중" : "장착된 피크 없음";
        actionLabel.text = equipped ? "E  해제" : "E  장착";
    }
    public void Close() { gameObject.SetActive(false); Destroy(gameObject); }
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
    }

    // 에디터에서 프리팹을 작성할 때만 호출. 실제 게임은 저장된 계층을 사용합니다.
    public void BuildLayout(Sprite backdrop, Sprite pick, TMP_FontAsset uiFont)
    {
        font = uiFont;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        canvas.pixelPerfect = true;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1672, 941);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();
        var blocker = Image("BackdropBlocker", transform, new Rect(0, 0, 1672, 941), null);
        blocker.color = Color.clear;
        blocker.raycastTarget = true;
        blocker.rectTransform.anchorMin = Vector2.zero;
        blocker.rectTransform.anchorMax = Vector2.one;
        blocker.rectTransform.offsetMin = blocker.rectTransform.offsetMax = Vector2.zero;
        var bodyBacking = Image("OpaqueCabinetInterior", transform, new Rect(115, 118, 1440, 765), null);
        bodyBacking.color = new Color32(10, 10, 15, 255);
        bodyBacking.rectTransform.anchorMin = bodyBacking.rectTransform.anchorMax = new Vector2(.5f, .5f);
        bodyBacking.rectTransform.anchoredPosition = new Vector2(115 - 836, 470.5f - 118);
        var plate = Image("PickPanel", transform, new Rect(0, 0, 1672, 941), backdrop);
        plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = new Vector2(.5f, .5f);
        plate.rectTransform.pivot = new Vector2(.5f, .5f);
        plate.rectTransform.anchoredPosition = Vector2.zero;
        var root = plate.transform;
        equippedButton = Button("EquippedPick", root, new Rect(208, 360, 115, 96), null);
        equippedIcon = Image("PickIcon", equippedButton.transform, new Rect(8, 3, 96, 90), pick);
        statusLabel = Label("EquippedState", root, new Rect(350, 375, 510, 65), "", 32);
        statusLabel.alignment = TextAlignmentOptions.MidlineLeft;
        statusLabel.color = new Color32(67, 221, 227, 255);
        pickButton = Button("EchoPick", root, new Rect(193, 500, 110, 105), null);
        Image("PickIcon", pickButton.transform, new Rect(8, 8, 94, 89), pick);
        selection = new GameObject("Selection", typeof(RectTransform));
        selection.transform.SetParent(pickButton.transform, false);
        Place((RectTransform)selection.transform, new Rect(0, 0, 110, 105));
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2) * 106, y = (i / 2) * 101;
            var v = Image("CornerVertical", selection.transform, new Rect(x, y == 0 ? 0 : 87, 4, 18), null);
            var h = Image("CornerHorizontal", selection.transform, new Rect(x == 0 ? 0 : 92, y, 18, 4), null);
            v.color = h.color = new Color32(66, 244, 244, 255);
        }
        detail = new GameObject("Details", typeof(RectTransform));
        detail.transform.SetParent(root, false);
        Place((RectTransform)detail.transform, new Rect(0, 0, 1672, 941));
        Label("Title", detail.transform, new Rect(1030, 350, 440, 70), "잔상 피크", 48);
        Image("Preview", detail.transform, new Rect(1140, 455, 220, 175), pick);
        var description = Label("Description", detail.transform, new Rect(1035, 638, 435, 110), "0.25초 뒤, 잔상이\n25%의 피해로 공격합니다.", 32);
        description.lineSpacing = 12f;
        equipButton = Button("EquipToggle", detail.transform, new Rect(1135, 762, 230, 52), null);
        var actionColors = equipButton.colors;
        actionColors.normalColor = new Color32(38, 69, 77, 255);
        actionColors.highlightedColor = actionColors.selectedColor = new Color32(49, 105, 115, 255);
        actionColors.pressedColor = new Color32(22, 48, 54, 255);
        equipButton.colors = actionColors;
        actionLabel = Label("ActionLabel", equipButton.transform, new Rect(0, 0, 230, 52), "장착", 32);
        closeButton = Button("Close", root, new Rect(1370, 152, 130, 50), null);
        Label("CloseLabel", closeButton.transform, new Rect(0, 0, 130, 50), "닫기 ×", 28);
    }

    private static void Place(RectTransform rect, Rect bounds)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
        rect.sizeDelta = bounds.size;
    }
    private static UnityEngine.UI.Image Image(string name, Transform parent, Rect bounds, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        image.transform.SetParent(parent, false);
        Place(image.rectTransform, bounds);
        image.sprite = sprite;
        image.preserveAspect = sprite != null;
        image.raycastTarget = false;
        return image;
    }
    private static UnityEngine.UI.Button Button(string name, Transform parent, Rect bounds, Sprite sprite)
    {
        var image = Image(name, parent, bounds, sprite);
        image.color = Color.white;
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.clear;
        colors.disabledColor = Color.clear;
        colors.highlightedColor = new Color(.5f, 1, 1, .12f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.5f, 1, 1, .25f);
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
        label.color = new Color32(232, 222, 203, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }
}
