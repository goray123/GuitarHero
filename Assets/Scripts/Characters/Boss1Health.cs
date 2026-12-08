using UnityEngine;
using UnityEngine.UI;

// 기존 근접 공격과 음표 투사체가 공유하는 보스 체력.
[DefaultExecutionOrder(30), DisallowMultipleComponent]
public class Boss1Health : Damageable
{
    [SerializeField, Min(1f)] private float maxHealth = 200f;
    [Header("Screen Health Bar")]
    [SerializeField] private string bossName = "메가 메카트론 JT8-3";
    [SerializeField] private Font nameFont;
    [Tooltip("1920 기준 체력바 길이")]
    [SerializeField, Range(48f, 1920f)] private float barLength = 1824f;
    [SerializeField, Min(1f)] private float barHeight = 24f;
    [SerializeField, Min(0f)] private float topMargin = 24f;
    [Header("Damage Trail (Seconds)")]
    [Tooltip("피해 잔상이 감소를 시작하기 전 대기 시간(초)")]
    [SerializeField, Min(0f)] private float damageDelay = 0.25f;
    [Tooltip("피해 잔상이 실제 체력까지 따라 줄어드는 시간(초)")]
    [SerializeField, Min(0.01f)] private float damageDuration = 0.4f;
    [Tooltip("실제 체력 뒤에 남기는 피해 잔상 색상")]
    [SerializeField] private Color damageTrailColor = new Color32(255, 226, 165, 255);

    public float CurrentHealth { get; private set; }
    public override float RemainingHealth => CurrentHealth;
    public float MaxHealth => Mathf.Max(1f, maxHealth);
    public string DisplayName => bossName;
    public Font NameFont => nameFont != null ? nameFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    public bool IsDead => CurrentHealth <= 0f;
    public event System.Action Defeated;
    public bool IsPhaseTwo { get; private set; }
    public bool IsPhaseTransitionPending => phaseTransitionRequested;

    private bool phaseTransitionRequested;

    // Run after the body and aimed missile clocks, so their last recovery/explosion
    // frame completes before the new phase changes any timings.
    private void FixedUpdate()
    {
        if (IsDead || IsPhaseTwo || !phaseTransitionRequested) return;
        var controller = GetComponent<Boss1ProximityAttack>();
        if (controller == null || !controller.isActiveAndEnabled || !controller.ReadyForExclusiveAction) return;

        IsPhaseTwo = true;
        phaseTransitionRequested = false;
        controller.PhaseTransitionPending = false;
        var missiles = GetComponent<Boss1AimedMissile>();
        if (missiles != null) missiles.PhaseTwoEnabled = true;
    }

    private GameObject hud;
    private RectTransform panel;
    private RectTransform barSlot;
    private CombatHealthBar healthBar;
    private Vector2 appliedSize;
    private HealthBarUI damageNumbers;
    private float entranceProgress = 1f;

    private void Awake() => CurrentHealth = MaxHealth;

    private void Start() => BuildHud();

    private void BuildHud()
    {
        if (hud != null) return;
        // 화면 크기가 바뀌어도 이름과 체력 바를 상단 중앙에 유지.
        hud = new GameObject("Boss1 Health HUD", typeof(Canvas), typeof(CanvasScaler));
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0f;
        // 기존 허수아비/좀비의 숫자 연출을 화면 HUD에서도 재사용한다.
        damageNumbers = hud.AddComponent<HealthBarUI>();

        panel = Rect("Boss Health", hud.transform);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -topMargin);

        RectTransform title = Rect("Boss Name", panel);
        title.anchorMin = new Vector2(0f, 1f);
        title.anchorMax = Vector2.one;
        title.pivot = new Vector2(0.5f, 1f);
        title.sizeDelta = new Vector2(0f, 36f);
        var label = title.gameObject.AddComponent<Text>();
        label.font = NameFont;
        label.text = bossName;
        label.fontSize = 28;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;

        barSlot = Rect("Health Gauge", panel);
        barSlot.anchorMin = barSlot.anchorMax = new Vector2(0.5f, 0f);
        barSlot.pivot = new Vector2(0.5f, 0f);
        healthBar = new CombatHealthBar(barSlot, new Color32(250, 158, 62, 255),
            damageNumbers, damageTrailColor, damageDelay, damageDuration);
        UpdateLayout();
        RefreshBar();
        damageNumbers.SetRevealProgress(entranceProgress);
        hud.SetActive(entranceProgress > 0f);
    }

    public void SetEntranceProgress(float progress)
    {
        entranceProgress = Mathf.Clamp01(progress);
        BuildHud();
        hud.SetActive(entranceProgress > 0f);
        damageNumbers.SetRevealProgress(entranceProgress);
    }

    public override bool TryTakeDamage(float damage)
    {
        if (!isActiveAndEnabled || IsDead || damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage))
            return false;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
        RefreshBar();
        if (IsDead)
        {
            // 체력 0에서는 본체 패턴과 독립 미사일 발사를 정지.
            var controller = GetComponent<Boss1ProximityAttack>();
            phaseTransitionRequested = false;
            if (controller != null)
            {
                controller.PhaseTransitionPending = false;
                controller.BarragePending = false;
                controller.enabled = false;
            }
            var missiles = GetComponent<Boss1AimedMissile>();
            if (missiles != null) missiles.enabled = false;
            var rear = GetComponent<Boss1RearMissiles>();
            if (rear != null) rear.enabled = false;
            var barrage = GetComponent<Boss1MissileBarrage>();
            if (barrage != null) barrage.enabled = false;
            Defeated?.Invoke();
        }
        else if (!IsPhaseTwo && CurrentHealth <= MaxHealth * 0.5f)
        {
            // Reserve immediately on accepted damage: no new pattern or aimed
            // volley may slip in before the next physics update.
            phaseTransitionRequested = true;
            var controller = GetComponent<Boss1ProximityAttack>();
            if (controller != null) controller.PhaseTransitionPending = true;
        }
        return true;
    }

    public override bool TryTakeDamage(AttackHit hit)
    {
        float healthBeforeHit = CurrentHealth;
        if (!TryTakeDamage(hit.Damage)) return false;
        if (damageNumbers != null)
            damageNumbers.ShowDamage(Mathf.Min(hit.Damage, healthBeforeHit), hit.DisplayPoint);
        return true;
    }

    private void LateUpdate() => UpdateLayout();

    private void UpdateLayout()
    {
        Vector2 size = new Vector2(barLength, barHeight);
        if (size == appliedSize) return;
        appliedSize = size;
        panel.sizeDelta = new Vector2(size.x, 44f + size.y);
        barSlot.sizeDelta = size;
        healthBar.SetSize(size);
    }

    private void RefreshBar() => healthBar?.SetHealth(CurrentHealth / MaxHealth);

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private void OnEnable() { if (hud != null) hud.SetActive(entranceProgress > 0f); }
    private void OnDisable() { if (hud != null) hud.SetActive(false); }
    private void OnDestroy() { if (hud != null) Destroy(hud); }
}
