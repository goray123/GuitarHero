using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SkillTag = SkillEquipment.Tag;
using UIButton = UnityEngine.UI.Button;
using UIImage = UnityEngine.UI.Image;

public class EffectorMenu : MonoBehaviour
{
    private const string BossMenuResource = "UI/BossSelectionMenu";

    [System.Serializable]
    public class BossEntry
    {
        [Tooltip("목록과 설명에 표시할 보스 이름")] public string displayName;
        [Tooltip("보스 이름 위에 표시할 이명")] public string subtitle;
        [Tooltip("전투 장소 이름")] public string location;
        [TextArea, Tooltip("보스 특징 설명")] public string description;
        [Range(1, 5), Tooltip("난이도 마름모 개수")] public int difficulty = 1;
        [Tooltip("획득 가능한 별 조건을 위에서부터 순서대로 표시")] public string[] objectives;
        [Tooltip("목록과 상세에서 공유할 보스 초상")] public Sprite portrait;
        [Tooltip("빌드 목록에 등록한 보스 씬 이름")] public string sceneName;
        [Tooltip("해금에 필요한 보스 씬. 비워 두면 처음부터 도전 가능")] public string prerequisiteScene;
    }

    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private UIButton pickButton, equipButton, equippedButton, closeButton;
    [SerializeField] private UIButton[] effectorButtons;
    private int selectedEffector;
    [SerializeField] private UIImage equippedIcon;
    [SerializeField] private TMP_Text actionLabel, statusLabel;
    [SerializeField] private GameObject detail, selection;
    [SerializeField] private bool isSkillMenu;
    [SerializeField] private UIButton[] skillButtons, skillSlots;
    [SerializeField] private UIImage[] skillSlotIcons;
    [SerializeField] private TMP_Text[] skillSlotLabels;
    [SerializeField] private TMP_Text skillTitle, skillDescription, skillCount;
    private static readonly (SkillTag tag, string label, Color32 color)[] skillTagStyles =
    {
        (SkillTag.Cancel, "캔슬", new Color32(219, 186, 255, 255)),
        (SkillTag.Cancelable, "캔슬 가능", new Color32(168, 202, 255, 255)),
        (SkillTag.Damage, "데미지", new Color32(255, 186, 132, 255)),
        (SkillTag.Movement, "이동", new Color32(115, 227, 215, 255)),
        (SkillTag.Defense, "방어", new Color32(184, 226, 134, 255)),
        (SkillTag.Burst, "버스트딜", new Color32(255, 151, 175, 255))
    };
    private RectTransform[] skillTagBadges;
    [SerializeField] private bool isBossMenu;
    [SerializeField] private BossEntry[] bosses;
    [SerializeField] private UIButton[] bossButtons;
    [SerializeField] private TMP_Text[] bossStates;
    [SerializeField] private TMP_Text bossTitle, bossSubtitle, bossDifficulty, bossLocation, bossDescription;
    [SerializeField] private TMP_Text[] bossObjectives;
    [SerializeField] private BossStarIcon[] bossObjectiveStars, bossCardStars;
    [SerializeField] private GameObject bossObjectivePanel;
    [SerializeField] private UIImage bossPortrait;
    private int selectedBoss, bossSelectedFrame;
    private bool transitioning;
    private int selectedSkill;
    private static EffectorMenu instance;
    private static int closedFrame = -1;
    private readonly List<Behaviour> suspended = new List<Behaviour>();
    private GameObject ownedEventSystem, previousSelection;
    private float previousScale;
    private bool hasPause;
    private int openedFrame;
    private bool waitForERelease;
    public static bool IsOpen => instance != null;
    public bool IsSkillMenu => isSkillMenu;
    public bool IsBossMenu => isBossMenu;
    public static bool BlocksWorldInput => IsOpen || closedFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; closedFrame = -1; }

    public static void Show() => ShowMenu(false);
    public static void ShowSkills() => ShowMenu(true);
    public static void ShowBosses() => ShowMenu(false, true);

    internal static string[] GetBossObjectives(string sceneName)
    {
        var catalog = Resources.Load<EffectorMenu>(BossMenuResource);
        return catalog == null ? null : System.Array.Find(catalog.bosses, boss => boss.sceneName == sceneName)?.objectives;
    }

    private static void ShowMenu(bool skills, bool bossSelection = false)
    {
        if (BlocksWorldInput) return;
        foreach (var menu in FindObjectsByType<EffectorMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (menu.isSkillMenu == skills && menu.isBossMenu == bossSelection) { menu.gameObject.SetActive(true); return; }
        var prefab = Resources.Load<EffectorMenu>(bossSelection ? BossMenuResource : skills ? "Skills/SkillMenu" : "Effector/EffectorMenu");
        if (prefab != null) Instantiate(prefab);
    }

    private void Awake()
    {
        if (isBossMenu)
        {
            for (int i = 0; i < bossButtons.Length; i++)
            {
                int boss = i;
                bossButtons[i].onClick.AddListener(() => SelectBoss(boss));
                TrackFocus(bossButtons[i]);
            }
        }
        else if (isSkillMenu)
        {
            for (int i = 0; i < skillButtons.Length; i++)
            {
                int skill = i;
                skillButtons[i].onClick.AddListener(() => SelectSkill(skill));
                TrackFocus(skillButtons[i]);
            }
            for (int i = 0; i < skillSlots.Length; i++)
            {
                int slot = i;
                skillSlots[i].onClick.AddListener(() => InspectSlot(slot));
                TrackFocus(skillSlots[i]);
            }
        }
        else
        {
            EnsureEffectorChoices();
            for (int i = 0; i < effectorButtons.Length; i++)
            {
                int index = i;
                effectorButtons[i].onClick.AddListener(() => SelectEffector(index));
                TrackFocus(effectorButtons[i]);
            }
            equippedButton.onClick.AddListener(() =>
            {
                int index = System.Array.IndexOf(EffectorEquipment.Ids, EffectorEquipment.EquippedId);
                if (index >= 0) SelectEffector(index);
            });
            TrackFocus(equippedButton);
        }
        equipButton.onClick.AddListener(ToggleEquip);
        closeButton.onClick.AddListener(Close);
        foreach (var button in new[] { equipButton, closeButton })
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
        if (isSkillMenu) SkillEquipment.Changed += Refresh;
        var player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            // 먼저 히트스톱의 시간 소유권을 반환한 후 메뉴가 일시정지를 소유합니다.
            Suspend(player.GetComponent<PlayerHitStop>());
            Suspend(player.GetComponent<PlayerAttack>());
            Suspend(player.GetComponent<PlayerChordStrike>());
            Suspend(player.GetComponent<PlayerGuitarSpin>());
            Suspend(player.GetComponent<PlayerRockAndRoll>());
            Suspend(player);
        }
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        hasPause = true;
        selectedSkill = 0;
        selectedEffector = 0;
        selectedBoss = 0;
        bossSelectedFrame = openedFrame;
        transitioning = false;
        detail.SetActive(true);
        Refresh();
        Focus(isBossMenu ? bossButtons[0] : isSkillMenu ? skillButtons[0] : pickButton);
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
        if (isBossMenu)
        {
            var cancel = new EventTrigger.Entry { eventID = EventTriggerType.Cancel };
            cancel.callback.AddListener(_ => Close());
            trigger.triggers.Add(cancel);
        }
    }

    private void Focus(UIButton button)
    {
        EventSystem.current.SetSelectedGameObject(button.gameObject);
        ShowFocus(button);
    }

    private void ShowFocus(UIButton button)
    {
        if (isBossMenu)
        {
            int boss = System.Array.IndexOf(bossButtons, button);
            if (boss >= 0 && selectedBoss != boss)
            {
                selectedBoss = boss;
                Refresh();
            }
        }
        else if (isSkillMenu)
        {
            int skill = System.Array.IndexOf(skillButtons, button);
            int slot = System.Array.IndexOf(skillSlots, button);
            if (slot >= 0) skill = SkillEquipment.AtSlot(slot);
            if (skill >= 0 && selectedSkill != skill)
            {
                selectedSkill = skill;
                Refresh();
            }
        }
        else
        {
            int index = System.Array.IndexOf(effectorButtons, button);
            if (button == equippedButton) index = System.Array.IndexOf(EffectorEquipment.Ids, EffectorEquipment.EquippedId);
            if (index >= 0 && selectedEffector != index)
            {
                selectedEffector = index;
                Refresh();
            }
        }
        var rect = (RectTransform)selection.transform;
        rect.SetParent(button.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.SetAsLastSibling();
    }

    public void SelectEcho()
    {
        SelectEffector(0);
    }

    private void SelectEffector(int index)
    {
        selectedEffector = index;
        detail.SetActive(true);
        Refresh();
        Focus(equipButton);
    }

    public void ToggleEquip()
    {
        if (isBossMenu) { ChallengeBoss(); return; }
        if (isSkillMenu)
        {
            if (SkillEquipment.IsEquipped(selectedSkill)) SkillEquipment.Unequip(selectedSkill);
            else SkillEquipment.TryEquip(selectedSkill);
            return;
        }
        string id = EffectorEquipment.Ids[selectedEffector];
        if (EffectorEquipment.EquippedId == id) EffectorEquipment.Unequip();
        else EffectorEquipment.Equip(id);
    }

    public void Unequip()
    {
        if (isSkillMenu) SkillEquipment.Unequip(selectedSkill);
        else EffectorEquipment.Unequip();
    }

    private void Refresh()
    {
        if (isBossMenu) { RefreshBosses(); return; }
        if (isSkillMenu) { RefreshSkills(); return; }
        bool equipped = EffectorEquipment.HasEffector;
        string selectedId = EffectorEquipment.Ids[selectedEffector];
        equippedIcon.enabled = equipped;
        equippedIcon.sprite = EffectorEquipment.Icon(EffectorEquipment.EquippedId);
        equippedButton.interactable = equipped;
        statusLabel.text = equipped ? EffectorEquipment.Name(EffectorEquipment.EquippedId) + "\n장착 중" : "장착된 이펙터 없음";
        actionLabel.text = selectedId == EffectorEquipment.EquippedId ? "해제" : "장착";
        detail.transform.Find("Title").GetComponent<TMP_Text>().text = EffectorEquipment.Name(selectedId);
        detail.transform.Find("Description").GetComponent<TMP_Text>().text = EffectorEquipment.Description(selectedId);
        for (int i = 0; i < effectorButtons.Length; i++)
            Navigate(effectorButtons[i], equipped ? equippedButton : closeButton, null,
                i > 0 ? effectorButtons[i - 1] : null, i + 1 < effectorButtons.Length ? effectorButtons[i + 1] : equipButton);
        Navigate(equippedButton, closeButton, pickButton, null, equipButton);
        Navigate(equipButton, equipped ? equippedButton : pickButton, null, effectorButtons[selectedEffector], null);
        Navigate(closeButton, null, equipped ? equippedButton : pickButton, null, equipButton);
        if (!equipped && EventSystem.current.currentSelectedGameObject == equippedButton.gameObject)
            Focus(pickButton);
    }

    public void EnsureEffectorChoices()
    {
        if (effectorButtons != null && effectorButtons.Length == EffectorEquipment.Ids.Length) return;
        effectorButtons = new UIButton[EffectorEquipment.Ids.Length];
        for (int i = 0; i < effectorButtons.Length; i++)
        {
            var button = i == 0 ? pickButton : Instantiate(pickButton, pickButton.transform.parent);
            button.name = i == 0 ? "Delay" : EffectorEquipment.Ids[i];
            if (i > 0)
            {
                var border = button.transform.Find("Selection");
                if (border != null)
                {
                    border.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(border.gameObject); else DestroyImmediate(border.gameObject);
                }
            }
            var icon = button.transform.Find("Icon").GetComponent<UIImage>();
            icon.sprite = EffectorEquipment.Icon(EffectorEquipment.Ids[i]);
            var label = button.transform.Find("Name").GetComponent<TMP_Text>();
            label.text = EffectorEquipment.Name(EffectorEquipment.Ids[i]);
            label.enableAutoSizing = true;
            label.fontSizeMin = 22;
            label.fontSizeMax = 34;
            effectorButtons[i] = button;
        }
    }

    private void SelectSkill(int skill)
    {
        selectedSkill = skill;
        Refresh();
        Focus(equipButton);
    }

    private bool IsBossUnlocked(BossEntry boss) => string.IsNullOrEmpty(boss.prerequisiteScene) || BossProgress.IsCleared(boss.prerequisiteScene);

    private void SelectBoss(int boss)
    {
        selectedBoss = boss;
        bossSelectedFrame = Time.frameCount;
        Refresh();
        Focus(equipButton);
    }

    private void RefreshBosses()
    {
        var boss = bosses[selectedBoss];
        bool unlocked = IsBossUnlocked(boss);
        bossTitle.text = unlocked ? boss.displayName : "???";
        bossSubtitle.text = unlocked ? boss.subtitle : "미확인 보스";
        bossDifficulty.gameObject.SetActive(unlocked && boss.difficulty > 0);
        bossDifficulty.text = DifficultyText(boss.difficulty);
        bossLocation.text = unlocked ? "전투 장소 · " + boss.location : "잠긴 의뢰";
        bossPortrait.sprite = boss.portrait;
        bossPortrait.color = unlocked ? Color.white : Color.black;
        bossDescription.text = unlocked ? boss.description : UnlockDescription(boss);
        bool showObjectives = unlocked && boss.objectives != null && boss.objectives.Length == BossProgress.StarCount;
        bossObjectivePanel.SetActive(showObjectives);
        if (showObjectives)
        {
            BossStars stars = BossProgress.GetStars(boss.sceneName);
            for (int i = 0; i < BossProgress.StarCount; i++)
            {
                bossObjectives[i].text = boss.objectives[i];
                bossObjectiveStars[i].SetEarned(BossProgress.HasStar(stars, i));
            }
        }
        actionLabel.text = unlocked ? "도전하기" : "잠김";
        for (int i = 0; i < bosses.Length; i++)
        {
            bool available = IsBossUnlocked(bosses[i]);
            bossStates[i].text = !available ? "잠김" : BossProgress.IsCleared(bosses[i].sceneName) ? "클리어" : "도전 가능";
            BossStars stars = BossProgress.GetStars(bosses[i].sceneName);
            for (int j = 0; j < BossProgress.StarCount; j++)
            {
                var icon = bossCardStars[i * BossProgress.StarCount + j];
                icon.gameObject.SetActive(available && bosses[i].objectives?.Length == BossProgress.StarCount);
                icon.SetEarned(BossProgress.HasStar(stars, j));
            }
            bossButtons[i].transform.Find("Icon").GetComponent<UIImage>().color = available ? Color.white : Color.black;
            bossButtons[i].transform.Find("Name").GetComponent<TMP_Text>().text = available ? bosses[i].displayName : "???";
            Navigate(bossButtons[i], i >= 3 ? bossButtons[i - 3] : closeButton,
                i + 3 < bosses.Length ? bossButtons[i + 3] : null,
                i % 3 > 0 ? bossButtons[i - 1] : null,
                i % 3 < 2 && i + 1 < bosses.Length ? bossButtons[i + 1] : equipButton);
        }
        Navigate(equipButton, closeButton, null, bossButtons[selectedBoss], null);
        Navigate(closeButton, null, bossButtons[0], null, equipButton);
        // 잠긴 항목도 설명과 해금 조건을 보고 목록으로 돌아갈 수 있게 합니다.
        equipButton.interactable = true;
    }

    private static string DifficultyText(int difficulty) => "난이도  " + new string('◆', Mathf.Clamp(difficulty, 1, 5));

    private string UnlockDescription(BossEntry boss)
    {
        var prerequisite = System.Array.Find(bosses, entry => entry.sceneName == boss.prerequisiteScene);
        return prerequisite == null ? "앞선 의뢰를 클리어하면 해금됩니다." : prerequisite.displayName + " 클리어 시 해금됩니다.";
    }

    private void ChallengeBoss()
    {
        var boss = bosses[selectedBoss];
        if (transitioning || Time.frameCount <= bossSelectedFrame || !IsBossUnlocked(boss)) return;
        if (!Application.CanStreamedLevelBeLoaded(boss.sceneName))
        {
            bossDescription.text = "아직 도전할 수 없습니다.";
            Debug.LogError("[보스 선택] 빌드 씬 목록에서 " + boss.sceneName + " 씬을 찾을 수 없습니다.", this);
            return;
        }
        transitioning = true;
        Close();
        SceneManager.LoadScene(boss.sceneName, LoadSceneMode.Single);
    }

    private void InspectSlot(int slot)
    {
        int skill = SkillEquipment.AtSlot(slot);
        if (skill < 0) return;
        selectedSkill = skill;
        Refresh();
        Focus(skillSlots[slot]);
    }

    private void RefreshSkills()
    {
        int focusedSlot = EventSystem.current == null ? -1 :
            System.Array.FindIndex(skillSlots, button => button.gameObject == EventSystem.current.currentSelectedGameObject);
        int count = SkillEquipment.EquippedCount;
        skillCount.text = $"장착 스킬 {count} / {SkillEquipment.Capacity}";
        skillTitle.text = SkillEquipment.Name(selectedSkill);
        RefreshSkillTags(selectedSkill);
        skillDescription.text = $"사용 키  {SkillEquipment.Key(selectedSkill)}\n\n{SkillEquipment.Description(selectedSkill)}";
        for (int i = 0; i < skillButtons.Length; i++)
            skillButtons[i].transform.Find("Key").GetComponent<TMP_Text>().text = SkillEquipment.Key(i);
        bool equipped = SkillEquipment.IsEquipped(selectedSkill);
        bool full = !equipped && count >= SkillEquipment.Capacity;
        actionLabel.text = equipped ? "해제" : full ? "슬롯 가득 참" : "장착";
        // 가득 찬 버튼도 포커스를 유지해 방향키로 목록에 돌아갈 수 있게 합니다.
        equipButton.interactable = true;
        for (int slot = 0; slot < skillSlots.Length; slot++)
        {
            int skill = SkillEquipment.AtSlot(slot);
            skillSlots[slot].interactable = skill >= 0;
            skillSlotIcons[slot].enabled = skill >= 0;
            skillSlotIcons[slot].sprite = skill >= 0 ? SkillEquipment.Icon(skill) : null;
            skillSlotLabels[slot].text = skill >= 0 ? $"{SkillEquipment.Name(skill)}\n{SkillEquipment.SlotKey(slot)} · 장착 중" : $"{SkillEquipment.SlotKey(slot)} · 빈 슬롯";
            Navigate(skillSlots[slot], closeButton, skillButtons[Mathf.Max(0, skill)],
                slot > 0 ? skillSlots[slot - 1] : null,
                slot + 1 < count ? skillSlots[slot + 1] : equipButton);
        }
        var upper = count > 0 ? skillSlots[0] : closeButton;
        for (int i = 0; i < skillButtons.Length; i++)
            Navigate(skillButtons[i], upper, null, i > 0 ? skillButtons[i - 1] : null,
                i + 1 < skillButtons.Length ? skillButtons[i + 1] : equipButton);
        Navigate(equipButton, upper, null, skillButtons[selectedSkill], null);
        Navigate(closeButton, null, upper == closeButton ? skillButtons[0] : upper, null, equipButton);
        if (focusedSlot >= 0 && SkillEquipment.AtSlot(focusedSlot) != selectedSkill)
            Focus(skillButtons[selectedSkill]);
    }

    private void RefreshSkillTags(int skill)
    {
        const float inset = 40f, top = 116f, height = 48f, gap = 10f;
        if (skillTagBadges == null)
        {
            var row = new GameObject("SkillTags", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(detail.transform, false);
            Place(row, new Rect(inset, top, 0f, 0f));
            var sprite = detail.GetComponent<UIImage>().sprite;
            skillTagBadges = new RectTransform[skillTagStyles.Length];
            for (int i = 0; i < skillTagStyles.Length; i++)
            {
                var (_, caption, color) = skillTagStyles[i];
                var border = Image(caption, row, new Rect(), sprite);
                border.type = UIImage.Type.Sliced;
                border.color = color;
                border.pixelsPerUnitMultiplier = .5f;
                var fill = Image("Fill", border.transform, new Rect(), sprite);
                fill.type = UIImage.Type.Sliced;
                fill.pixelsPerUnitMultiplier = border.pixelsPerUnitMultiplier;
                fill.color = Color.Lerp(new Color32(25, 23, 33, 255), color, .09f);
                Stretch(fill.rectTransform, Vector2.zero, Vector2.one, Vector2.one * 2f, Vector2.one * -2f);
                var label = Label("Label", border.transform, new Rect(), caption, 26f);
                Stretch(label.rectTransform, Vector2.zero, Vector2.one);
                label.color = color;
                border.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(label.GetPreferredValues(caption).x) + 24f, height);
                skillTagBadges[i] = border.rectTransform;
            }
        }

        var tags = SkillEquipment.Tags(skill);
        float x = 0f, y = 0f;
        float availableWidth = skillTitle.rectTransform.rect.width;
        for (int i = 0; i < skillTagStyles.Length; i++)
        {
            var badge = skillTagBadges[i];
            bool visible = (tags & skillTagStyles[i].tag) != 0;
            badge.gameObject.SetActive(visible);
            if (!visible) continue;
            if (x > 0f && availableWidth > 0f && x + badge.sizeDelta.x > availableWidth)
            {
                x = 0f;
                y += height + gap;
            }
            badge.anchoredPosition = new Vector2(x, -y);
            x += badge.sizeDelta.x + gap;
        }
        var description = skillDescription.rectTransform;
        description.offsetMax = new Vector2(description.offsetMax.x, -206f - y);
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
        if (isSkillMenu) SkillEquipment.Changed -= Refresh;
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
    public void BuildBossLayout(BossEntry[] entries, TMP_FontAsset uiFont, Sprite roundedPanel)
    {
        BuildLayout(entries[0].portrait, uiFont, roundedPanel);
        isBossMenu = true;
        bosses = entries;
        DestroyImmediate(equippedButton.gameObject);
        equippedButton = null;
        equippedIcon = null;
        statusLabel = null;
        transform.Find("ScreenTitle").GetComponent<TMP_Text>().text = "보스 선택";
        var caption = Label("BossListTitle", transform, new Rect(56, 140, 800, 48), "도전 의뢰", 32);
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        var viewport = (RectTransform)transform.Find("InventoryViewport");
        Stretch(viewport, new Vector2(.025f, .11f), new Vector2(.63f, .80f));
        var grid = viewport.GetComponentInChildren<GridLayoutGroup>();
        grid.constraintCount = 3;
        grid.cellSize = new Vector2(360, 420);
        grid.spacing = new Vector2(24, 28);
        bossButtons = new UIButton[entries.Length];
        bossStates = new TMP_Text[entries.Length];
        bossCardStars = new BossStarIcon[entries.Length * BossProgress.StarCount];
        for (int i = 0; i < entries.Length; i++)
        {
            var button = i == 0 ? pickButton : Instantiate(pickButton, grid.transform);
            button.name = "Boss_" + i;
            if (i > 0) DestroyImmediate(button.transform.Find("Selection").gameObject);
            var icon = button.transform.Find("Icon").GetComponent<UIImage>();
            icon.sprite = entries[i].portrait;
            Place(icon.rectTransform, new Rect(20, 8, 320, 274));
            var label = button.transform.Find("Name").GetComponent<TMP_Text>();
            Place(label.rectTransform, new Rect(8, 282, 344, 60));
            label.text = entries[i].displayName;
            label.fontSize = label.fontSizeMax = 32;
            label.fontSizeMin = 26;
            label.enableAutoSizing = true;
            bossButtons[i] = button;
            bossStates[i] = i == 0 ? Label("State", button.transform, new Rect(8, 345, 344, 34), "도전 가능", 26)
                : button.transform.Find("State").GetComponent<TMP_Text>();
            for (int j = 0; j < BossProgress.StarCount; j++)
                bossCardStars[i * BossProgress.StarCount + j] = i == 0
                    ? BossStarIcon.Create("Star" + j, button.transform, Vector2.up, new Vector2(180 + (j - 1) * 34, -399), 24)
                    : button.transform.Find("Star" + j).GetComponent<BossStarIcon>();
        }
        Stretch((RectTransform)detail.transform, new Vector2(.65f, .145f), new Vector2(.985f, .90f));
        bossSubtitle = Label("Subtitle", detail.transform, new Rect(40, 24, 560, 44), entries[0].subtitle, 28);
        bossSubtitle.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(bossSubtitle.rectTransform, Vector2.up, Vector2.one, new Vector2(40, -68), new Vector2(-40, -24));
        bossTitle = detail.transform.Find("Title").GetComponent<TMP_Text>();
        bossTitle.text = entries[0].displayName;
        bossTitle.fontSize = bossTitle.fontSizeMax = 50;
        bossTitle.fontSizeMin = 38;
        bossTitle.enableAutoSizing = true;
        Stretch(bossTitle.rectTransform, Vector2.up, Vector2.one, new Vector2(40, -147), new Vector2(-40, -78));
        bossDifficulty = Label("Difficulty", detail.transform, new Rect(), DifficultyText(entries[0].difficulty), 28);
        bossDifficulty.alignment = TextAlignmentOptions.MidlineLeft;
        bossDifficulty.color = new Color32(181, 226, 255, 255);
        Stretch(bossDifficulty.rectTransform, Vector2.up, Vector2.one, new Vector2(40, -188), new Vector2(-40, -147));
        bossPortrait = Image("Portrait", detail.transform, new Rect(), entries[0].portrait);
        Stretch(bossPortrait.rectTransform, new Vector2(.08f, 0), new Vector2(.92f, 1), new Vector2(0, 354), new Vector2(0, -198));
        bossLocation = Label("Location", detail.transform, new Rect(), "전투 장소 · " + entries[0].location, 28);
        bossLocation.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(bossLocation.rectTransform, Vector2.zero, Vector2.right, new Vector2(40, 312), new Vector2(-40, 350));
        bossDescription = detail.transform.Find("Description").GetComponent<TMP_Text>();
        bossDescription.text = entries[0].description;
        bossDescription.fontSize = 27;
        bossDescription.lineSpacing = 5;
        Stretch(bossDescription.rectTransform, Vector2.zero, Vector2.right, new Vector2(40, 235), new Vector2(-40, 309));

        bossObjectivePanel = new GameObject("Objectives", typeof(RectTransform));
        bossObjectivePanel.transform.SetParent(detail.transform, false);
        Stretch((RectTransform)bossObjectivePanel.transform, Vector2.zero, Vector2.right, new Vector2(40, 30), new Vector2(-40, 217));
        var objectivesTitle = Label("Heading", bossObjectivePanel.transform, new Rect(), "별 달성 조건", 27);
        objectivesTitle.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(objectivesTitle.rectTransform, Vector2.up, Vector2.one, new Vector2(0, -36), Vector2.zero);
        bossObjectives = new TMP_Text[BossProgress.StarCount];
        bossObjectiveStars = new BossStarIcon[BossProgress.StarCount];
        bool hasObjectives = entries[0].objectives?.Length == BossProgress.StarCount;
        bossObjectivePanel.SetActive(hasObjectives);
        for (int i = 0; i < BossProgress.StarCount; i++)
        {
            int top = 44 + i * 48;
            var label = Label("Objective" + i, bossObjectivePanel.transform, new Rect(), hasObjectives ? entries[0].objectives[i] : "", 27);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.fontSizeMin = 20;
            label.fontSizeMax = 27;
            label.enableAutoSizing = true;
            Stretch(label.rectTransform, Vector2.up, Vector2.one, new Vector2(0, -top - 44), new Vector2(-40, -top));
            bossObjectives[i] = label;
            bossObjectiveStars[i] = BossStarIcon.Create("Star" + i, bossObjectivePanel.transform, Vector2.one,
                new Vector2(-15, -top - 22), 28);
        }
        Stretch((RectTransform)equipButton.transform, new Vector2(.69f, .035f), new Vector2(.945f, .125f));
        actionLabel.text = "도전하기";
        Stretch(transform.Find("Controls").GetComponent<RectTransform>(), new Vector2(.025f, .015f), new Vector2(.63f, .065f));
    }

    public void BuildSkillLayout(Sprite[] icons, TMP_FontAsset uiFont, Sprite roundedPanel)
    {
        BuildLayout(icons[0], uiFont, roundedPanel);
        isSkillMenu = true;
        transform.Find("ScreenTitle").GetComponent<TMP_Text>().text = "연주 스킬 교체";
        skillCount = Label("SkillCount", transform, new Rect(56, 116, 520, 48), "장착 스킬 2 / 2", 30);
        skillCount.alignment = TextAlignmentOptions.MidlineLeft;
        skillTitle = detail.transform.Find("Title").GetComponent<TMP_Text>();
        skillTitle.fontSize = 52;
        skillTitle.enableAutoSizing = true;
        skillTitle.fontSizeMin = 38;
        skillTitle.fontSizeMax = 52;
        skillDescription = detail.transform.Find("Description").GetComponent<TMP_Text>();
        skillButtons = new UIButton[SkillEquipment.SkillCount];
        skillSlots = new UIButton[SkillEquipment.Capacity];
        skillSlotIcons = new UIImage[SkillEquipment.Capacity];
        skillSlotLabels = new TMP_Text[SkillEquipment.Capacity];
        for (int i = 0; i < skillButtons.Length; i++)
        {
            var button = i == 0 ? pickButton : Instantiate(pickButton, pickButton.transform.parent);
            button.name = "Skill_" + i;
            if (i > 0) DestroyImmediate(button.transform.Find("Selection").gameObject);
            var icon = button.transform.Find("Icon").GetComponent<UIImage>();
            icon.sprite = icons[i];
            Place(icon.rectTransform, new Rect(18, 0, 156, 164));
            var label = button.transform.Find("Name").GetComponent<TMP_Text>();
            label.text = SkillEquipment.Name(i);
            label.fontSize = 28;
            label.enableAutoSizing = true;
            label.fontSizeMin = 20;
            label.fontSizeMax = 28;
            var key = button.transform.Find("Key");
            string assignedKey = i < SkillEquipment.Capacity ? SkillEquipment.SlotKey(i) : "미장착";
            if (key == null) Label("Key", button.transform, new Rect(0, 140, 192, 32), assignedKey, 24);
            else key.GetComponent<TMP_Text>().text = assignedKey;
            skillButtons[i] = button;
        }
        for (int slot = 0; slot < skillSlots.Length; slot++)
        {
            var button = slot == 0 ? equippedButton : Instantiate(equippedButton, transform);
            button.name = "EquippedSkill" + (slot + 1);
            Place((RectTransform)button.transform, new Rect(56 + slot * 248, 172, 224, 270));
            var icon = button.transform.Find("Icon").GetComponent<UIImage>();
            Place(icon.rectTransform, new Rect(34, 8, 156, 164));
            var label = button.transform.Find("EquippedState").GetComponent<TMP_Text>();
            Place(label.rectTransform, new Rect(-12, 184, 248, 80));
            label.fontSize = 28;
            skillSlots[slot] = button;
            skillSlotIcons[slot] = icon;
            skillSlotLabels[slot] = label;
            icon.sprite = icons[slot];
            label.text = SkillEquipment.Name(slot) + "\n" + SkillEquipment.SlotKey(slot) + " · 장착 중";
        }
        skillTitle.text = SkillEquipment.Name(0);
        skillDescription.text = "사용 키  A\n\n" + SkillEquipment.Description(0);
        actionLabel.text = "해제";
    }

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

#endif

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

#if UNITY_EDITOR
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
#endif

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
}
