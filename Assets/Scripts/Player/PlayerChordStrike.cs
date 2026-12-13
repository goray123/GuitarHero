using UnityEngine;
using UnityEngine.InputSystem;

// 일반 공격과 이동보다 먼저 스킬 시작과 종료 결정
[DefaultExecutionOrder(-20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(PlayerMovement))]
public class PlayerChordStrike : MonoBehaviour
{
    private static readonly int StrumState = Animator.StringToHash("Base Layer.PlayerChordStrum");
    private static readonly int IsChordStrumming = Animator.StringToHash("IsChordStrumming");
    private static readonly int AirShotState = Animator.StringToHash("Base Layer.PlayerAirShot");
    private static readonly int IsAirShooting = Animator.StringToHash("IsAirShooting");
    private static readonly int AirShotPose = Animator.StringToHash("AirShotPose");

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private ChordNoteProjectile notePrefab;

    [Header("Cooldown (Seconds)")]
    [Tooltip("각 스킬 발동 순간부터 다시 사용할 수 있을 때까지의 시간. 두 음표 스킬은 별도 계산")]
    [SerializeField, Min(0f)] private float cooldownTime = 7f;

    [Header("Chord Strike: Recoil")]
    [Tooltip("바라보는 방향 반대로 이동할 거리. 벽에 막히면 줄어듦")]
    [SerializeField, Min(0f)] private float recoilDistance = 2f;
    [Tooltip("시작 위치 기준 포물선의 최대 높이")]
    [SerializeField, Min(0f)] private float recoilHeight = 0.65f;
    [Tooltip("반동 이동과 다른 행동 제한 시간")]
    [SerializeField, Min(0.02f)] private float recoilDuration = 0.4f;

    [Header("Air Shot: Downward Chord")]
    [Tooltip("에어 샷 시작 위치에서 제자리로 상승하는 높이. 보스1 부스터 돌진을 넘을 여유 포함")]
    [SerializeField, Min(0f)] private float downwardJumpHeight = 1.6f;
    [Tooltip("에어 샷 최고점까지 걸리는 시간. 최고점에서 세 발을 모두 쏜 뒤 조작 가능")]
    [SerializeField, Min(0.02f)] private float downwardRiseTime = 0.26f;
    [Tooltip("바라보는 방향의 수평선에서 아래로 조준하는 각도")]
    [SerializeField, Range(0f, 90f)] private float downwardAimAngle = 60f;
    [Tooltip("에어 샷 기본 음표 사이의 발사 간격(초)")]
    [SerializeField, Min(0f)] private float airShotNoteInterval = 0.06f;

    [Header("Notes")]
    [Tooltip("첫 평타 공격력을 기준으로 계산하는 음표 한 발의 피해 배율")]
    [SerializeField, Min(0f)] private float noteDamageMultiplier = 0.5f;
    [Tooltip("음표가 곡선을 따라 이동할 최대 거리")]
    [SerializeField, Min(0.1f)] private float noteRange = 3f;
    [SerializeField, Min(0.1f)] private float noteSpeed = 10f;
    [Tooltip("음표가 퍼지는 전체 각도")]
    [SerializeField, Range(0f, 90f)] private float spreadAngle = 36f;
    [Tooltip("직선 경로에서 추가로 휘어지는 정도")]
    [SerializeField, Min(0f)] private float curveAmount = 0.3f;
    [Tooltip("플레이어 중심 기준 발사 위치. X는 바라보는 방향으로 적용")]
    [SerializeField] private Vector2 muzzleOffset = new Vector2(0.35f, 0.15f);
    [Tooltip("음표가 부딪힐 적과 지형 레이어")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [Header("Overdrive")]
    [SerializeField, Min(1f)] private float enhancedSpreadMultiplier = 1.5f;
    [SerializeField, Min(1f)] private float enhancedRecoilMultiplier = 1.5f;
    [Tooltip("에어 샷이 추가로 생성하는 유도탄 한 발의 기본 피해")]
    [SerializeField, Min(0f)] private float homingNoteDamage = 5f;
    [SerializeField, Min(0.1f)] private float homingSpawnRadius = 0.8f;
    [SerializeField, Min(0.1f)] private float homingRange = 30f;

    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerGuitarSpin guitarSpin;
    private PlayerRockAndRoll rockAndRoll;
    private PlayerEffector effector;
    private PlayerHealth health;
    private bool enhanced;
    private Animator animator;
    private bool strumming;
    private SpriteRenderer playerSprite;
    private Rigidbody2D body;
    private InputActionMap actions;
    private InputAction skillAction;
    private InputAction downwardSkillAction;
    private bool requested;
    private bool requestedDownward;
    private float requestedFacing;
    private bool active;
    private float facing;
    private float startedAt;
    private float duration;
    private float distance;
    private float height;
    private float nextUseTime;
    private float nextDownwardUseTime;
    private bool downward;
    private SpriteRenderer aimSprite;
    private MaterialPropertyBlock aimProperties;
    private bool aiming;
    private bool previousSpriteEnabled;
    private float aimEndTime;
    private bool airShotAnimating;
    private bool airShotHovering;
    private RigidbodyConstraints2D constraintsBeforeHover;
    private int airShotNotesFired;
    private float airShotBurstStartedAt;
    private float airShotInterval;
    private float airShotDamage;
    private float lastAirShotNoteAt;
    private const float AimRecoveryTime = 0.1f;
    private const int AirShotNoteCount = 3;

    public bool BlocksActions => isActiveAndEnabled && (requested || active);
    public float GetCooldownRemaining(bool useDownward) =>
        Mathf.Max(0f, (useDownward ? nextDownwardUseTime : nextUseTime) - Time.time);
    public float GetCooldownFraction(bool useDownward) =>
        cooldownTime > 0f ? Mathf.Clamp01(GetCooldownRemaining(useDownward) / cooldownTime) : 0f;

    internal void ResetCooldowns() => nextUseTime = nextDownwardUseTime = 0f;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        attack = GetComponent<PlayerAttack>();
        guitarSpin = GetComponent<PlayerGuitarSpin>();
        rockAndRoll = GetComponent<PlayerRockAndRoll>();
        effector = GetComponent<PlayerEffector>();
        health = GetComponent<PlayerHealth>();
        animator = GetComponent<Animator>();
        playerSprite = GetComponent<SpriteRenderer>();
        body = GetComponent<Rigidbody2D>();
        if (inputActions == null || notePrefab == null || playerSprite == null)
        {
            Debug.LogError("PlayerChordStrike의 Input Actions, Note Prefab, SpriteRenderer를 확인해주세요.", this);
            enabled = false;
            return;
        }
        actions = inputActions.FindActionMap("Player", true).Clone();
        skillAction = actions.FindAction("ChordStrike", true);
        downwardSkillAction = actions.FindAction("DownwardChord", true);
    }

    private void OnEnable()
    {
        if (skillAction == null) return;
        skillAction.performed += OnSkill;
        skillAction.Enable();
        downwardSkillAction.performed += OnDownwardSkill;
        downwardSkillAction.Enable();
    }

    private void OnDisable()
    {
        if (skillAction != null)
        {
            skillAction.performed -= OnSkill;
            skillAction.Disable();
            downwardSkillAction.performed -= OnDownwardSkill;
            downwardSkillAction.Disable();
        }
        if (active && body != null)
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        active = false;
        requested = false;
        EndAirShotHover();
        StopStrum();
        EndAim();
    }

    private void OnDestroy() => actions?.Dispose();

    private void OnSkill(InputAction.CallbackContext context) => RequestSlot(0);

    private void OnDownwardSkill(InputAction.CallbackContext context) => RequestSlot(1);

    private void RequestSlot(int slot)
    {
        int skill = SkillEquipment.AtSlot(slot);
        if (skill == SkillEquipment.ChordStrike) RequestSkill(false);
        else if (skill == SkillEquipment.AirShot) RequestSkill(true);
    }

    private void RequestSkill(bool useDownward)
    {
        if (requested || !CanBegin(useDownward, Time.time)) return;
        requestedFacing = AimDirection(playerSprite.flipX ? -1f : 1f);
        requestedDownward = useDownward;
        requested = true;
    }

    private bool CanBegin(bool useDownward, float currentTime)
    {
        if (!SkillEquipment.IsEquipped(useDownward ? SkillEquipment.AirShot : SkillEquipment.ChordStrike) ||
            !movement.isActiveAndEnabled || (health != null && health.IsDead) || Time.timeScale <= 0f ||
            currentTime < (useDownward ? nextDownwardUseTime : nextUseTime) ||
            (rockAndRoll != null && rockAndRoll.BlocksActions) || (active && (downward || !useDownward)))
            return false;

        // 강화 에어 샷은 코드 스트라이크와 스핀, 평타, 슬라이드를 끊을 수 있습니다.
        if (useDownward && effector != null && effector.IsOverdriveReady) return true;
        if (movement.IsSliding) return false;
        return !useDownward || (!active && (guitarSpin == null || !guitarSpin.BlocksActions) &&
            (attack == null || !attack.IsAttacking));
    }

    private void FixedUpdate() => UpdateSkill(Time.time);

    private float AimDirection(float fallback)
    {
        float input = movement.MovementInput.x;
        return Mathf.Abs(input) > 0.01f ? Mathf.Sign(input) : fallback;
    }

    private void UpdateSkill(float currentTime)
    {
        if (requested)
        {
            requested = false;
            if (CanBegin(requestedDownward, currentTime))
            {
                StartSkill(currentTime);
                return;
            }
        }
        if (!active) return;
        if (health != null && health.IsDead)
        {
            active = false;
            EndAirShotHover();
            StopStrum();
            EndAim();
            return;
        }
        if (downward)
        {
            UpdateAirShot(currentTime);
            return;
        }
        if (currentTime + 0.00001f < startedAt + duration) return;
        active = false;
        StopStrum();
        body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
    }

    private void StartSkill(float currentTime)
    {
        downward = requestedDownward;
        facing = requestedFacing;
        enhanced = effector != null && effector.RegisterSkillUse();
        if (!downward || enhanced)
        {
            attack?.CancelForSkill();
            guitarSpin?.CancelForSkill();
        }
        if (downward && enhanced) movement.CancelForSkill();
        EndAim();
        playerSprite.flipX = facing < 0f;
        active = true;
        startedAt = currentTime;
        if (downward) nextDownwardUseTime = startedAt + Mathf.Max(0f, cooldownTime);
        else nextUseTime = startedAt + Mathf.Max(0f, cooldownTime);
        duration = downward
            ? Mathf.Ceil(Mathf.Max(Time.fixedDeltaTime, downwardRiseTime) / Time.fixedDeltaTime) * Time.fixedDeltaTime
            : Mathf.Max(0.02f, recoilDuration);
        distance = downward ? 0f : Mathf.Max(0f, recoilDistance);
        if (enhanced && !downward) distance *= Mathf.Max(1f, enhancedRecoilMultiplier);
        height = Mathf.Max(0f, downward ? downwardJumpHeight : recoilHeight);
        movement.ClearActionRequests();
        if (downward)
        {
            StopStrum();
            airShotNotesFired = 0;
            BeginAim();
        }
        else
        {
            StartStrum();
            FireChordStrike();
        }
    }

    private void StartStrum()
    {
        if (animator == null || !animator.isActiveAndEnabled || !animator.HasState(0, StrumState)) return;
        strumming = true;
        animator.SetBool(IsChordStrumming, true);
        animator.Play(StrumState, 0, 0f);
    }

    private void StopStrum()
    {
        if (!strumming) return;
        strumming = false;
        if (animator != null && animator.isInitialized) animator.SetBool(IsChordStrumming, false);
    }

    private float GetNoteDamage() =>
        (attack != null ? attack.BasicAttackDamage : 0f) * Mathf.Max(0f, noteDamageMultiplier);

    private void FireChordStrike()
    {
        int count = enhanced ? 8 : 5;
        float spread = spreadAngle * (enhanced ? Mathf.Max(1f, enhancedSpreadMultiplier) : 1f);
        float damage = GetNoteDamage();
        for (int i = 0; i < count; i++)
        {
            float lane = (i - (count - 1) * 0.5f) / ((count - 1) * 0.5f);
            FireNote(facing, lane, spread, 0f, noteRange, damage, enhanced);
        }
    }

    private void UpdateAirShot(float currentTime)
    {
        if (!airShotHovering)
        {
            facing = AimDirection(facing);
            playerSprite.flipX = facing < 0f;
            if (currentTime + 0.00001f < startedAt + duration) return;

            // 최고점의 위치를 고정한 상태에서도 충돌체는 피해를 받을 수 있습니다.
            body.linearVelocity = Vector2.zero;
            constraintsBeforeHover = body.constraints;
            body.constraints |= RigidbodyConstraints2D.FreezePosition;
            airShotHovering = true;
            airShotBurstStartedAt = currentTime;
            airShotInterval = Mathf.Max(0f, airShotNoteInterval);
            airShotDamage = GetNoteDamage();
        }

        // 최고점에서 정한 방향으로 가파른 궤적부터 펼칩니다.
        while (airShotNotesFired < AirShotNoteCount &&
            currentTime + 0.00001f >= airShotBurstStartedAt + airShotNotesFired * airShotInterval)
        {
            float lane = Mathf.Lerp(-1f, 1f, airShotNotesFired / (AirShotNoteCount - 1f));
            FireNote(facing, lane, spreadAngle, downwardAimAngle, noteRange * 2f, airShotDamage, enhanced);
            lastAirShotNoteAt = currentTime;
            airShotNotesFired++;
            if (airShotNotesFired == 1 && enhanced) FireHomingNotes();
        }

        if (airShotNotesFired < AirShotNoteCount) return;
        EndAirShotHover();
        active = false;
        aimEndTime = currentTime + AimRecoveryTime;
    }

    private void EndAirShotHover()
    {
        if (!airShotHovering) return;
        airShotHovering = false;
        body.constraints = constraintsBeforeHover;
    }

    private void FireNote(float direction, float lane, float spread, float downwardAngle, float range,
        float damage, bool overdrive)
    {
        float aim = -downwardAngle * Mathf.Deg2Rad;
        Vector2 offset = new Vector2(
            muzzleOffset.x * Mathf.Cos(aim) - muzzleOffset.y * Mathf.Sin(aim),
            muzzleOffset.x * Mathf.Sin(aim) + muzzleOffset.y * Mathf.Cos(aim));
        Vector2 origin = body.position + new Vector2(offset.x * direction, offset.y);
        ChordNoteProjectile note = Instantiate(notePrefab, origin, Quaternion.identity);
        note.Launch(transform, direction, lane, spread, curveAmount, range, noteSpeed, damage, collisionLayers,
            playerSprite.sortingLayerID, playerSprite.sortingOrder + 10, downwardAngle, applyDistortion: false);
        note.PlayChordStrikeVisuals(overdrive);
    }

    private void FireHomingNotes()
    {
        Boss1Health boss = null;
        float nearest = float.PositiveInfinity;
        foreach (var candidate in FindObjectsByType<Boss1Health>(FindObjectsSortMode.None))
        {
            if (!candidate.isActiveAndEnabled || candidate.IsDead) continue;
            float distance = ((Vector2)candidate.transform.position - body.position).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            boss = candidate;
        }
        Vector2 center = GetComponent<Collider2D>().bounds.center;
        for (int i = 0; i < 3; i++)
        {
            float angle = (90f + i * 120f) * Mathf.Deg2Rad;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var note = Instantiate(notePrefab, center + radial * Mathf.Max(0.1f, homingSpawnRadius), Quaternion.identity);
            note.LaunchHoming(transform, boss, radial, homingRange, noteSpeed, homingNoteDamage,
                collisionLayers, playerSprite.sortingLayerID, playerSprite.sortingOrder + 10);
        }
    }

    public Vector2 GetRecoilVelocity(float currentTime, float dt)
    {
        if (airShotHovering) return Vector2.zero;
        dt = Mathf.Max(0.0001f, dt);
        float t0 = Mathf.Clamp01((currentTime - startedAt) / duration);
        float t1 = Mathf.Clamp01((currentTime + dt - startedAt) / duration);
        // A는 왕복 포물선, S는 최고점까지만 상승. 속도로 이동해 벽 충돌 유지.
        float y0 = downward ? height * (2f * t0 - t0 * t0) : 4f * height * t0 * (1f - t0);
        float y1 = downward ? height * (2f * t1 - t1 * t1) : 4f * height * t1 * (1f - t1);
        return new Vector2(-facing * distance * (t1 - t0) / dt,
            (y1 - y0) / dt - Physics2D.gravity.y * body.gravityScale * dt);
    }

    private void BeginAim()
    {
        if (aimSprite == null)
        {
            var visual = new GameObject("S Skill Aim", typeof(SpriteRenderer));
            visual.transform.SetParent(transform, false);
            aimSprite = visual.GetComponent<SpriteRenderer>();
            aimProperties = new MaterialPropertyBlock();
        }
        if (!aiming) previousSpriteEnabled = playerSprite.enabled;
        aiming = true;
        // Keep aim visibility separate from the forceRenderingOff flag used by damage blinking.
        playerSprite.enabled = false;

        if (animator == null || !animator.isActiveAndEnabled || !animator.HasState(0, AirShotState)) return;
        airShotAnimating = true;
        animator.SetFloat(AirShotPose, 0f);
        animator.SetBool(IsAirShooting, true);
        animator.Play(AirShotState, 0, 0f);
    }

    private void Update() => UpdateAirShotPose(Time.time);

    private void UpdateAirShotPose(float currentTime)
    {
        if (!airShotAnimating || !animator.isActiveAndEnabled) return;

        // 클립의 앞부분은 상승, 중간은 각 발의 반동, 끝부분은 착지 자세로 연결합니다.
        float pose = airShotNotesFired == 0
            ? Mathf.Lerp(0f, 0.45f, GetAirShotRiseProgress(currentTime))
            : Mathf.Lerp(0.5f, active ? 0.75f : 1f, GetAirShotRecoilProgress(currentTime));
        animator.SetFloat(AirShotPose, pose);
    }

    private float GetAirShotRiseProgress(float currentTime) => Mathf.Clamp01((currentTime - startedAt) / duration);

    private float GetAirShotRecoilProgress(float currentTime) =>
        Mathf.Clamp01((currentTime - lastAirShotNoteAt) / (active ? Mathf.Max(0.0001f, airShotInterval) : AimRecoveryTime));

    private void LateUpdate()
    {
        if (!aiming) return;
        if (!active && (Time.time >= aimEndTime || (attack != null && attack.IsAttacking) ||
            (guitarSpin != null && guitarSpin.BlocksActions) || (rockAndRoll != null && rockAndRoll.BlocksActions)))
        {
            EndAim();
            return;
        }

        // 시각만 기울여 몸체 콜라이더와 물리 회전은 유지.
        float recoil = airShotNotesFired == 0 ? 0f : Mathf.SmoothStep(1f, 0f, GetAirShotRecoilProgress(Time.time));
        float lean = airShotNotesFired == 0 ? Mathf.SmoothStep(0f, 1f, GetAirShotRiseProgress(Time.time))
            : active ? 1f : 1f - GetAirShotRecoilProgress(Time.time);
        float tilt = downwardAimAngle * (airShotAnimating ? 0.35f : 1f) * lean - 6f * recoil;
        aimSprite.transform.localRotation = Quaternion.Euler(0f, 0f, -facing * tilt);
        aimSprite.transform.localPosition = new Vector3(-facing * 0.07f, 0.04f) * recoil;
        aimSprite.sprite = playerSprite.sprite;
        aimSprite.flipX = facing < 0f;
        aimSprite.flipY = playerSprite.flipY;
        aimSprite.color = playerSprite.color;
        aimSprite.sharedMaterial = playerSprite.sharedMaterial;
        aimSprite.sortingLayerID = playerSprite.sortingLayerID;
        aimSprite.sortingOrder = playerSprite.sortingOrder;
        aimSprite.enabled = previousSpriteEnabled && !playerSprite.forceRenderingOff;
        playerSprite.GetPropertyBlock(aimProperties);
        aimSprite.SetPropertyBlock(aimProperties);
    }

    private void EndAim()
    {
        if (!aiming) return;
        aiming = false;
        if (airShotAnimating && animator != null && animator.isInitialized) animator.SetBool(IsAirShooting, false);
        airShotAnimating = false;
        if (playerSprite != null) playerSprite.enabled = previousSpriteEnabled;
        if (aimSprite != null) aimSprite.enabled = false;
    }
}
