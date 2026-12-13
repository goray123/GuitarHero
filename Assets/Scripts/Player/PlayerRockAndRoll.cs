using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-30), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(PlayerAttack), typeof(Animator))]
public class PlayerRockAndRoll : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [Header("Charge (Seconds)")]
    [Tooltip("키를 계속 누를 수 있지만 이 시간부터 피해는 증가하지 않습니다.")]
    [SerializeField, Min(0.02f)] private float maximumChargeTime = 3f;
    [Tooltip("키를 떼고 휘두른 시점부터 계산합니다.")]
    [SerializeField, Min(0f)] private float cooldownTime = 30f;
    [SerializeField, Min(0.02f)] private float swingDuration = 0.22f;
    [Header("Damage")]
    [Tooltip("첫 평타 공격력에 곱하는 최소·최대 피해 배율")]
    [SerializeField] private Vector2 damageMultipliers = new Vector2(1f, 10f);
    [Tooltip("몸체 중심에서 바라보는 방향으로 펼쳐지는 공격 범위")]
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
    private InputAction firstSlotAction, secondSlotAction, chargeAction;
    private bool requested, charging, released, enhanced;
    private float chargeStartTime, releaseTime, swingEndTime, nextUseTime, facing;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly HashSet<Damageable> hitTargets = new HashSet<Damageable>();

    public event System.Action<Vector2, Vector2, int> HitConfirmed;
    public event System.Action<Damageable> TargetHitConfirmed;
    public bool BlocksActions => isActiveAndEnabled && (requested || IsPresenting);
    public bool IsPresenting => isActiveAndEnabled && (charging || swingEndTime > 0f);
    public float CooldownRemaining => Mathf.Max(0f, nextUseTime - Time.time);
    public float CooldownFraction => cooldownTime > 0f ? Mathf.Clamp01(CooldownRemaining / cooldownTime) : 0f;
    public float AnimationProgress => charging
        ? Mathf.Lerp(0f, 14f / 24f, ChargeFraction(Time.time))
        : Mathf.Lerp(14f / 24f, 1f, 1f - (swingEndTime - Time.time) / Mathf.Max(0.02f, swingDuration));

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
        firstSlotAction.canceled += OnReleased;
        secondSlotAction.performed += OnPressed;
        secondSlotAction.canceled += OnReleased;
        firstSlotAction.Enable();
        secondSlotAction.Enable();
        if (health != null) health.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        if (firstSlotAction == null) return;
        firstSlotAction.performed -= OnPressed;
        firstSlotAction.canceled -= OnReleased;
        secondSlotAction.performed -= OnPressed;
        secondSlotAction.canceled -= OnReleased;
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
        chargeAction = context.action;
        chargeStartTime = Time.time;
        float input = movement.MovementInput.x;
        facing = Mathf.Abs(input) > 0.01f ? Mathf.Sign(input) : playerSprite.flipX ? -1f : 1f;
        requested = true;
    }

    private void OnReleased(InputAction.CallbackContext context)
    {
        if (context.action != chargeAction || (!requested && !charging)) return;
        releaseTime = Time.time;
        released = true;
    }

    private bool CanBegin(float currentTime) => Time.timeScale > 0f && currentTime >= nextUseTime &&
        SkillEquipment.IsEquipped(SkillEquipment.RockAndRoll) && movement.isActiveAndEnabled &&
        movement.IsOnGround && !movement.IsSliding && !movement.IsCrouching && !attack.IsAttacking &&
        (health == null || !health.IsDead) && (chordStrike == null || !chordStrike.BlocksActions) &&
        (guitarSpin == null || !guitarSpin.BlocksActions);

    private void FixedUpdate() => UpdateCharge(Time.time);

    private void UpdateCharge(float currentTime)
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
            charging = true;
            enhanced = effector != null && effector.RegisterSkillUse();
            movement.ClearActionRequests();
            playerSprite.flipX = facing < 0f;
            animator.SetBool("IsAttacking", true);
            animator.SetFloat("AttackProgress", 0f);
            animator.Play("Base Layer.PlayerRockAndRoll", 0, 0f);
        }
        if (charging && released)
        {
            charging = released = false;
            chargeAction = null;
            swingEndTime = currentTime + Mathf.Max(0.02f, swingDuration);
            nextUseTime = currentTime + Mathf.Max(0f, cooldownTime);
            DealDamage(ChargeFraction(releaseTime));
        }
        if (swingEndTime > 0f && currentTime >= swingEndTime) ClearAction();
    }

    private float ChargeFraction(float currentTime) =>
        Mathf.Clamp01((currentTime - chargeStartTime) / Mathf.Max(0.02f, maximumChargeTime));

    private void ClearAction()
    {
        if ((charging || swingEndTime > 0f) && animator != null) animator.SetBool("IsAttacking", false);
        requested = charging = released = false;
        chargeAction = null;
        swingEndTime = 0f;
    }

    private void DealDamage(float charge)
    {
        Vector2 direction = Vector2.right * facing;
        Vector2 origin = bodyCollider != null ? (Vector2)bodyCollider.bounds.center : (Vector2)transform.position;
        Vector2 size = hitboxSize * (enhanced ? Mathf.Max(1f, enhancedRangeMultiplier) : 1f);
        if (size.x <= 0f || size.y <= 0f) return;
        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(targetLayers);
        Physics2D.OverlapBox(origin + direction * (size.x * 0.5f), size, 0f, filter, overlaps);
        hitTargets.Clear();
        float damage = attack.BasicAttackDamage * Mathf.Max(0f, Mathf.Lerp(damageMultipliers.x, damageMultipliers.y, charge));
        foreach (Collider2D other in overlaps)
        {
            Damageable target = other.GetComponentInParent<Damageable>();
            if (target == null || !target.isActiveAndEnabled || target.transform.root == transform.root ||
                !hitTargets.Add(target)) continue;
            Vector2 point = other.ClosestPoint(origin);
            if (!target.TryTakeDamage(new AttackHit(damage, point, direction, 0))) continue;
            effector?.RecordHit(target, damage);
            rhythm?.RecordConfirmedDamage(RhythmHitKind.Skill, damage);
            TargetHitConfirmed?.Invoke(target);
            HitConfirmed?.Invoke(point, direction, 3);
        }
    }
}
