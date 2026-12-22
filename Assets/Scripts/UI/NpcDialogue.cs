using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class NpcDialogue : MonoBehaviour
{
    private const string FontResource = "Effector/EffectorFont";
    private static readonly Color32 PanelColor = new(19, 25, 35, 255);
    private static readonly Color32 AccentColor = new(255, 193, 121, 255);
    private static readonly Color32 TextColor = new(246, 241, 232, 255);
    private static readonly Color32 SecondaryColor = new(167, 184, 201, 255);
    private static NpcDialogue current;
    private static int closedFrame = -1;

    [Serializable]
    private sealed class Script
    {
        public string greeting;
        public Line[] beforeFactory;
        public Line[] afterFactory;
        public Line[] afterConstruction;
    }

    [Serializable]
    private sealed class Line
    {
        public string speaker;
        public string text;
    }

    public static bool BlocksWorldInput => current != null || closedFrame == Time.frameCount;

    private readonly List<Behaviour> suspended = new();
    private GameObject ownedEventSystem;
    private Line[] lines;
    private int lineIndex;
    private int inputFrame;
    private float previousTimeScale;
    private TMP_Text speaker, body, nextLabel;
    private TMP_Text[] choices;
    private int selectedChoice;
    private bool openingSkills;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
        closedFrame = -1;
    }

    public static bool TryOpen(TextAsset source, PlayerMovement player, string npcName, bool offersSkillMenu)
    {
        if (source == null || player == null || EffectorMenu.BlocksWorldInput) return false;

        var script = JsonUtility.FromJson<Script>(source.text);
        var conversation = BossProgress.IsCleared("SteelFrame_Backdrop") ? script?.afterConstruction :
            BossProgress.IsCleared("Boss01_Arena") ? script?.afterFactory : script?.beforeFactory;
        var font = Resources.Load<TMP_FontAsset>(FontResource);
        if (conversation == null || conversation.Length == 0 || font == null)
        {
            Debug.LogError($"[NPC 대화] {source.name}의 대사 또는 대화용 폰트가 없습니다.", source);
            return false;
        }

        var root = new GameObject("NPC Dialogue", typeof(RectTransform));
        var dialogue = root.AddComponent<NpcDialogue>();
        dialogue.Build(font, offersSkillMenu);
        dialogue.lines = conversation;
        if (offersSkillMenu)
        {
            dialogue.speaker.text = npcName;
            dialogue.body.text = script.greeting;
            dialogue.nextLabel.transform.parent.gameObject.SetActive(false);
            dialogue.FocusChoice(0);
        }
        else
            dialogue.ShowLine();
        dialogue.inputFrame = Time.frameCount;
        current = dialogue;
        dialogue.PausePlayer(player);
        return true;
    }

    private void PausePlayer(PlayerMovement player)
    {
        // 히트스톱이 적용 중이면 원래 속도를 돌려받은 뒤 대화를 시작한다.
        Suspend(player.GetComponent<PlayerHitStop>());
        Suspend(player.GetComponent<PlayerAttack>());
        Suspend(player.GetComponent<PlayerChordStrike>());
        Suspend(player.GetComponent<PlayerGuitarSpin>());
        Suspend(player.GetComponent<PlayerRockAndRoll>());
        Suspend(player);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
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
        if (keyboard == null || inputFrame == Time.frameCount) return;
        bool confirm = keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                       keyboard.numpadEnterKey.wasPressedThisFrame;
        if (keyboard.escapeKey.wasPressedThisFrame)
            Close();
        else if (choices != null && choices[0].gameObject.activeInHierarchy)
        {
            if (keyboard.leftArrowKey.wasPressedThisFrame) FocusChoice(0);
            if (keyboard.rightArrowKey.wasPressedThisFrame) FocusChoice(1);
            if (confirm) Choose(selectedChoice);
        }
        else if (confirm)
            Advance();
    }

    private void FocusChoice(int index)
    {
        selectedChoice = index;
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i].color = i == index ? PanelColor : TextColor;
            choices[i].GetComponentInParent<Image>().color = i == index ? AccentColor : new Color32(46, 57, 73, 255);
        }
    }

    private void Choose(int index)
    {
        if (inputFrame == Time.frameCount) return;
        inputFrame = Time.frameCount;
        if (index == 1)
        {
            openingSkills = true;
            return;
        }

        foreach (var choice in choices)
            choice.transform.parent.gameObject.SetActive(false);
        nextLabel.transform.parent.gameObject.SetActive(true);
        ShowLine();
    }

    private void LateUpdate()
    {
        if (!openingSkills) return;
        // UI 입력 처리가 끝난 뒤 대화의 일시정지를 장비 메뉴에 넘긴다.
        Close();
        EffectorMenu.ShowSkills();
    }

    private void Advance()
    {
        if (inputFrame == Time.frameCount) return;
        inputFrame = Time.frameCount;
        if (++lineIndex == lines.Length)
            Close();
        else
            ShowLine();
    }

    private void ShowLine()
    {
        var line = lines[lineIndex];
        speaker.text = line.speaker;
        speaker.color = line.speaker == "주인공" ? new Color32(143, 218, 221, 255) : AccentColor;
        body.text = line.text;
        nextLabel.text = lineIndex == lines.Length - 1 ? "마치기  [E]" : "다음  [E]";
    }

    private void Close()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDisable()
    {
        if (current != this) return;
        current = null;
        if (!openingSkills) closedFrame = Time.frameCount;
        Time.timeScale = previousTimeScale;
        foreach (var behaviour in suspended)
            if (behaviour != null) behaviour.enabled = true;
        suspended.Clear();
        if (ownedEventSystem != null) Destroy(ownedEventSystem);
    }

    private void Build(TMP_FontAsset font, bool offersSkillMenu)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 210;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            ownedEventSystem = new GameObject("Dialogue Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            ownedEventSystem.transform.SetParent(transform, false);
        }

        AddPanel("Backdrop", transform, Vector2.zero, Vector2.one, new Color32(8, 12, 20, 103));
        var plate = AddPanel("Dialogue Box", transform, new Vector2(0.12f, 0f), new Vector2(0.88f, 0f),
            new Color32(19, 25, 35, 224));
        plate.rectTransform.offsetMin = new Vector2(0f, 32f);
        plate.rectTransform.offsetMax = new Vector2(0f, 239f);
        var panel = plate.rectTransform;
        var trim = AddPanel("Top Rule", panel, Vector2.up, Vector2.one, AccentColor);
        trim.rectTransform.offsetMin = new Vector2(0f, -3f);
        AddText("디스토션 은신처", panel, font, 18f, SecondaryColor, TextAlignmentOptions.MidlineLeft,
            Vector2.up, Vector2.one, new Vector2(25f, -35f), new Vector2(-25f, -9f));
        speaker = AddText("", panel, font, 29f, AccentColor, TextAlignmentOptions.MidlineLeft,
            Vector2.up, Vector2.one, new Vector2(25f, -71f), new Vector2(-175f, -36f));
        body = AddText("", panel, font, 27f, TextColor, TextAlignmentOptions.TopLeft,
            Vector2.zero, Vector2.one, new Vector2(25f, 55f), new Vector2(-25f, -81f));
        body.textWrappingMode = TextWrappingModes.Normal;
        body.enableAutoSizing = true;
        body.fontSizeMin = 19f;
        body.fontSizeMax = 27f;

        AddButton("닫기  [Esc]", panel, font, Vector2.one, Vector2.one, new Vector2(-151f, -57f),
            new Vector2(-24f, -18f), new Color32(46, 57, 73, 255), TextColor, Close);
        nextLabel = AddButton("", panel, font, Vector2.right, Vector2.right, new Vector2(-171f, 13f),
            new Vector2(-24f, 52f), AccentColor, PanelColor, Advance);

        if (offersSkillMenu)
        {
            var buttonColor = new Color32(46, 57, 73, 255);
            var center = new Vector2(0.5f, 0f);
            choices = new[]
            {
                AddButton("로봇들에 대해 듣기", panel, font, Vector2.zero, center, new Vector2(25f, 14f),
                    new Vector2(-6f, 52f), buttonColor, TextColor, () => Choose(0)),
                AddButton("연주스킬교체", panel, font, center, Vector2.right, new Vector2(6f, 14f),
                    new Vector2(-25f, 52f), buttonColor, TextColor, () => Choose(1))
            };
        }
    }

    private static TMP_Text AddButton(string label, Transform parent, TMP_FontAsset font, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 min, Vector2 max, Color background, Color foreground, UnityEngine.Events.UnityAction clicked)
    {
        var image = AddPanel(string.IsNullOrEmpty(label) ? "Next Button" : label, parent, anchorMin, anchorMax, background);
        image.rectTransform.offsetMin = min;
        image.rectTransform.offsetMax = max;
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(clicked);
        return AddText(label, image.transform, font, 20f, foreground, TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private static Image AddPanel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Position(image.rectTransform, parent, min, max, Vector2.zero, Vector2.zero);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text AddText(string text, Transform parent, TMP_FontAsset font, float size, Color color,
        TextAlignmentOptions alignment, Vector2 min, Vector2 max, Vector2 insetMin, Vector2 insetMax)
    {
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        Position(label.rectTransform, parent, min, max, insetMin, insetMax);
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.richText = false;
        return label;
    }

    private static void Position(RectTransform rect, Transform parent, Vector2 min, Vector2 max,
        Vector2 insetMin, Vector2 insetMax)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = insetMin;
        rect.offsetMax = insetMax;
    }
}
