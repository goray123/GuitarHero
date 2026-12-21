using UnityEngine;

// 몸체는 공격을 받는 트리거이며, 플레이어와의 접촉만 따로 해소한다.
[DefaultExecutionOrder(500), RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public partial class Boss2Combat : Damageable
{
    public enum Stage { Waiting, Windup, Strike, LeapWindup, Leap, Recovery, Dead, Transition, HangingMove, RushPrepare, RushAim, RushDive, RushRebound, ReturnToView,
        KickApproach, KickPrepare, KickSpin, KickLand, HurricanePrepare, HurricaneTravel, HurricaneOpen, HurricaneSpin, HurricaneThrow, HurricaneLand,
        WhirlwindPrepare, WhirlwindActive, WhirlwindRecovery, RebarClimb, RebarEquip, RebarVolley, PlayerDefeated,
        DropSlamLaunch, DropSlamTrack, DropSlamLock, DropSlamFall, DropSlamRecovery, RushBrace }
    [Header("References")]
    [SerializeField] private PlayerMovement player;
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private BoxCollider2D attackBox;
    [SerializeField] private Sprite idle, jump, leapReady, leapAttack;
    [SerializeField] private Sprite[] preparations = new Sprite[3], strikes = new Sprite[3];
    [Header("Arena (tile units)")]
    [SerializeField] private float leftEdge = -13.5f, rightEdge = 13.5f, groundY;
    [Header("Health / Pattern selection")]
    [SerializeField, Min(1)] private float maxHealth = 400;
    [SerializeField, Min(0)] private float patternInterval = 1;
    [SerializeField, Min(0)] private float phase2PatternInterval = .8f;
    [SerializeField, Min(0)] private float meleeDistance = 3f;
    [Header("Body contact")]
    [SerializeField, Min(0f)] private float contactDamage = 10f;
    [SerializeField, Min(0f)] private float contactPushSpeed = 8f;
    [Header("Triple attack")]
    [SerializeField, Min(.01f)] private float windupTime = .4f;
    [SerializeField, Min(.01f)] private float activeTime = .4f;
    [SerializeField, Min(.01f)] private float phase2WindupTime = .35f;
    [SerializeField, Min(.01f)] private float phase2ActiveTime = .35f;
    [SerializeField, Min(0)] private float advanceDistance = 1;
    [SerializeField, Min(.01f)] private float advanceTime = .1f;
    [SerializeField, Min(0)] private float rightDamage = 10, leftDamage = 10, tailDamage = 15;
    [Header("Melee slash")]
    [SerializeField] private Sprite meleeSlashSprite;
    [SerializeField, Range(.05f,1f)] private float meleeSlashWidthFraction=.82f;
    [Tooltip("공격 원본의 왼쪽 위 기준 픽셀 좌표. 1타, 2타, 꼬리, 점프 할퀴기 순서")]
    [SerializeField] private Vector2[] slashContactPixels={
        new Vector2(8,695),new Vector2(8,622),new Vector2(22,480),new Vector2(165,765)
    };
    private SpriteRenderer frontSlash;
    [Header("Jump scratch")]
    [SerializeField, Min(.01f)] private float leapWindupTime = .3f, leapDuration = .65f;
    [SerializeField, Min(0)] private float leapHeight = 1;
    [SerializeField, Range(.5f,1)] private float scratchStart = .7f;
    [SerializeField, Min(0)] private float scratchDamage = 15;
    [SerializeField, Min(0)] private float leapRecovery = .3f;
    public Stage CurrentStage { get; private set; }
    public float CurrentHealth { get; private set; }
    public event System.Action Defeated;
    public override float RemainingHealth => CurrentHealth;
    public float MaxHealth => Mathf.Max(1f, maxHealth);
    public bool IsPhaseTwo => CurrentHealth <= MaxHealth * .5f;
    private float PatternInterval => IsPhaseTwo ? phase2PatternInterval : patternInterval;
    private float WindupDuration => IsPhaseTwo ? phase2WindupTime : windupTime;
    private float ActiveDuration => IsPhaseTwo ? phase2ActiveTime : activeTime;
    public int ComboStep => combo + 1;
    public float Gap => playerBody == null ? float.PositiveInfinity : Mathf.Max(0, Mathf.Abs(body.bounds.center.x-playerBody.bounds.center.x)-body.bounds.extents.x-playerBody.bounds.extents.x);
    private Rigidbody2D rb;
    private Rigidbody2D playerRb;
    private BoxCollider2D body;
    private Collider2D playerBody;
    private PlayerHealth health;
    private float timer, facing = -1;
    private int combo, lastPattern = -1;
    private bool hitThisStrike;
    private bool encounterCombat = true;
    private Vector2 moveStart, leapTarget;

    private void Awake()
    {
        rb=GetComponent<Rigidbody2D>(); body=GetComponent<BoxCollider2D>(); body.isTrigger=true;
        originalVisualScale=referenceVisualScale;
        if(player==null)player=FindFirstObjectByType<PlayerMovement>();
        if(player!=null){playerBody=player.GetComponent<BoxCollider2D>();health=player.GetComponent<PlayerHealth>();playerRb=player.GetComponent<Rigidbody2D>();}
        CurrentHealth=MaxHealth; timer=PatternInterval; Pose(idle); CloseAttack();
    }
    public override bool TryTakeDamage(float damage)
    {
        if(!encounterCombat||CurrentStage==Stage.Dead||CurrentStage==Stage.PlayerDefeated||!isActiveAndEnabled||damage<=0||float.IsNaN(damage)||float.IsInfinity(damage))return false;
        bool wasPhaseTwo=IsPhaseTwo;
        CurrentHealth=Mathf.Max(0,CurrentHealth-damage);
        if(!wasPhaseTwo && IsPhaseTwo && CurrentHealth>0f) phaseSurgeStarted=Time.time;
        // Preserve elapsed waiting time when damage crosses the phase boundary.
        if(!wasPhaseTwo && IsPhaseTwo && CurrentStage==Stage.Waiting)
            timer=Mathf.Max(0,timer+phase2PatternInterval-patternInterval);
        RefreshHealthHud();
        if(CurrentHealth==0)
        {
            CurrentStage=Stage.Dead;
            CleanupFinalPatterns();
            ReleasePlayer();
            CloseAttack();
            HideRushLine();
            ClearPatternEffects();
            body.enabled=false;
            if (Defeated != null) Defeated.Invoke();
            else PoseEntranceIdle();
        }
        return true;
    }
    private void FixedUpdate()
    {
        if(!encounterCombat || CurrentStage==Stage.Dead || CurrentStage==Stage.PlayerDefeated)return;
        if(player==null || health==null || playerBody==null){HideRushLine();ReleasePlayer();CloseAttack();return;}
        if(health.IsDead)
        {
            OnPlayerDied();
            return;
        }
        if(Time.timeScale<=0)return;
        float dt=Time.fixedDeltaTime;
        TickPattern(dt);
        ResolveBodyContact(dt);
    }

    internal float ArenaFloor => groundY;
    internal Vector2 ArenaEdges => new Vector2(leftEdge, rightEdge);
    internal SpriteRenderer Art => visual;
    internal float EntranceRailHeight => railHeights.Length > 0 ? Mathf.Max(railHeights) : groundY + 8.5f;

    internal Vector2 PoseOnEntranceRail(Vector2 landing, float playerX)
    {
        facing = playerX < landing.x ? -1f : 1f;
        RestorePose();
        Pose(At(hangFrames, 0));
        var point = new Vector2(landing.x + .7f, EntranceRailHeight - visual.sprite.bounds.max.y * visual.transform.localScale.y);
        SetPresentationPosition(point);
        return point;
    }

    internal void SetPresentationPosition(Vector2 point)
    {
        rb.position = point;
        transform.position = new Vector3(point.x, point.y, transform.position.z);
    }

    internal void PoseEntranceDrop() => Pose(jump);

    internal void PoseEntranceLand(float compression)
    {
        Pose(leapReady);
        Vector3 scale = visual.transform.localScale;
        visual.transform.localScale = new Vector3(scale.x * (1f + .12f * compression), scale.y * (1f - .23f * compression), scale.z);
    }

    internal void PoseEntranceIdle()
    {
        RestorePose();
        Pose(idle);
    }

    internal void PoseShutdown(float collapse, float fall)
    {
        RestorePose();
        Pose(fall < .75f ? jump : leapReady);
        Vector3 scale = visual.transform.localScale;
        visual.transform.localScale = new Vector3(scale.x * (1f + .1f * collapse), scale.y * (1f - .6f * collapse), scale.z);
        visual.transform.localRotation = Quaternion.Euler(0f, 0f, facing * (16f * fall + 24f * collapse));
        visual.transform.localPosition = Vector3.up * (.31f * collapse);
        visual.color = Color.Lerp(Color.white, new Color(.29f, .31f, .36f), collapse);
    }

    internal Boss2EffectLines CreateEffects(Transform parent) => new Boss2EffectLines(parent, visual, rebarMaterial);

    internal void SetEncounterVisibility(bool visible, bool combat)
    {
        encounterCombat = combat;
        body.enabled = combat;
        visual.enabled = visible;
        if (healthHud != null) healthHud.SetActive(combat && isActiveAndEnabled);
    }

    private void TickPattern(float dt)
    {
        if(TickDropSlam(dt))return;
        if(TickFinalPatterns(dt))return;
        if(TickStructurePatterns(dt))return;
        if(TickHanging(dt))return;
        if(CurrentStage==Stage.Waiting){timer-=dt;if(timer<=0){
            if(TryTransition())return;
            SelectGroundPattern();
        }return;}        timer+=dt;
        switch(CurrentStage){
        case Stage.Windup:
            if(timer>=WindupDuration){timer=0;CurrentStage=Stage.Strike;moveStart=rb.position;hitThisStrike=false;Pose(At(strikes,combo));}break;
        case Stage.Strike:
            Move(new Vector2(moveStart.x+facing*advanceDistance*Mathf.Clamp01(timer/Mathf.Max(.01f,advanceTime)),groundY));
            AttackShape(combo,combo==0?rightDamage:combo==1?leftDamage:tailDamage);
            if(timer>=ActiveDuration){CloseAttack();combo++;if(combo<3){FacePlayer();timer=0;CurrentStage=Stage.Windup;Pose(At(preparations,combo));}else Finish();}break;
        case Stage.LeapWindup:
            if(timer>=leapWindupTime){timer=0;CurrentStage=Stage.Leap;moveStart=rb.position;Pose(jump);}break;
        case Stage.Leap:
            float t=Mathf.Clamp01(timer/Mathf.Max(.01f,leapDuration));
            Vector2 pos=Vector2.Lerp(moveStart,leapTarget,t);pos.y=groundY+4*leapHeight*t*(1-t);Move(pos);
            if(t>=scratchStart){Pose(leapAttack);AttackShape(3,scratchDamage);}
            if(t>=1){GroundImpact(pos,.7f);CloseAttack();timer=0;CurrentStage=Stage.Recovery;Pose(idle);}break;
        case Stage.Recovery:if(timer>=leapRecovery)Finish();break;
        }
    }

    private void ResolveBodyContact(float dt)
    {
        if (playerRb == null || !body.enabled || !playerBody.enabled || player.IsSliding || capturedBody != null ||
            health.IsDead || playerRb.bodyType != RigidbodyType2D.Dynamic) return;

        Bounds bossBounds = body.bounds;
        Bounds playerBounds = playerBody.bounds;
        Vector2 step = playerRb.linearVelocity * dt;
        playerBounds.Encapsulate(playerBounds.min + (Vector3)step);
        playerBounds.Encapsulate(playerBody.bounds.max + (Vector3)step);
        if (!playerBounds.Intersects(bossBounds)) return;

        Bounds actual = playerBody.bounds;
        float side = actual.center.x < bossBounds.center.x ? -1f : 1f;
        float playerHalf = actual.extents.x;
        float clearance = bossBounds.extents.x + playerHalf + .015f;
        float safeCenter = bossBounds.center.x + side * clearance;
        if (safeCenter - playerHalf < leftEdge || safeCenter + playerHalf > rightEdge)
        {
            side = -side;
            safeCenter = bossBounds.center.x + side * clearance;
        }

        bool damaged = health.TryTakeDamage(new AttackHit(contactDamage, actual.center, Vector2.right * side,
            0, AttackHitSource.Boss));
        Vector2 velocity = playerRb.linearVelocity;
        // 무적 중에도 몸체 안쪽으로 이동할 수 없다.
        float separation = (safeCenter - actual.center.x) * side;
        if (separation > 0f) playerRb.position += Vector2.right * (separation * side);
        velocity.x = side * Mathf.Max(velocity.x * side, damaged ? contactPushSpeed : 0f);
        playerRb.linearVelocity = velocity;
    }
    private void Begin(int pattern)
    {
        FacePlayer();lastPattern=pattern;timer=0;combo=0;hitThisStrike=false;
        if(pattern==0){CurrentStage=Stage.Windup;Pose(At(preparations,0));}
        else {CurrentStage=Stage.LeapWindup;Pose(leapReady);
            // Lock the destination at activation: the player can escape after seeing the windup.
            float x=playerBody.bounds.center.x-facing*(body.bounds.extents.x+hitboxes[3].width*.5f);
            leapTarget=new Vector2(ClampX(x),groundY);}
    }
    private void Finish(){patternsSinceTransition++;CloseAttack();CurrentStage=Stage.Waiting;timer=PatternInterval;Pose(idle);}
    private void FacePlayer(){facing=player.transform.position.x<transform.position.x?-1:1; if(visual!=null)visual.flipX=facing>0;}
    private float ClampX(float x)=>Mathf.Clamp(x,leftEdge+body.bounds.extents.x,rightEdge-body.bounds.extents.x);
    private void Move(Vector2 p){p.x=ClampX(p.x);rb.MovePosition(p);}
    private Sprite At(Sprite[] sprites,int i)=>sprites!=null&&i<sprites.Length&&sprites[i]!=null?sprites[i]:idle;
    private void Pose(Sprite sprite){if(visual!=null&&sprite!=null){visual.sprite=sprite;visual.transform.localScale=ScaleForSprite(sprite);}}
    private void CloseAttack()
    {
        if(attackBox!=null)attackBox.enabled=false;
        if(frontSlash!=null)frontSlash.enabled=false;
    }

    private void ShowMeleeSlash(int strikeIndex)
    {
        if(meleeSlashSprite==null)return;
        Vector2 size=attackBox.size;
        float width=size.x*meleeSlashWidthFraction;
        Vector2 center=attackBox.offset+Vector2.right*(facing*(size.x-width)*.5f);
        if(strikeIndex>=0 && strikeIndex<slashContactPixels.Length){
            // Anchor the bright arc (20% from the leading edge) to the claw, not the PNG center.
            Sprite pose=visual.sprite;
            Vector2 pixel=slashContactPixels[strikeIndex];
            pixel.y=pose.rect.height-pixel.y;
            Vector2 contact=(pixel-pose.pivot)/pose.pixelsPerUnit;
            if(visual.flipX)contact.x=-contact.x;
            center=attackBox.transform.InverseTransformPoint(visual.transform.TransformPoint(contact));
            center.x-=facing*width*.30f;
            center.y-=size.y*.05f;
            // Keep the low jumping slash above the floor as the boss lands.
            if(strikeIndex==3)center.y=Mathf.Max(center.y,attackBox.offset.y);
        }
        PlaceSlash(ref frontSlash,facing,width,size,center);
        float duration = strikeIndex == 3 ? leapDuration * Mathf.Max(.01f, 1f - scratchStart) : ActiveDuration;
        float elapsed = strikeIndex == 3 ? Mathf.Max(0f, timer - leapDuration * scratchStart) : timer;
        float alpha = Mathf.Lerp(1f, .25f, Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(.01f, duration)));
        frontSlash.color = Boss2EffectLines.Alpha(strikeIndex == 2 ? Boss2EffectLines.Spark : Color.white, alpha);
    }

    private void PlaceSlash(ref SpriteRenderer slash,float side,float width,Vector2 size,Vector2 center)
    {
        if(slash==null){
            var child=new GameObject("Melee slash");
            child.transform.SetParent(attackBox.transform,false);
            slash=child.AddComponent<SpriteRenderer>();
            slash.sharedMaterial=rebarMaterial!=null?rebarMaterial:visual.sharedMaterial;
            slash.sortingLayerID=visual.sortingLayerID;
            slash.sortingOrder=visual.sortingOrder+1;
        }
        slash.sprite=meleeSlashSprite;
        slash.flipX=side>0;
        Vector2 native=meleeSlashSprite.rect.size/meleeSlashSprite.pixelsPerUnit;
        slash.transform.localScale=new Vector3(width/native.x,size.y/native.y,1);
        slash.transform.localPosition=center;
        slash.enabled=true;
    }
    private void OnEnable()
    {
        if(CurrentStage==Stage.RushPrepare || CurrentStage==Stage.RushAim)ShowRushLine();
        if (health != null) health.Died += OnPlayerDied;
        if (healthHud != null) healthHud.SetActive(encounterCombat);
    }

    private void OnPlayerDied()
    {
        if (CurrentStage == Stage.Dead || CurrentStage == Stage.PlayerDefeated) return;
        CurrentStage = Stage.PlayerDefeated;
        HideRushLine();
        ClearPatternEffects();
        CleanupFinalPatterns();
        ReleasePlayer();
        CloseAttack();
        RestorePose();
        Pose(idle);
    }

    private void OnDisable()
    {
        ClearPatternEffects();
        HideRushLine();
        if (health != null) health.Died -= OnPlayerDied;
        CleanupFinalPatterns();
        ReleasePlayer();
        CloseAttack();
        if (healthHud != null) healthHud.SetActive(false);
    }
    private void OnDrawGizmosSelected(){if(attackBox!=null){Gizmos.color=Color.red;Gizmos.matrix=attackBox.transform.localToWorldMatrix;Gizmos.DrawWireCube(attackBox.offset,attackBox.size);}}
}





