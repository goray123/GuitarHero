using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 같은 물리 프레임에서 공격 여부를 먼저 결정
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(PlayerRhythmGauge))]
public class PlayerAttack : MonoBehaviour
{
    // 실제 피해가 적용된 순간에만 타격 연출 전달
    public event System.Action<Vector2, Vector2, int> HitConfirmed;
    public event System.Action<Damageable> TargetHitConfirmed;
    public event System.Action<Vector2, bool> SlamLanded;
    public event System.Action<int> SwingStarted;

    [SerializeField] private InputActionAsset inputActions;

    [Header("Attack 1 and 2 Timing (Seconds)")]
    [Tooltip("1, 2타 공통 선딜레이")]
    [SerializeField, Min(0.01f)] private float basicWindupTime = 0.24f;
    [Tooltip("1, 2타 공통 휘두르기 구간. 이 구간 안에서 접촉 판정이 시작됨")]
    [SerializeField, Min(0.01f)] private float basicActiveTime = 0.17f;
    [Tooltip("1, 2타 공통 후딜레이. 선딜레이와 후딜레이 중 슬라이드로 취소 가능")]
    [SerializeField, Min(0f)] private float basicRecoveryTime = 0.19f;
    [Tooltip("휘두르기 시작 후 실제 접촉 판정까지의 시간")]
    [SerializeField, Min(0f)] private float basicContactDelay = 0.055f;

    [Header("Attack 3 Timing (Seconds)")]
    [SerializeField, Min(0.01f)] private float thirdWindupTime = 0.44f;
    [SerializeField, Min(0.01f)] private float thirdActiveTime = 0.2f;
    [Tooltip("공중 낙하 공격이 착지한 뒤 히트박스를 유지할 시간")]
    [SerializeField, Min(0f)] private float thirdLandingActiveTime = 0.2f;
    [Tooltip("3타 후딜레이. 선딜레이와 후딜레이 중 슬라이드로 취소 가능")]
    [SerializeField, Min(0f)] private float thirdRecoveryTime = 0.26f;
    [Tooltip("내려찍기 시작부터 접촉 판정까지의 시간")]
    [SerializeField, Min(0f)] private float thirdContactDelay = 0.04f;

    [Header("Up / Down Attack Timing (Seconds)")]
    [Tooltip("윗공격과 아랫공격의 공통 선딜레이")]
    [SerializeField, Min(0.01f)] private float directionalWindupTime = 0.15f;
    [Tooltip("윗공격과 아랫공격의 공통 판정 시간")]
    [SerializeField, Min(0.01f)] private float directionalActiveTime = 0.15f;
    [Tooltip("윗공격과 아랫공격의 공통 후딜레이")]
    [SerializeField, Min(0f)] private float directionalRecoveryTime = 0.15f;
    [Tooltip("윗공격과 아랫공격의 휘두르기 시작부터 접촉 판정까지의 시간")]
    [SerializeField, Min(0f)] private float directionalContactDelay = 0.075f;

    [Header("Attack 3 Movement")]
    [Tooltip("방향키와 함께 3타를 시작할 때 정점까지 이동할 가로 거리")]
    [SerializeField, Min(0f)] private float thirdAdvanceDistance = 1.2f;
    [Tooltip("3타 선딜레이 끝의 정점 높이. 공격 시작 위치 기준")]
    [SerializeField, Min(0f)] private float thirdHopHeight = 0.6f;
    [Tooltip("3타 히트박스 활성 시간 동안 공중에서 수직으로 내려가는 속도")]
    [SerializeField, Min(0.01f)] private float thirdAttackFallSpeed = 20f;

    [Header("Combo")]
    [Tooltip("1, 2타 후딜레이 종료 후 다음 타격을 이어갈 수 있는 시간")]
    [SerializeField, Min(0f)] private float comboResetTime = 1f;
    [Tooltip("후딜레이 마지막 구간에 다음 공격 한 번을 예약. 명중 히트스탑 중에도 예약 가능")]
    [SerializeField, Range(0f, 0.2f)] private float attackBufferTime = 0.1f;

    [Header("Attack Hitboxes")]
    [Tooltip("바라보는 방향에 맞춰 좌우 반전할 히트박스 부모")]
    [SerializeField] private Transform hitboxRoot;
    [SerializeField] private BoxCollider2D attack1Hitbox;
    [SerializeField] private BoxCollider2D attack2Hitbox;
    [SerializeField] private BoxCollider2D attack3Hitbox;
    [SerializeField] private BoxCollider2D upperAttackHitbox;
    [SerializeField] private BoxCollider2D downAttackHitbox;

    [Header("Basic Attack Reach")]
    [Tooltip("플레이어 기준 전방으로 평타 판정과 트레일을 늘리는 배율")]
    [SerializeField, Min(1f)] private float basicForwardReach = 2.5f;
    [Tooltip("플레이어 기준 후방으로 평타 판정과 트레일을 늘리는 배율")]
    [SerializeField, Min(1f)] private float basicRearReach = 1.5f;
    [Tooltip("플레이어 기준 위쪽으로 평타 판정과 트레일을 늘리는 배율")]
    [SerializeField, Min(1f)] private float basicUpwardReach = 1.5f;

    [Header("Attack Damage")]
    [Tooltip("1타 데미지")]
    [SerializeField, Min(0f)] private float attack1Damage = 8f;
    [Tooltip("2타 데미지")]
    [SerializeField, Min(0f)] private float attack2Damage = 8f;
    [Tooltip("3타 데미지")]
    [SerializeField, Min(0f)] private float attack3Damage = 25f;
    [Tooltip("윗공격 데미지")]
    [SerializeField, Min(0f)] private float upperAttackDamage = 8f;
    [Tooltip("아랫공격 데미지")]
    [SerializeField, Min(0f)] private float downAttackDamage = 8f;

    private readonly HashSet<Damageable> hitTargets = new HashSet<Damageable>();

    private PlayerMovement movement;
    private PlayerChordStrike chordStrike;
    private PlayerGuitarSpin guitarSpin;
    private PlayerRockAndRoll rockAndRoll;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private PlayerHitStop hitStop;
    private PlayerRhythmGauge rhythm;
    private Collider2D bodyCollider;
    private InputActionMap playerActions;
    private InputAction attackAction;
    private InputAction moveAction;
    private bool attackRequested;
    private float requestedDirection;
    private float requestedVerticalDirection;
    private float attackDirection;
    private float verticalAttackDirection;
    private bool attackStartedInAir;
    private bool isAttacking;
    private int comboStep;
    private float attackStartTime;
    private float windupEndTime;
    private float activeEndTime;
    private float attackEndTime;
    private float comboResetAt;
    private bool comboTimerPaused;
    private float windupDuration;
    private float activeDuration;
    private float recoveryDuration;
    private float landingActiveDuration;
    private float contactDelayDuration;
    private float attackSpeedMultiplier = 1f;
    private PlayerEffector effector;
    private float attackDamageMultiplier = 1f;
    private float advanceDistance;
    private float hopHeight;
    private bool isDamageActive;
    private bool thirdActiveStarted;
    private bool waitingForLanding;
    private bool isDiveAttack;
    private bool swingStarted;
    private bool slamPresented;

    // 24fps 클립에서 휘두르기 시작, 접촉 자세, 후딜 시작에 해당하는 프레임.
    private static readonly float[] SwingStarts = { 8f / 20f, 7f / 20f, 10f / 24f };
    private static readonly float[] BasicContactPoses = { 15f / 20f, 10f / 20f };
    private static readonly float[] SwingEnds = { 18f / 20f, 18f / 20f, 18f / 24f };
    private const float BasicSwingAtContact = 0.78f;

    public bool IsAttacking => isAttacking;
    // 잔상은 공격 시작 시 고정한 피해 배율과 타격 번호를 사용.
    public int AttackSequence { get; private set; }
    public bool IsDamageActive => isDamageActive;
    public int CurrentComboStep => comboStep;
    public float CurrentDamage => (verticalAttackDirection > 0f ? upperAttackDamage :
        verticalAttackDirection < 0f ? downAttackDamage :
        comboStep == 1 ? attack1Damage : comboStep == 2 ? attack2Damage : attack3Damage) * attackDamageMultiplier;
    public Vector2 CurrentHitDirection => verticalAttackDirection != 0f ? Vector2.up * verticalAttackDirection :
        isDiveAttack ? Vector2.down : spriteRenderer != null && spriteRenderer.flipX ? Vector2.left : Vector2.right;
    public bool IsBasicComboAttack => isAttacking && (comboStep == 1 || comboStep == 2);
    public float CurrentAttackSpeedMultiplier => attackSpeedMultiplier;
    public float CurrentAttackDamageMultiplier => attackDamageMultiplier;
    public float BasicAttackDamage => Mathf.Max(0f, attack1Damage) *
        (rhythm != null && rhythm.isActiveAndEnabled ? rhythm.DistortionDamageMultiplier : 1f);
    public BoxCollider2D CurrentAttackHitbox => !isAttacking ? null :
        verticalAttackDirection > 0f ? upperAttackHitbox : verticalAttackDirection < 0f ? downAttackHitbox :
        comboStep == 1 ? attack1Hitbox : comboStep == 2 ? attack2Hitbox : attack3Hitbox;
    public Vector2 SwingDirection => verticalAttackDirection != 0f ? Vector2.up * verticalAttackDirection :
        comboStep == 3 ? Vector2.down : Vector2.right;
    public float SwingProgress => SwingProgressAt(Time.time);
    private bool IsSliding => movement != null && movement.IsSliding;
    private bool IsUsingSkill => (chordStrike != null && chordStrike.BlocksActions) ||
        (guitarSpin != null && guitarSpin.BlocksActions) || (rockAndRoll != null && rockAndRoll.BlocksActions);

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        chordStrike = GetComponent<PlayerChordStrike>();
        guitarSpin = GetComponent<PlayerGuitarSpin>();
        rockAndRoll = GetComponent<PlayerRockAndRoll>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        hitStop = GetComponent<PlayerHitStop>();
        rhythm = GetComponent<PlayerRhythmGauge>();
        effector = GetComponent<PlayerEffector>();
        bodyCollider = GetComponent<BoxCollider2D>();
        ExpandBasicHitbox(attack1Hitbox);
        ExpandBasicHitbox(attack2Hitbox);
        ExpandBasicHitbox(attack3Hitbox);
        UpdateHitboxes();
        if (inputActions == null || animator == null)
        {
            Debug.LogError("PlayerAttack의 Input Actions와 Animator를 연결해주세요.", this);
            enabled = false;
            return;
        }

        playerActions = inputActions.FindActionMap("Player", true).Clone();
        attackAction = playerActions.FindAction("Attack", true);
        moveAction = playerActions.FindAction("Move", true);
    }

    private void OnEnable()
    {
        if (attackAction == null)
            return;
        attackAction.performed += OnAttack;
        moveAction.Enable();
        attackAction.Enable();
    }

    private void OnDisable()
    {
        if (attackAction != null)
        {
            attackAction.performed -= OnAttack;
            playerActions.Disable();
        }
        StopAttack();
        comboStep = 0;
        comboTimerPaused = false;
    }

    private void OnDestroy()
    {
        playerActions?.Dispose();
        playerActions = null;
        attackAction = null;
        moveAction = null;
    }

    private void OnAttack(InputAction.CallbackContext context)
    {
        if (BossPauseMenu.IsPaused || IsSliding || IsUsingSkill || attackRequested)
            return;
        bool inHitStop = hitStop != null && hitStop.IsStopped;
        // 메뉴 일시정지와 명중 히트스탑을 구분. 예약은 한 번만 보관.
        if (Time.timeScale <= 0f && !inHitStop)
            return;
        if (isAttacking && !inHitStop &&
            (attackEndTime - Time.time > attackBufferTime || Time.time < activeEndTime))
            return;

        // 입력 순간의 방향을 저장해 시전 중 방향 변경 방지
        Vector2 input = moveAction.ReadValue<Vector2>();
        attackRequested = true;
        requestedDirection = Mathf.Abs(input.x) > 0.01f ? Mathf.Sign(input.x) : 0f;
        requestedVerticalDirection = Mathf.Abs(input.y) > 0.01f ? Mathf.Sign(input.y) : 0f;
    }

    private void FixedUpdate()
    {
        UpdateAttack(Time.time);
    }

    private void Update()
    {
        UpdateAnimation(Time.time);
    }

    private void LateUpdate()
    {
        UpdateHitboxDirection();
    }

    private void UpdateAttack(float currentTime)
    {
        // 같은 프레임에 들어온 공격도 스킬 시작 시 예약 취소
        if (IsUsingSkill) attackRequested = false;
        UpdateDiveTiming(currentTime);
        bool attackEnded = false;
        if (isAttacking && currentTime >= attackEndTime)
        {
            attackEnded = true;
            isAttacking = false;
            if (comboStep < 3)
            {
                // 후딜레이가 끝난 시각부터 연속타 유지 시간 계산
                comboResetAt = attackEndTime + Mathf.Max(0f, comboResetTime);
            }
            else
            {
                comboStep = 0;
            }
        }

        if (!isAttacking && !attackEnded && !comboTimerPaused && currentTime >= comboResetAt)
            comboStep = 0;
        if (attackRequested && !isAttacking && !IsSliding)
        {
            attackRequested = false;
            StartAttack(currentTime, requestedDirection);
        }

        if (isAttacking && !swingStarted && currentTime >= windupEndTime)
        {
            swingStarted = true;
            SwingStarted?.Invoke(comboStep);
        }
        isDamageActive = isAttacking && currentTime >= windupEndTime + contactDelayDuration && currentTime < activeEndTime;
        animator.SetBool("IsAttacking", isAttacking || (rockAndRoll != null && rockAndRoll.IsPresenting));
        UpdateHitboxes();
        UpdateAnimation(currentTime);
    }

    // 공중 3타는 착지까지 유지한 뒤 착지 판정 시간부터 계산
    private void UpdateDiveTiming(float currentTime)
    {
        if (!isAttacking || comboStep != 3 || currentTime < windupEndTime)
            return;

        if (!thirdActiveStarted)
        {
            thirdActiveStarted = true;
            waitingForLanding = movement != null && !movement.IsOnGround;
            isDiveAttack = waitingForLanding;
            if (waitingForLanding)
            {
                activeEndTime = float.PositiveInfinity;
                attackEndTime = float.PositiveInfinity;
            }
            else
                PresentSlam();
        }

        if (waitingForLanding && movement.IsOnGround)
        {
            waitingForLanding = false;
            activeEndTime = currentTime + landingActiveDuration;
            attackEndTime = activeEndTime + recoveryDuration;
            PresentSlam();
        }
    }

    private void PresentSlam()
    {
        if (slamPresented) return;
        slamPresented = true;
        Vector2 point = bodyCollider != null ?
            new Vector2(bodyCollider.bounds.center.x, bodyCollider.bounds.min.y) : (Vector2)transform.position;
        // 착지 연출은 피해와 분리. 이미 맞은 대상에게 추가 피해를 주지 않음.
        NotifySlamLanded(point);
    }

    internal void NotifySlamLanded(Vector2 point, bool isRockAndRoll = false) => SlamLanded?.Invoke(point, isRockAndRoll);

    public bool CanCancelWithSlide(float currentTime)
    {
        return isAttacking && currentTime < attackEndTime &&
            (currentTime < windupEndTime || currentTime >= activeEndTime);
    }

    // 슬라이드 캔슬은 타격 순서를 유지하고 초기화 타이머만 정지
    public void CancelForSlide()
    {
        StopAttack();
        comboTimerPaused = comboStep > 0;
    }

    public void CancelForSkill()
    {
        StopAttack();
        comboStep = 0;
        comboTimerPaused = false;
    }

    public void ResumeComboAfterSlide(float currentTime)
    {
        if (!comboTimerPaused)
            return;

        // 캔슬 슬라이드가 끝난 시각부터 연속타 입력 시간 계산
        comboResetAt = currentTime + Mathf.Max(0f, comboResetTime);
        comboTimerPaused = false;
    }

    private void StopAttack()
    {
        isAttacking = false;
        isDamageActive = false;
        waitingForLanding = false;
        thirdActiveStarted = false;
        isDiveAttack = false;
        attackRequested = false;
        requestedVerticalDirection = 0f;
        UpdateHitboxes();
        if (animator != null)
            animator.SetBool("IsAttacking", false);
    }

    // 위치 곡선의 차분으로 전진량 보존. 벽 충돌은 물리 엔진이 처리.
    public Vector2 GetAttackVelocity(Vector2 velocity, bool isGrounded, float currentTime,
        float fixedDeltaTime, float gravityScale)
    {
        if (!isAttacking || IsBasicComboAttack || (comboStep != 3 && (attackStartedInAir || !isGrounded)))
            return velocity;

        velocity.x = 0f;
        if (verticalAttackDirection != 0f)
            return velocity;
        float dt = Mathf.Max(0.0001f, fixedDeltaTime);
        float advanceStart = attackStartTime;
        float advanceEnd = windupEndTime;
        if (attackDirection != 0f && currentTime + dt > advanceStart && currentTime < advanceEnd)
        {
            float t0 = Mathf.InverseLerp(advanceStart, advanceEnd, currentTime);
            float t1 = Mathf.InverseLerp(advanceStart, advanceEnd, currentTime + dt);
            velocity.x = attackDirection * advanceDistance *
                (Mathf.SmoothStep(0f, 1f, t1) - Mathf.SmoothStep(0f, 1f, t0)) / dt;
        }
        // 제자리 3타도 같은 높이로 상승. 방향 입력은 가로 전진만 결정.
        if (comboStep == 3 && currentTime < windupEndTime)
        {
            float t0 = Mathf.Clamp01((currentTime - attackStartTime) / windupDuration);
            float t1 = Mathf.Clamp01((currentTime + dt - attackStartTime) / windupDuration);
            float y0 = hopHeight * (2f * t0 - t0 * t0);
            float y1 = hopHeight * (2f * t1 - t1 * t1);
            velocity.y = (y1 - y0) / dt - Physics2D.gravity.y * gravityScale * dt;
        }
        else if (comboStep == 3 && currentTime >= windupEndTime && currentTime < activeEndTime && !isGrounded)
        {
            velocity.y = -Mathf.Max(0.01f, thirdAttackFallSpeed);
        }
        return velocity;
    }

    private void StartAttack(float currentTime, float direction)
    {
        AttackSequence++;
        hitTargets.Clear();
        waitingForLanding = false;
        thirdActiveStarted = false;
        isDiveAttack = false;
        swingStarted = false;
        slamPresented = false;
        attackStartedInAir = movement != null && !movement.IsOnGround;
        verticalAttackDirection = requestedVerticalDirection > 0f ? 1f :
            requestedVerticalDirection < 0f && attackStartedInAir ? -1f : 0f;
        requestedVerticalDirection = 0f;
        // 방향 공격은 콤보를 끊고, 공중의 다음 일반 공격은 최대 2타까지만 진행.
        comboStep = verticalAttackDirection != 0f ? 0 :
            comboStep >= (attackStartedInAir ? 2 : 3) ? 1 : comboStep + 1;
        comboTimerPaused = false;
        isAttacking = true;
        isDamageActive = false;
        attackDirection = direction;
        movement?.ClearSlideRequest();
        if (spriteRenderer != null && direction != 0f)
            spriteRenderer.flipX = direction < 0f;

        bool third = comboStep == 3;
        bool directional = verticalAttackDirection != 0f;
        // 이 공격의 모든 구간과 피해는 시작 시점의 리듬 배율로 고정.
        attackSpeedMultiplier = rhythm != null && rhythm.isActiveAndEnabled ? rhythm.AttackSpeedMultiplier : 1f;
        attackDamageMultiplier = rhythm != null && rhythm.isActiveAndEnabled ? rhythm.DistortionDamageMultiplier : 1f;
        windupDuration = Mathf.Max(0.01f, directional ? directionalWindupTime : third ? thirdWindupTime : basicWindupTime) / attackSpeedMultiplier;
        float active = Mathf.Max(0.01f, directional ? directionalActiveTime : third ? thirdActiveTime : basicActiveTime) / attackSpeedMultiplier;
        activeDuration = active;
        recoveryDuration = Mathf.Max(0f, directional ? directionalRecoveryTime : third ? thirdRecoveryTime : basicRecoveryTime) / attackSpeedMultiplier;
        landingActiveDuration = Mathf.Max(0f, thirdLandingActiveTime) / attackSpeedMultiplier;
        float contactDelay = directional ? directionalContactDelay : third ? thirdContactDelay : basicContactDelay;
        contactDelayDuration = Mathf.Clamp(contactDelay / attackSpeedMultiplier, 0f, activeDuration * 0.5f);
        advanceDistance = Mathf.Max(0f, thirdAdvanceDistance);
        hopHeight = Mathf.Max(0f, thirdHopHeight);
        attackStartTime = currentTime;
        windupEndTime = currentTime + windupDuration;
        activeEndTime = windupEndTime + active;
        attackEndTime = activeEndTime + recoveryDuration;

        animator.SetBool("IsAttacking", true);
        animator.SetFloat("AttackProgress", 0f);
        string animation = verticalAttackDirection > 0f ? "PlayerUpperAttack" :
            verticalAttackDirection < 0f ? "PlayerDownAttack" : "PlayerAttack" + comboStep;
        animator.Play("Base Layer." + animation, 0, 0f);
        UpdateHitboxes();
    }

    private void UpdateAnimation(float currentTime)
    {
        if (rockAndRoll != null && rockAndRoll.IsPresenting)
        {
            animator.SetFloat("AttackProgress", rockAndRoll.AnimationProgress);
            return;
        }
        if (!isAttacking || animator == null)
            return;
        float swingStart = verticalAttackDirection != 0f ? 2f / 6f : SwingStarts[comboStep - 1];
        float swingEnd = verticalAttackDirection != 0f ? 4f / 6f : SwingEnds[comboStep - 1];
        float progress;
        if (currentTime < windupEndTime)
        {
            float windup = Mathf.InverseLerp(attackStartTime, windupEndTime, currentTime);
            // 준비 자세까지 올라간 뒤 끝에서 힘을 모으는 시간을 확보.
            if (IsBasicComboAttack) windup *= 2f - windup;
            progress = Mathf.Lerp(0f, swingStart, windup);
        }
        else if (currentTime < activeEndTime)
        {
            float swing = SwingProgressAt(currentTime);
            if (IsBasicComboAttack)
            {
                float contactPose = BasicContactPoses[comboStep - 1];
                progress = swing < BasicSwingAtContact ?
                    Mathf.Lerp(swingStart, contactPose, swing / BasicSwingAtContact) :
                    Mathf.Lerp(contactPose, swingEnd, Mathf.InverseLerp(BasicSwingAtContact, 1f, swing));
            }
            else
                progress = Mathf.Lerp(swingStart, swingEnd, swing);
        }
        else
            progress = Mathf.Lerp(swingEnd, 1f, Mathf.InverseLerp(activeEndTime, attackEndTime, currentTime));
        // Inspector의 각 구간 시간에 애니메이션도 맞춤
        animator.SetFloat("AttackProgress", progress);
    }

    private float SwingProgressAt(float currentTime)
    {
        if (comboStep == 0)
            return Mathf.InverseLerp(windupEndTime, activeEndTime, currentTime);
        if (comboStep < 3)
        {
            // 트레일과 자세가 같은 시각에 가속하고, 접촉 후에는 관성으로 천천히 마무리.
            float contactTime = windupEndTime + contactDelayDuration;
            if (currentTime < contactTime)
            {
                float approach = Mathf.InverseLerp(windupEndTime, contactTime, currentTime);
                return BasicSwingAtContact * approach * approach;
            }
            float followThrough = Mathf.InverseLerp(contactTime, activeEndTime, currentTime);
            return Mathf.Lerp(BasicSwingAtContact, 1f, followThrough * followThrough);
        }
        if (slamPresented)
            return 1f;

        // When falling past a ledge, hold the pre-impact pose until the actual landing.
        float descent = Mathf.Max(2f * Time.fixedDeltaTime, hopHeight / Mathf.Max(0.01f, thirdAttackFallSpeed));
        return 0.99f * Mathf.InverseLerp(windupEndTime, windupEndTime + descent, currentTime);
    }

    internal Vector2 ScaleBasicAttackReach(Vector2 point, float upwardOrigin = 0f)
    {
        point.x *= point.x >= 0f ? basicForwardReach : basicRearReach;
        if (point.y > upwardOrigin)
            point.y = upwardOrigin + (point.y - upwardOrigin) * basicUpwardReach;
        return point;
    }

    private void ExpandBasicHitbox(BoxCollider2D hitbox)
    {
        if (hitbox == null) return;

        // 앞·뒤·위쪽 끝을 따로 늘리고, 아래쪽 끝은 기존 위치에 둔다.
        Vector2 origin = hitbox.transform.InverseTransformPoint(transform.position);
        Vector2 center = hitbox.offset - origin;
        Vector2 halfSize = hitbox.size * 0.5f;
        Vector2 min = ScaleBasicAttackReach(center - halfSize);
        Vector2 max = ScaleBasicAttackReach(center + halfSize);
        hitbox.offset = origin + (min + max) * 0.5f;
        hitbox.size = max - min;
    }

    private void UpdateHitboxes()
    {
        SetHitbox(attack1Hitbox, isDamageActive && comboStep == 1);
        SetHitbox(attack2Hitbox, isDamageActive && comboStep == 2);
        SetHitbox(attack3Hitbox, isDamageActive && comboStep == 3);
        SetHitbox(upperAttackHitbox, isDamageActive && verticalAttackDirection > 0f);
        SetHitbox(downAttackHitbox, isDamageActive && verticalAttackDirection < 0f);
        UpdateHitboxDirection();
    }

    // 활성 히트박스에 닿은 대상은 타격당 한 번만 피해 적용
    public void TryHit(Collider2D hitbox, Collider2D other)
    {
        if (!isActiveAndEnabled || !isDamageActive || !isAttacking)
            return;
        Collider2D activeHitbox = CurrentAttackHitbox;
        if (hitbox == null || hitbox != activeHitbox || !hitbox.enabled || other == null)
            return;
        Damageable target = other.GetComponentInParent<Damageable>();
        if (target == null || !target.isActiveAndEnabled ||
            target.transform.root == transform.root || hitTargets.Contains(target))
            return;
        float damage = verticalAttackDirection > 0f ? upperAttackDamage :
            verticalAttackDirection < 0f ? downAttackDamage :
            comboStep == 1 ? attack1Damage : comboStep == 2 ? attack2Damage : attack3Damage;
        damage *= attackDamageMultiplier;
        Vector2 direction = verticalAttackDirection != 0f ? Vector2.up * verticalAttackDirection : isDiveAttack ? Vector2.down :
            (spriteRenderer != null && spriteRenderer.flipX ? Vector2.left : Vector2.right);
        // 판정 중심이 적 내부에 들어가도 표면에 접촉 이펙트를 표시.
        Vector2 probe = direction.y != 0f ?
            new Vector2(Mathf.Clamp(hitbox.bounds.center.x, other.bounds.min.x, other.bounds.max.x),
                direction.y > 0f ? other.bounds.min.y - 1f : other.bounds.max.y + 1f) :
            new Vector2(direction.x > 0f ? other.bounds.min.x - 1f : other.bounds.max.x + 1f,
                Mathf.Clamp(hitbox.bounds.center.y, other.bounds.min.y, other.bounds.max.y));
        Vector2 point = other.ClosestPoint(probe);
        Vector2 displayPoint = hitbox.bounds.center;
        if (direction.y != 0f)
            displayPoint.y += direction.y * (hitbox.bounds.extents.y + 0.05f);
        else
            displayPoint.x += direction.x * (hitbox.bounds.extents.x + 0.05f);
        if (target.TryTakeDamage(new AttackHit(Mathf.Max(0f, damage), point, displayPoint, direction, comboStep)))
        {
            hitTargets.Add(target);
            effector?.RecordHit(target, damage);
            rhythm?.RecordConfirmedDamage(damage);
            // 정지에 들어가기 전에 접촉 순간의 스프라이트를 확정.
            UpdateAnimation(Time.time);
            animator.Update(0f);
            TargetHitConfirmed?.Invoke(target);
            HitConfirmed?.Invoke(point, direction, comboStep);
        }
    }

    private static void SetHitbox(BoxCollider2D hitbox, bool active)
    {
        if (hitbox == null)
            return;
        hitbox.isTrigger = true;
        hitbox.enabled = active;
    }

    private void UpdateHitboxDirection()
    {
        if (hitboxRoot == null || spriteRenderer == null)
            return;
        Vector3 scale = hitboxRoot.localScale;
        scale.x = Mathf.Abs(scale.x) * (spriteRenderer.flipX ? -1f : 1f);
        hitboxRoot.localScale = scale;
    }
}
