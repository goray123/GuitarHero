using UnityEngine;
using UnityEngine.UI;

public partial class Boss2Combat
{
    public const string Epithet = "신출귀몰 암살자";

    [Header("Screen Health Bar — Boss1 style")]
    [SerializeField] private string bossName = "스피드워커 MONK-2Y";
    [SerializeField] private Font nameFont;
    [SerializeField, Range(48f, 1920f)] private float barLength = 1824f;
    [SerializeField, Min(1f)] private float barHeight = 24f;
    [SerializeField, Min(0f)] private float topMargin = 24f;
    [SerializeField, Min(0f)] private float damageDelay = .25f;
    [SerializeField, Min(.01f)] private float damageDuration = .4f;
    [SerializeField] private Color damageTrailColor = new Color32(255, 226, 165, 255);

    private GameObject healthHud;
    private RectTransform healthPanel, healthBarSlot;
    private Text healthTitle;
    private CombatHealthBar healthBar;
    private HealthBarUI damageNumbers;
    public string DisplayName => bossName;
    internal Font BossNameFont => nameFont != null ? nameFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    private void Start()
    {
        // Reuse Boss1's amp frame, signal fill and damage feedback implementation.
        healthHud = new GameObject("Boss2 Health HUD", typeof(Canvas), typeof(CanvasScaler));
        var canvas = healthHud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = healthHud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0;
        damageNumbers = healthHud.AddComponent<HealthBarUI>();

        healthPanel = HealthRect("Boss Health", healthHud.transform);
        healthPanel.anchorMin = healthPanel.anchorMax = new Vector2(.5f, 1);
        healthPanel.pivot = new Vector2(.5f, 1);
        var title = HealthRect("Boss Name", healthPanel);
        title.anchorMin = new Vector2(0, 1);
        title.anchorMax = Vector2.one;
        title.pivot = new Vector2(.5f, 1);
        title.sizeDelta = new Vector2(0, 36);
        healthTitle = title.gameObject.AddComponent<Text>();
        healthTitle.font = BossNameFont;
        healthTitle.fontSize = 28;
        healthTitle.alignment = TextAnchor.MiddleCenter;
        healthTitle.color = Color.white;
        healthTitle.raycastTarget = false;

        healthBarSlot = HealthRect("Health Gauge", healthPanel);
        healthBarSlot.anchorMin = healthBarSlot.anchorMax = new Vector2(.5f, 0);
        healthBarSlot.pivot = new Vector2(.5f, 0);
        healthBar = new CombatHealthBar(healthBarSlot, new Color32(250, 158, 62, 255),
            damageNumbers, damageTrailColor, damageDelay, damageDuration);
        LateUpdate();
        RefreshHealthHud();
        healthHud.SetActive(encounterCombat);
    }

    private void LateUpdate()
    {
        DrawPatternEffects();
        if(healthHud == null) return;
        healthTitle.text = bossName;
        healthPanel.anchoredPosition = new Vector2(0, -topMargin);
        healthPanel.sizeDelta = new Vector2(barLength, 44 + barHeight);
        var size = new Vector2(barLength, barHeight);
        healthBarSlot.sizeDelta = size;
        healthBar.SetSize(size);
    }

    private void RefreshHealthHud() => healthBar?.SetHealth(CurrentHealth / MaxHealth);

    internal void SetHealthReveal(float amount)
    {
        if (damageNumbers != null) damageNumbers.SetRevealProgress(amount);
    }

    public override bool TryTakeDamage(AttackHit hit)
    {
        float before = CurrentHealth;
        if(!TryTakeDamage(hit.Damage)) return false;
        if(damageNumbers != null) damageNumbers.ShowDamage(Mathf.Min(hit.Damage, before), hit.DisplayPoint);
        return true;
    }

    private void OnDestroy() { if(healthHud != null) Destroy(healthHud); }

    private static RectTransform HealthRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
}
