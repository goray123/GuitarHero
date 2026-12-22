using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 기본 공격의 모습과 판정을 일정 시간 뒤 재현.
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAttack), typeof(SpriteRenderer))]
public class PlayerEffector : MonoBehaviour
{
    [SerializeField] private bool effectorOn;
    [SerializeField, Min(0f)] private float echoDelay = 0.25f;
    [SerializeField, Min(0f)] private float damageMultiplier = 0.25f;
    [SerializeField] private Color echoColor = new Color(0.15f, 0.5f, 1f, 0.5f);
    [SerializeField] private Color echoTrailColor = new Color(0.15f, 0.5f, 1f, 0.5f);
    [SerializeField] private LayerMask targetLayers = ~0;

    [Header("Overdrive")]
    [Tooltip("이 횟수만큼 스킬 사용 후 다음 사용을 강화. 슬라이드도 포함")]
    [SerializeField, Min(1)] private int overdriveRequiredUses = 3;
    [Header("Fuzz")]
    [Tooltip("Low / Normal / High / FEVER 단계의 총 추가 피해 비율")]
    [SerializeField] private Vector4 fuzzDamageRatios = new Vector4(0.2f, 0.25f, 0.33f, 0.5f);
    [Tooltip("추가 피해 전체를 나누어 적용하는 시간(초)")]
    [SerializeField, Min(0.01f)] private float fuzzDuration = 0.25f;
    [SerializeField, Min(1)] private int fuzzTicks = 5;
    [Tooltip("실제로 감소시킨 체력 중 회복할 비율")]
    [SerializeField, Range(0f, 1f)] private float fuzzLifeSteal = 0.5f;

    private sealed class FuzzDot
    {
        public Damageable target;
        public float damage, nextTick, interval;
        public int ticks;
    }
    private readonly List<FuzzDot> dots = new List<FuzzDot>();
    private int skillUses;
    private uint lifeVersion;
    internal static bool LabOverdriveEnabled { get; private set; }
    public int OverdriveUses => skillUses;
    public int OverdriveRequiredUses => Mathf.Max(1, overdriveRequiredUses);
    private bool CanEnhanceSkills => isActiveAndEnabled && (health == null || !health.IsDead);
    public bool IsOverdriveReady => CanEnhanceSkills && (LabOverdriveEnabled ||
        (EffectorEquipment.HasOverdrive && skillUses >= OverdriveRequiredUses &&
         (rhythm == null || rhythm.LifeVersion == lifeVersion)));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLabOverdrive() => LabOverdriveEnabled = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BindLabOverdrive()
    {
        // 플레이어가 여럿 활성화돼도 키 한 번에 세션 상태를 한 번만 바꾼다.
        var action = InputSystem.actions?.FindAction("Player/ToggleLabOverdrive", true);
        if (action == null) return;
        action.performed -= ToggleLabOverdrive;
        action.performed += ToggleLabOverdrive;
    }

    private static void ToggleLabOverdrive(InputAction.CallbackContext context)
    {
        if (!BossPauseMenu.IsPaused) LabOverdriveEnabled = !LabOverdriveEnabled;
    }

    // 실제 시작 시에만 호출해 쿨타임 중 입력이나 거절된 시전을 세지 않는다.
    public bool RegisterSkillUse()
    {
        if (rhythm != null && rhythm.LifeVersion != lifeVersion) ResetEffects();
        if (!CanEnhanceSkills) return false;
        if (LabOverdriveEnabled) return true;
        if (!EffectorEquipment.HasOverdrive) return false;
        bool enhanced = IsOverdriveReady;
        skillUses = enhanced ? 0 : skillUses + 1;
        return enhanced;
    }

    public void RecordHit(Damageable target, float damage)
    {
        if (!isActiveAndEnabled || !EffectorEquipment.HasFuzz || target == null || !target.isActiveAndEnabled ||
            target.RemainingHealth <= 0f || (health != null && health.IsDead) ||
            damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;
        int stage = rhythm != null ? (int)rhythm.Stage : 0;
        float total = damage * Mathf.Max(0f, fuzzDamageRatios[stage]);
        if (total <= 0f || float.IsNaN(total) || float.IsInfinity(total)) return;
        int ticks = Mathf.Max(1, fuzzTicks);
        float interval = Mathf.Max(0.01f, fuzzDuration) / ticks;
        dots.Add(new FuzzDot { target = target, damage = total / ticks, ticks = ticks,
            interval = interval, nextTick = Time.time + interval });
    }

    private void AdvanceFuzz(float currentTime)
    {
        for (int i = dots.Count - 1; i >= 0; i--)
        {
            FuzzDot dot = dots[i];
            while (dot.ticks > 0 && currentTime + 0.00001f >= dot.nextTick)
            {
                if (dot.target == null || !dot.target.isActiveAndEnabled || dot.target.RemainingHealth <= 0f)
                { dot.ticks = 0; break; }
                float before = dot.target.RemainingHealth;
                if (dot.target.TryTakeDamage(dot.damage))
                {
                    rhythm?.RecordConfirmedDamage(dot.damage);
                    float applied = float.IsPositiveInfinity(before) ? dot.damage :
                        Mathf.Clamp(before - dot.target.RemainingHealth, 0f, dot.damage);
                    if (health != null) health.Heal(applied * Mathf.Clamp01(fuzzLifeSteal));
                }
                dot.ticks--;
                dot.nextTick += dot.interval;
            }
            if (dot.ticks <= 0 || dot.target == null || !dot.target.isActiveAndEnabled || dot.target.RemainingHealth <= 0f)
                dots.RemoveAt(i);
        }
    }

    private void ResetEffects()
    {
        skillUses = 0;
        dots.Clear();
        lifeVersion = rhythm != null ? rhythm.LifeVersion : 0;
    }

    private sealed class EchoAttack
    {
        public float delay, damage;
        public int combo;
        public readonly HashSet<Damageable> targets = new HashSet<Damageable>();
    }

    private struct VisualFrame
    {
        public float time;
        public Sprite sprite;
        public Vector3 position, scale;
        public Quaternion rotation;
        public bool flipX, flipY;
        public Vector3[] trailVertices;
        public Color[] trailColors;
        public Material trailMaterial;
        public int trailSortingLayer, trailSortingOrder;
    }

    private struct HitFrame
    {
        public float time, angle;
        public Vector2 center, size, direction;
        public EchoAttack attack;
    }

    private readonly Queue<VisualFrame> visuals = new Queue<VisualFrame>();
    private readonly Queue<HitFrame> hits = new Queue<HitFrame>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private PlayerAttack attack;
    private PlayerRhythmGauge rhythm;
    private PlayerHealth health;
    private SpriteRenderer source, echo;
    private PlayerAttackTrail sourceTrail;
    private Mesh echoTrailMesh;
    private MeshRenderer echoTrailRenderer;
    private EchoAttack recording;
    private int sequence = -1;
    private bool wasOn, wasVisible;
    private float lastDelay;

    public bool IsOn => effectorOn;
    public event System.Action<int> HitConfirmed;

    private void Awake()
    {
        attack = GetComponent<PlayerAttack>();
        source = GetComponent<SpriteRenderer>();
        rhythm = GetComponent<PlayerRhythmGauge>();
        health = GetComponent<PlayerHealth>();
        GameObject visual = new GameObject("Attack Echo");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(visual, gameObject.scene);
        echo = visual.AddComponent<SpriteRenderer>();
        echo.sharedMaterial = source.sharedMaterial;
        echo.enabled = false;
        sourceTrail = GetComponent<PlayerAttackTrail>();
        if (sourceTrail != null && sourceTrail.TrailMesh != null)
        {
            // 원본의 메시 구조를 공유하지 않고 복사해 본체 이펙트를 보존.
            var trailObject = new GameObject("Attack Echo Trail", typeof(MeshFilter), typeof(MeshRenderer));
            trailObject.layer = gameObject.layer;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(trailObject, gameObject.scene);
            echoTrailMesh = Instantiate(sourceTrail.TrailMesh);
            echoTrailMesh.name = "Effector Attack Trail";
            echoTrailMesh.MarkDynamic();
            trailObject.GetComponent<MeshFilter>().sharedMesh = echoTrailMesh;
            echoTrailRenderer = trailObject.GetComponent<MeshRenderer>();
            echoTrailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            echoTrailRenderer.receiveShadows = false;
            echoTrailRenderer.enabled = false;
        }
    }

    private void OnEnable()
    {
        EffectorEquipment.Changed += RefreshEquipment;
        RefreshEquipment();
    }

    private void RefreshEquipment()
    {
        SetEnabled(EffectorEquipment.HasEchoPick);
        ResetEffects();
    }

    private void Update()
    {
        if (wasOn != effectorOn) SetEnabled(effectorOn);
        if ((health != null && health.IsDead) || (rhythm != null && rhythm.LifeVersion != lifeVersion))
        { ClearEcho(); ResetEffects(); }
    }

    public void SetEnabled(bool value)
    {
        effectorOn = wasOn = value;
        ClearEcho();
        // 도중에 켰다면 다음 공격부터 완전한 모션으로 재현.
        sequence = attack != null ? attack.AttackSequence : -1;
    }

    private bool CanRecord => effectorOn && attack.isActiveAndEnabled && (health == null || !health.IsDead);

    private void BeginRecording()
    {
        if (!CanRecord || !attack.IsAttacking || sequence == attack.AttackSequence) return;
        sequence = attack.AttackSequence;
        recording = new EchoAttack
        {
            delay = Mathf.Max(0f, echoDelay),
            damage = Mathf.Max(0f, attack.CurrentDamage * damageMultiplier),
            combo = attack.CurrentComboStep
        };
        lastDelay = recording.delay;
    }

    private void FixedUpdate()
    {
        if ((health != null && health.IsDead) || (rhythm != null && rhythm.LifeVersion != lifeVersion)) ResetEffects();
        if (EffectorEquipment.HasFuzz) AdvanceFuzz(Time.time);
        BeginRecording();
        BoxCollider2D box = attack.CurrentAttackHitbox;
        if (CanRecord && recording != null && attack.IsAttacking && attack.IsDamageActive && box != null && box.enabled)
        {
            Vector3 scale = box.transform.lossyScale;
            hits.Enqueue(new HitFrame
            {
                time = Time.time + recording.delay,
                center = box.transform.TransformPoint(box.offset),
                size = new Vector2(box.size.x * Mathf.Abs(scale.x), box.size.y * Mathf.Abs(scale.y)),
                angle = box.transform.eulerAngles.z,
                direction = attack.CurrentHitDirection,
                attack = recording
            });
        }
        // 렌더링 프레임이 낮아도 활성 구간의 물리 판정은 빠뜨리지 않음.
        while (hits.Count > 0 && hits.Peek().time <= Time.time)
            ApplyHit(hits.Dequeue());
    }

    private void LateUpdate()
    {
        // 히트스탑과 일시정지에는 기록과 재생을 함께 멈춤.
        if (Time.timeScale <= 0f) return;
        BeginRecording();
        bool visible = CanRecord && attack.IsAttacking && recording != null;
        if (visible || wasVisible)
        {
            var frame = new VisualFrame
            {
                time = Time.time + lastDelay,
                sprite = visible ? source.sprite : null,
                position = source.transform.position,
                rotation = source.transform.rotation,
                scale = source.transform.lossyScale,
                flipX = source.flipX,
                flipY = source.flipY
            };
            CaptureTrail(ref frame, visible);
            visuals.Enqueue(frame);
        }
        wasVisible = visible;
        if (!attack.IsAttacking) recording = null;
        while (visuals.Count > 0 && visuals.Peek().time <= Time.time)
        {
            VisualFrame frame = visuals.Dequeue();
            echo.sprite = frame.sprite;
            echo.enabled = frame.sprite != null;
            echo.transform.SetPositionAndRotation(frame.position, frame.rotation);
            echo.transform.localScale = frame.scale;
            echo.flipX = frame.flipX;
            echo.flipY = frame.flipY;
            if (echoTrailRenderer != null)
            {
                echoTrailRenderer.enabled = frame.trailVertices != null;
                if (frame.trailVertices != null)
                {
                    echoTrailMesh.vertices = frame.trailVertices;
                    echoTrailMesh.colors = frame.trailColors;
                    echoTrailMesh.RecalculateBounds();
                    echoTrailRenderer.sharedMaterial = frame.trailMaterial;
                    echoTrailRenderer.sortingLayerID = frame.trailSortingLayer;
                    echoTrailRenderer.sortingOrder = frame.trailSortingOrder + 1;
                }
            }
        }
        echo.color = echoColor;
        echo.sortingLayerID = source.sortingLayerID;
        echo.sortingOrder = source.sortingOrder + 1;
    }

    // 움직인 뒤에도 당시 위치에서 동일한 휘두르기와 페이드 재생.
    private void CaptureTrail(ref VisualFrame frame, bool visible)
    {
        if (!visible || echoTrailRenderer == null || sourceTrail == null || !sourceTrail.isActiveAndEnabled)
            return;
        MeshRenderer renderer = sourceTrail.TrailRenderer;
        if (renderer == null || !renderer.enabled || renderer.forceRenderingOff) return;
        frame.trailVertices = sourceTrail.TrailMesh.vertices;
        frame.trailColors = sourceTrail.TrailMesh.colors;
        Matrix4x4 matrix = renderer.localToWorldMatrix;
        for (int i = 0; i < frame.trailVertices.Length; i++)
        {
            frame.trailVertices[i] = matrix.MultiplyPoint3x4(frame.trailVertices[i]);
            float opacity = frame.trailColors[i].a;
            frame.trailColors[i] = echoTrailColor;
            frame.trailColors[i].a *= opacity;
        }
        frame.trailMaterial = renderer.sharedMaterial;
        frame.trailSortingLayer = renderer.sortingLayerID;
        frame.trailSortingOrder = renderer.sortingOrder;
    }

    private void ApplyHit(HitFrame frame)
    {
        if (!CanRecord || frame.attack.damage <= 0f) return;
        ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(targetLayers);
        overlaps.Clear();
        Physics2D.OverlapBox(frame.center, frame.size, frame.angle, filter, overlaps);
        foreach (Collider2D other in overlaps)
        {
            Damageable target = other.GetComponentInParent<Damageable>();
            if (target == null || !target.isActiveAndEnabled || target.transform.root == transform.root ||
                frame.attack.targets.Contains(target)) continue;
            Vector2 point = other.ClosestPoint(frame.center);
            if (!target.TryTakeDamage(new AttackHit(frame.attack.damage, point, frame.direction, frame.attack.combo))) continue;
            frame.attack.targets.Add(target);
            rhythm?.RecordConfirmedDamage(frame.attack.damage);
            HitConfirmed?.Invoke(frame.attack.combo);
        }
    }

    private void ClearEcho()
    {
        visuals.Clear();
        hits.Clear();
        recording = null;
        wasVisible = false;
        if (echo != null) echo.enabled = false;
        if (echoTrailRenderer != null) echoTrailRenderer.enabled = false;
    }

    private void OnDisable()
    {
        EffectorEquipment.Changed -= RefreshEquipment;
        ResetEffects();
        ClearEcho();
    }

    private void OnDestroy()
    {
        if (echo != null) Destroy(echo.gameObject);
        if (echoTrailRenderer != null) Destroy(echoTrailRenderer.gameObject);
        if (echoTrailMesh != null) Destroy(echoTrailMesh);
    }
}
