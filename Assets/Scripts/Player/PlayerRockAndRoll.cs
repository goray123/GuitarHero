using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-30), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(PlayerAttack), typeof(Animator))]
public class PlayerRockAndRoll : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [Header("Dive")]
    [Tooltip("공중에서 수직으로 내려찍는 속도")]
    [SerializeField, Min(0.01f)] private float diveSpeed = 20f;
    [Tooltip("착지한 시점부터 계산하는 쿨타임(초)")]
    [SerializeField, Min(0f)] private float cooldownTime = 30f;
    [Tooltip("착지한 뒤 동작을 마무리하는 시간(초)")]
    [SerializeField, Min(0.02f)] private float recoveryDuration = 0.22f;
    [Header("Damage")]
    [Tooltip("착지 피해에 적용할 첫 평타 공격력 배율")]
    [SerializeField, Min(0f)] private float damageMultiplier = 10f;
    [Tooltip("착지 지점 양옆과 위쪽으로 펼쳐지는 공격 범위")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(2.8f, 1.7f);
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
    private float diveStartTime, recoveryEndTime, nextUseTime, facing;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly HashSet<Damageable> hitTargets = new HashSet<Damageable>();

    public event System.Action<Vector2, Vector2, int> HitConfirmed;
    public event System.Action<Damageable> TargetHitConfirmed;
    internal event System.Action<bool> DiveStarted;
    internal event System.Action DiveCanceled;
    public bool BlocksActions => isActiveAndEnabled && (requested || IsPresenting);
    public bool IsPresenting => isActiveAndEnabled && (diving || recoveryEndTime > 0f);
    public float CooldownRemaining => Mathf.Max(0f, nextUseTime - Time.time);
    public float CooldownFraction => cooldownTime > 0f ? Mathf.Clamp01(CooldownRemaining / cooldownTime) : 0f;
    // 3타의 휘두르기 구간을 재생하고 바닥에 닿을 때까지 충돌 직전 자세를 유지합니다.
    public float AnimationProgress => diving
        ? Mathf.Lerp(10f / 24f, 17f / 24f, (Time.time - diveStartTime) / 0.1f)
        : Mathf.Lerp(18f / 24f, 1f, 1f - (recoveryEndTime - Time.time) / Mathf.Max(0.02f, recoveryDuration));

    internal Vector2 GetSkillVelocity(float verticalSpeed) =>
        new Vector2(0f, diving ? -Mathf.Max(0.01f, diveSpeed) : verticalSpeed);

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
            diving = true;
            diveStartTime = currentTime;
            enhanced = effector != null && effector.RegisterSkillUse();
            movement.ClearActionRequests();
            playerSprite.flipX = facing < 0f;
            animator.SetBool("IsAttacking", true);
            animator.SetFloat("AttackProgress", AnimationProgress);
            animator.Play("Base Layer.PlayerAttack3", 0, AnimationProgress);
            DiveStarted?.Invoke(enhanced);
            return;
        }
        if (diving && movement.IsOnGround)
        {
            diving = false;
            recoveryEndTime = currentTime + Mathf.Max(0.02f, recoveryDuration);
            nextUseTime = currentTime + Mathf.Max(0f, cooldownTime);
            Bounds bounds = bodyCollider.bounds;
            Vector2 point = new Vector2(bounds.center.x, bounds.min.y);
            attack.NotifySlamLanded(point, isRockAndRoll: true);
            DealDamage(point);
        }
        if (recoveryEndTime > 0f && currentTime >= recoveryEndTime) ClearAction();
    }

    private void ClearAction()
    {
        if ((diving || recoveryEndTime > 0f) && animator != null) animator.SetBool("IsAttacking", false);
        bool wasDiving = diving;
        requested = diving = false;
        recoveryEndTime = 0f;
        if (wasDiving) DiveCanceled?.Invoke();
    }

    private void DealDamage(Vector2 landingPoint)
    {
        Vector2 size = hitboxSize * (enhanced ? Mathf.Max(1f, enhancedRangeMultiplier) : 1f);
        if (size.x <= 0f || size.y <= 0f) return;
        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(targetLayers);
        Physics2D.OverlapBox(landingPoint + Vector2.up * (size.y * 0.5f), size, 0f, filter, overlaps);
        hitTargets.Clear();
        float damage = attack.BasicAttackDamage * Mathf.Max(0f, damageMultiplier);
        foreach (Collider2D other in overlaps)
        {
            Damageable target = other.GetComponentInParent<Damageable>();
            if (target == null || !target.isActiveAndEnabled || target.transform.root == transform.root ||
                !hitTargets.Add(target)) continue;
            Vector2 point = other.ClosestPoint(landingPoint);
            if (!target.TryTakeDamage(new AttackHit(damage, point, Vector2.down, 3))) continue;
            effector?.RecordHit(target, damage);
            rhythm?.RecordConfirmedDamage(RhythmHitKind.Skill, damage);
            TargetHitConfirmed?.Invoke(target);
            HitConfirmed?.Invoke(point, Vector2.down, 3);
        }
    }
}
