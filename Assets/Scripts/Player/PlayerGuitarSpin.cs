using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 다른 스킬과 평타보다 먼저 키다운의 시작·종료를 결정한다.
[DefaultExecutionOrder(-25), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(SpriteRenderer))]
public class PlayerGuitarSpin : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [Header("Channel (Seconds)")]
    [Tooltip("키를 누르고 있어도 이 시간이 지나면 종료")]
    [SerializeField, Min(0.02f)] private float maximumDuration = 5f;
    [Tooltip("키를 떼거나 최대 시간이 끝난 순간부터 계산")]
    [SerializeField, Min(0f)] private float cooldownTime = 20f;
    [Header("Damage")]
    [Tooltip("플레이어 몸체 중심에서 양방향으로 공격하는 반지름(월드 유닛)")]
    [SerializeField, Min(0.1f)] private float attackRadius = 1.6f;
    [Tooltip("연속 타격 간격. 리듬 공격속도와 무관")]
    [SerializeField, Min(0.02f)] private float hitInterval = 0.5f;
    [Tooltip("첫 평타 공격력을 기준으로 계산하는 타격당 피해 배율")]
    [SerializeField, Min(0f)] private float hitDamageMultiplier = 0.5f;
    [SerializeField] private LayerMask targetLayers = ~0;
    [Header("Channel Protection")]
    [Tooltip("회전 중 받는 피해 감소 비율")]
    [SerializeField, Range(0f, 1f)] private float damageReduction = 0.5f;
    [Tooltip("회전 중 좌우 이동 속도 배율")]
    [SerializeField, Range(0f, 1f)] private float moveSpeedMultiplier = 0.5f;
    [Header("Overdrive")]
    [Tooltip("강화 기타 스핀의 공격 반지름 배율")]
    [SerializeField, Min(1f)] private float enhancedRadiusMultiplier = 1.5f;

    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerChordStrike chordStrike;
    private PlayerRockAndRoll rockAndRoll;
    private PlayerRhythmGauge rhythm;
    private PlayerHealth health;
    private PlayerEffector effector;
    private bool enhanced;
    private Collider2D bodyCollider;
    private InputActionMap actions;
    private InputAction spinAction;
    private InputAction firstSlotAction, secondSlotAction;
    private bool requested, active;
    private float endTime, nextHitTime, nextUseTime;
    private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
    private readonly HashSet<Damageable> hitTargets = new HashSet<Damageable>();

    public event System.Action<Vector2, Vector2> HitConfirmed;
    public bool IsSpinning => isActiveAndEnabled && active;
    public bool IsEnhanced => IsSpinning && enhanced;
    public bool BlocksActions => isActiveAndEnabled && (requested || active);
    public float CooldownRemaining => Mathf.Max(0f, nextUseTime - Time.time);
    public float CooldownFraction => cooldownTime > 0f ? Mathf.Clamp01(CooldownRemaining / cooldownTime) : 0f;
    public float MoveSpeedMultiplier => Mathf.Clamp01(moveSpeedMultiplier);
    public float DamageTakenMultiplier => IsSpinning ? 1f - Mathf.Clamp01(damageReduction) : 1f;
    public float AttackRadius => Mathf.Max(0.1f, attackRadius) * (IsEnhanced ? Mathf.Max(1f, enhancedRadiusMultiplier) : 1f);
    public Vector2 Center => bodyCollider != null ? (Vector2)bodyCollider.bounds.center : (Vector2)transform.position;

    internal void ResetCooldown() => nextUseTime = 0f;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        attack = GetComponent<PlayerAttack>();
        chordStrike = GetComponent<PlayerChordStrike>();
        rockAndRoll = GetComponent<PlayerRockAndRoll>();
        rhythm = GetComponent<PlayerRhythmGauge>();
        health = GetComponent<PlayerHealth>();
        effector = GetComponent<PlayerEffector>();
        bodyCollider = GetComponent<Collider2D>();
        if (inputActions == null)
        {
            Debug.LogError("PlayerGuitarSpin의 Input Actions를 연결해주세요.", this);
            enabled = false;
            return;
        }
        actions = inputActions.FindActionMap("Player", true).Clone();
        firstSlotAction = actions.FindAction("ChordStrike", true);
        secondSlotAction = actions.FindAction("DownwardChord", true);
    }

    private void OnEnable()
    {
        if (firstSlotAction == null) return;
        firstSlotAction.performed += OnPressed;
        firstSlotAction.canceled += OnReleased;
        secondSlotAction.performed += OnPressed;
        secondSlotAction.canceled += OnReleased;
        firstSlotAction.Enable();
        secondSlotAction.Enable();
        if (health != null) health.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
        if (firstSlotAction != null)
        {
            firstSlotAction.performed -= OnPressed;
            firstSlotAction.canceled -= OnReleased;
            secondSlotAction.performed -= OnPressed;
            secondSlotAction.canceled -= OnReleased;
            firstSlotAction.Disable();
            secondSlotAction.Disable();
        }
        StopSpin(Time.time);
    }

    private void OnDestroy() => actions?.Dispose();
    private void OnPressed(InputAction.CallbackContext context)
    {
        int slot = context.action == firstSlotAction ? 0 : 1;
        if (SkillEquipment.AtSlot(slot) == SkillEquipment.GuitarSpin) RequestSpin();
    }
    private void OnReleased(InputAction.CallbackContext context)
    {
        if (context.action == spinAction && !BossPauseMenu.IsPaused) StopSpin(Time.time);
    }
    private void OnApplicationFocus(bool focused) { if (!focused && !BossPauseMenu.IsPaused) StopSpin(Time.time); }
    private void OnDamaged(AttackHit hit) { if (health.IsDead) StopSpin(Time.time); }

    private bool CanBegin(float currentTime) => SkillEquipment.IsEquipped(SkillEquipment.GuitarSpin) &&
        !BlocksActions && currentTime >= nextUseTime &&
        Time.timeScale > 0f && movement.isActiveAndEnabled && (movement.IsOnGround || (effector != null && effector.IsOverdriveReady)) &&
        !movement.IsSliding && !movement.IsCrouching &&
        (health == null || !health.IsDead) && (attack == null || !attack.IsAttacking) &&
        (chordStrike == null || !chordStrike.BlocksActions) && (rockAndRoll == null || !rockAndRoll.BlocksActions);

    private void RequestSpin()
    {
        if (!CanBegin(Time.time)) return;
        spinAction = SkillEquipment.AtSlot(0) == SkillEquipment.GuitarSpin ? firstSlotAction : secondSlotAction;
        requested = true;
    }

    private void FixedUpdate() => UpdateSpin(Time.time);

    private void UpdateSpin(float currentTime)
    {
        if (requested)
        {
            requested = false;
            if (!spinAction.IsPressed() || !CanBegin(currentTime)) return;
            active = true;
            enhanced = effector != null && effector.RegisterSkillUse();
            endTime = currentTime + Mathf.Max(0.02f, maximumDuration);
            nextHitTime = currentTime;
            movement.ClearActionRequests();
        }
        if (!active) return;
        if (!spinAction.IsPressed() || currentTime >= endTime || !movement.isActiveAndEnabled ||
            (health != null && health.IsDead))
        {
            StopSpin(currentTime);
            return;
        }
        if (currentTime + 0.00001f < nextHitTime) return;
        nextHitTime += Mathf.Max(0.02f, hitInterval);
        DealDamage();
    }

    private void StopSpin(float currentTime)
    {
        requested = false;
        if (!active) return;
        active = false;
        nextUseTime = currentTime + Mathf.Max(0f, cooldownTime);
        movement.ClearActionRequests();
    }

    public void CancelForSkill() => StopSpin(Time.time);

    private void DealDamage()
    {
        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(targetLayers);
        Vector2 center = Center;
        Physics2D.OverlapCircle(center, AttackRadius, filter, overlaps);
        hitTargets.Clear();
        float damage = (attack != null ? attack.BasicAttackDamage : 0f) * Mathf.Max(0f, hitDamageMultiplier);
        foreach (Collider2D other in overlaps)
        {
            Damageable target = other.GetComponentInParent<Damageable>();
            if (target == null || !target.isActiveAndEnabled || target.transform.root == transform.root ||
                !hitTargets.Add(target)) continue;
            Vector2 direction = ((Vector2)other.bounds.center - center).normalized;
            Vector2 point = other.ClosestPoint(center);
            if (!target.TryTakeDamage(new AttackHit(damage, point, direction, 0))) continue;
            effector?.RecordHit(target, damage);
            rhythm?.RecordConfirmedDamage(damage);
            HitConfirmed?.Invoke(point, direction);
        }
    }
}
