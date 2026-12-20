using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-30), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(PlayerAttack), typeof(Animator))]
public class PlayerRockAndRoll : MonoBehaviour
{
    private static readonly int SlamState = Animator.StringToHash("Base Layer.PlayerRockAndRoll");
    private const float DivePose = 6f / 16f;
    private const float LastAirPose = 8f / 16f;
    private const float ContactPose = 9f / 16f;

    [SerializeField] private InputActionAsset inputActions;
    [Header("Dive")]
    [Tooltip("기타를 머리 위로 들어 올리는 공중 준비 시간(초)")]
    [SerializeField, Min(0.02f)] private float windupDuration = 0.14f;
    [Tooltip("공중에서 수직으로 내려찍는 속도")]
    [SerializeField, Min(0.01f)] private float diveSpeed = 20f;
    [Tooltip("착지한 시점부터 계산하는 쿨타임(초)")]
    [SerializeField, Min(0f)] private float cooldownTime = 30f;
    [Tooltip("착지한 뒤 동작을 마무리하는 시간(초)")]
    [SerializeField, Min(0.02f)] private float recoveryDuration = 0.29f;
    [Header("Damage")]
    [Tooltip("착지 피해에 적용할 첫 평타 공격력 배율")]
    [SerializeField, Min(0f)] private float damageMultiplier = 10f;
    [Tooltip("착지한 몸의 중심에서 전방 공격 범위가 시작되는 거리")]
    [SerializeField, Min(0f)] private float frontGap = 0.54f;
    [Tooltip("전방으로 펼쳐지는 공격 범위의 너비와 높이")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(2.8f, 2.25f);
    [SerializeField] private LayerMask targetLayers = ~0;
    [SerializeField, Min(1f)] private float enhancedRangeMultiplier = 1.5f;

    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerChordStrike chordStrike;
    private PlayerGuitarSpin guitarSpin;
    private PlayerRhythmGauge rhythm;
    private PlayerEffector effector;
    private PlayerHealth health;
    private Collider2D bodyCollider;
    private SpriteRenderer playerSprite;
    private Animator animator;
    private InputActionMap actions;
    private InputAction firstSlotAction, secondSlotAction;
    private bool requested, diving, enhanced;
    private float windupEndTime, recoveryEndTime, nextUseTime, facing;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly HashSet<Damageable> hitTargets = new HashSet<Damageable>();

    public event System.Action<Vector2, Vector2, int> HitConfirmed;
    public event System.Action<Damageable> TargetHitConfirmed;
    internal event System.Action<bool> DiveStarted;
    internal event System.Action DiveCanceled;
    internal event System.Action<Vector2, Vector2, float> GroundErupted;
    public bool BlocksActions => isActiveAndEnabled && (requested || IsPresenting);
    public bool IsPresenting => isActiveAndEnabled && (windupEndTime > 0f || recoveryEndTime > 0f);
    public float CooldownRemaining => Mathf.Max(0f, nextUseTime - Time.time);
    public float CooldownFraction => cooldownTime > 0f ? Mathf.Clamp01(CooldownRemaining / cooldownTime) : 0f;
    // 공중이 길어져도 기타가 바닥에 닿는 자세는 실제 착지 순간까지 보류합니다.
    public float AnimationProgress => recoveryEndTime > 0f
        ? Mathf.Lerp(ContactPose, 1f, 1f - (recoveryEndTime - Time.time) / recoveryDuration)
        : diving
            ? Mathf.Lerp(DivePose, LastAirPose, (Time.time - windupEndTime) / 0.08f)
            : Mathf.Lerp(0f, DivePose, 1f - (windupEndTime - Time.time) / windupDuration);

    internal Vector2 GetSkillVelocity(float verticalSpeed, float gravityStep)
    {
        if (diving) return Vector2.down * diveSpeed;
        return new Vector2(0f, windupEndTime > 0f ? -gravityStep : verticalSpeed);
    }

    internal void ResetCooldown() => nextUseTime = 0f;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        attack = GetComponent<PlayerAttack>();
        chordStrike = GetComponent<PlayerChordStrike>();
        guitarSpin = GetComponent<PlayerGuitarSpin>();
        rhythm = GetComponent<PlayerRhythmGauge>();
        effector = GetComponent<PlayerEffector>();
        health = GetComponent<PlayerHealth>();
        bodyCollider = GetComponent<Collider2D>();
        playerSprite = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        if (inputActions == null)
        {
            Debug.LogError("PlayerRockAndRoll의 Input Actions를 연결해주세요.", this);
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
        secondSlotAction.performed += OnPressed;
        firstSlotAction.Enable();
        secondSlotAction.Enable();
        if (health != null) health.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        if (firstSlotAction == null) return;
        firstSlotAction.performed -= OnPressed;
        secondSlotAction.performed -= OnPressed;
        firstSlotAction.Disable();
        secondSlotAction.Disable();
        if (health != null) health.Damaged -= OnDamaged;
        ClearAction();
    }

    private void OnDestroy() => actions?.Dispose();
    private void OnApplicationFocus(bool focused) { if (!focused) ClearAction(); }
    private void OnDamaged(AttackHit hit) { if (health.IsDead) ClearAction(); }

    private void OnPressed(InputAction.CallbackContext context)
    {
        int slot = context.action == firstSlotAction ? 0 : 1;
        if (SkillEquipment.AtSlot(slot) != SkillEquipment.RockAndRoll || BlocksActions || !CanBegin(Time.time)) return;
        float input = movement.MovementInput.x;
        facing = Mathf.Abs(input) > 0.01f ? Mathf.Sign(input) : playerSprite.flipX ? -1f : 1f;
        requested = true;
    }

    private bool CanBegin(float currentTime) => Time.timeScale > 0f && currentTime >= nextUseTime &&
        SkillEquipment.IsEquipped(SkillEquipment.RockAndRoll) && movement.isActiveAndEnabled &&
        !movement.IsOnGround && !movement.IsSliding && !attack.IsAttacking &&
        (health == null || !health.IsDead) && (chordStrike == null || !chordStrike.BlocksActions) &&
        (guitarSpin == null || !guitarSpin.BlocksActions);

    private void FixedUpdate() => UpdateDive(Time.time);

    private void UpdateDive(float currentTime)
    {
        if (!movement.isActiveAndEnabled || (health != null && health.IsDead))
        {
            ClearAction();
            return;
        }
        if (requested)
        {
            requested = false;
            if (!CanBegin(currentTime)) { ClearAction(); return; }
            windupEndTime = currentTime + windupDuration;
            enhanced = effector != null && effector.RegisterSkillUse();
            movement.ClearActionRequests();
            playerSprite.flipX = facing < 0f;
            animator.SetBool("IsAttacking", true);
            animator.SetFloat("AttackProgress", 0f);
            animator.Play(SlamState, 0, 0f);
            return;
        }
        if (windupEndTime > 0f && !diving && currentTime >= windupEndTime)
        {
            diving = true;
            DiveStarted?.Invoke(enhanced);
        }
        if (diving && movement.IsOnGround)
        {
            diving = false;
            windupEndTime = 0f;
            recoveryEndTime = currentTime + Mathf.Max(0.02f, recoveryDuration);
            nextUseTime = currentTime + Mathf.Max(0f, cooldownTime);
            Bounds bounds = bodyCollider.bounds;
            Vector2 point = new Vector2(bounds.center.x, bounds.min.y);
            attack.NotifySlamLanded(point, isRockAndRoll: true);
            Vector2 size = hitboxSize * (enhanced ? Mathf.Max(1f, enhancedRangeMultiplier) : 1f);
            if (size.x > 0f && size.y > 0f)
            {
                Vector2 front = point + Vector2.right * (facing * (frontGap + size.x * 0.5f));
                GroundErupted?.Invoke(front, size, facing);
                DealDamage(front, size);
            }
        }
        if (recoveryEndTime > 0f && currentTime >= recoveryEndTime) ClearAction();
    }

    private void ClearAction()
    {
        if ((windupEndTime > 0f || recoveryEndTime > 0f) && animator != null) animator.SetBool("IsAttacking", false);
        bool wasDiving = diving;
        requested = diving = false;
        windupEndTime = recoveryEndTime = 0f;
        if (wasDiving) DiveCanceled?.Invoke();
    }

    private void DealDamage(Vector2 groundCenter, Vector2 size)
    {
        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(targetLayers);
        Physics2D.OverlapBox(groundCenter + Vector2.up * (size.y * 0.5f), size, 0f, filter, overlaps);
        hitTargets.Clear();
        float damage = attack.BasicAttackDamage * Mathf.Max(0f, damageMultiplier);
        foreach (Collider2D other in overlaps)
        {
            Damageable target = other.GetComponentInParent<Damageable>();
            if (target == null || !target.isActiveAndEnabled || target.transform.root == transform.root ||
                !hitTargets.Add(target)) continue;
            Vector2 point = other.ClosestPoint(groundCenter);
            if (!target.TryTakeDamage(new AttackHit(damage, point, Vector2.down, 3))) continue;
            effector?.RecordHit(target, damage);
            rhythm?.RecordConfirmedDamage(RhythmHitKind.Skill, damage);
            TargetHitConfirmed?.Invoke(target);
            HitConfirmed?.Invoke(point, Vector2.down, 3);
        }
    }
}
