using System.Collections.Generic;
using UnityEngine;

public partial class Boss2Combat
{
    [Header("Structure positions (world X)")]
    [SerializeField] private float[] columnPositions = { -13,-10,-7,-4,-1,2,5,8,11,13 };
    [Header("Column kick")]
    [SerializeField] private Sprite kickSprite, hurricaneSprite;
    [SerializeField, Min(.01f)] private float kickApproachSpeed=18, kickPrepareTime=.3f, kickSpinTime=.5f, kickLandTime=.2f;
    [SerializeField, Min(0)] private float kickDamage=15, kickLandingHeight=.35f;
    [SerializeField] private Rect kickHitbox=new Rect(.5f,0,3.5f,2);
    [SerializeField] private Rect phase2KickHitbox=new Rect(-4,0,8,2);
    [Header("Hurricane")]
    [SerializeField] private Sprite[] hurricaneSpinFrames;
    [SerializeField, Min(.01f)] private float hurricanePrepareTime=.8f, phase2HurricanePrepareTime=.7f;
    [SerializeField, Min(.01f)] private float hurricaneTravelTime=.5f, hurricaneDownTravelTime=.2f;
    [SerializeField, Range(.05f,1)] private float phase2HurricaneTravelMultiplier=.2f;
    [SerializeField, Min(.01f)] private float hurricaneOpenTime=.7f, phase2HurricaneOpenTime=.6f;
    [SerializeField, Min(.01f)] private float hurricaneSpinTime=.7f, hurricaneGrabTime=1;
    [SerializeField, Min(0), Tooltip("회전 속도 (도/초)")] private float hurricaneRotationSpeed=720;
    [SerializeField, Range(0f, 75f), Tooltip("허리케인 바람 궤적의 대각선 기울기 (도)")]
    private float hurricaneWindTilt = 45f;
    [SerializeField] private Vector2 hurricaneCenter=Vector2.zero;
    [SerializeField, Min(.01f)] private float hurricaneRadius=3;
    [SerializeField, Min(0)] private float hurricaneDamage=15, hurricaneLandingJump=1.5f;
    [SerializeField, Min(.01f)] private float hurricaneLandingTime=.7f;
    [SerializeField] private Vector2 hurricaneHeightRange=new Vector2(3,6);
    [SerializeField, Min(.01f)] private float throwTime=.35f;
    [SerializeField, Min(0)] private float throwDistance=4, throwDamage=20;

    private bool enhancedPattern;
    private Vector2 structureTarget, throwStart, throwTarget;
    private float travelDuration;
    private float HurricaneOpenDuration => enhancedPattern ? phase2HurricaneOpenTime : hurricaneOpenTime;
    private Quaternion HurricaneWindPlane =>
        Quaternion.AngleAxis(hurricaneWindTilt, Vector3.forward) *
        Quaternion.AngleAxis(hurricaneWindTilt, Vector3.right);

    private Rigidbody2D capturedBody;
    private RigidbodyType2D capturedBodyType;
    private float capturedGravity;
    private readonly List<Behaviour> suspendedControls=new List<Behaviour>();

    private void SelectGroundPattern()
    {
        var options=new List<int>(4);
        int rangePattern=Gap<=meleeDistance?0:1;
        if(lastPattern!=rangePattern)options.Add(rangePattern);
        if(lastPattern!=4)options.Add(4);
        if(lastPattern!=5)options.Add(5);
        if(Phase2 && lastPattern!=6)options.Add(6);
        StartSelected(options[Random.Range(0,options.Count)]);
    }
    private void SelectHangingPattern()
    {
        var options=new List<int>(4);
        if(lastPattern!=3)options.Add(3);
        if(lastPattern!=5)options.Add(5);
        if(Phase2 && lastPattern!=7)options.Add(7);
        if(lastPattern!=DropSlamPattern)options.Add(DropSlamPattern);
        StartSelected(options[Random.Range(0,options.Count)]);
    }
    private void StartSelected(int pattern)
    {
        if(pattern==DropSlamPattern){BeginDropSlam();return;}
        if(pattern<2){Begin(pattern);return;}
        if(pattern==3){rushesLeft=Random.Range(minimumRushRepeats,Mathf.Max(minimumRushRepeats,maximumRushRepeats)+1);BeginRush();return;}
        if(pattern==4)BeginKick();else if(pattern==5)BeginHurricane();else if(pattern==6)BeginWhirlwind();else if(pattern==7)BeginRebarThrow();
    }
    private float NearestColumn(float x)
    {
        float best=0, distance=float.PositiveInfinity;
        foreach(float column in columnPositions){if(!Mathf.Approximately(ClampX(column),column))continue;float d=Mathf.Abs(column-x);if(d<distance){best=column;distance=d;}}
        return ClampX(best);
    }
    private void BeginKick()
    {
        lastPattern=4;enhancedPattern=Phase2;hanging=false;CloseAttack();RestorePose();
        structureTarget=new Vector2(NearestColumn(player.transform.position.x),groundY);
        facing=player.transform.position.x<structureTarget.x?-1:1;visual.flipX=facing>0;
        timer=0;hitThisStrike=false;CurrentStage=Stage.KickApproach;Pose(jump);
    }
    private void BeginHurricane()
    {
        lastPattern=5;enhancedPattern=Phase2;CloseAttack();RestorePose();FacePlayer();
        Vector2 playerPoint=playerBody.bounds.center;
        float min=Mathf.Min(hurricaneHeightRange.x,hurricaneHeightRange.y),max=Mathf.Max(hurricaneHeightRange.x,hurricaneHeightRange.y);
        structureTarget=new Vector2(NearestColumn(playerPoint.x),Mathf.Clamp(playerPoint.y,min,max));
        foreach(float rail in railHeights){if(rail<min || rail>max)continue;
            Vector2 candidate=new Vector2(ClampX(playerPoint.x),rail);
            if((candidate-playerPoint).sqrMagnitude<(structureTarget-playerPoint).sqrMagnitude)structureTarget=candidate;
        }
        moveStart=rb.position;travelDuration=moveStart.y<structureTarget.y?hurricaneTravelTime:hurricaneDownTravelTime;
        if(enhancedPattern)travelDuration*=phase2HurricaneTravelMultiplier;
        timer=0;hitThisStrike=false;CurrentStage=Stage.HurricanePrepare;Pose(leapReady);
    }
    private bool TickStructurePatterns(float dt)
    {
        if(CurrentStage<Stage.KickApproach || CurrentStage>Stage.HurricaneLand)return false;
        timer+=dt;
        switch(CurrentStage){
        case Stage.KickApproach:
            Move(Vector2.MoveTowards(rb.position,structureTarget,kickApproachSpeed*dt));
            if(Vector2.Distance(rb.position,structureTarget)<.04f){SteelContact(structureTarget+Vector2.up*1.4f);timer=0;CurrentStage=Stage.KickPrepare;SetKickPose(0);}
            break;
        case Stage.KickPrepare:
            if(timer>=kickPrepareTime){timer=0;CurrentStage=Stage.KickSpin;}
            break;
        case Stage.KickSpin:
            float k=Mathf.Clamp01(timer/Mathf.Max(.01f,kickSpinTime));
            SetKickPose(k);
            Rect hit=enhancedPattern?phase2KickHitbox:kickHitbox;
            DamageRectangle(hit,kickDamage);
            if(k>=1){CloseAttack();RestorePose();timer=0;CurrentStage=Stage.KickLand;Pose(jump);}
            break;
        case Stage.KickLand:
            float land=Mathf.Clamp01(timer/Mathf.Max(.01f,kickLandTime));
            Move(new Vector2(structureTarget.x,groundY+kickLandingHeight*4*land*(1-land)));
            if(land>=1){GroundImpact(structureTarget,.58f);FinishStructure();}break;
        case Stage.HurricanePrepare:
            if(timer>=(enhancedPattern?phase2HurricanePrepareTime:hurricanePrepareTime)){timer=0;CurrentStage=Stage.HurricaneTravel;Pose(jump);}
            break;
        case Stage.HurricaneTravel:
            float t=Mathf.Clamp01(timer/Mathf.Max(.01f,travelDuration));
            Vector2 p=Vector2.Lerp(moveStart,structureTarget,t);
            if(moveStart.y<structureTarget.y)p.y=Mathf.Lerp(moveStart.y,structureTarget.y,1-(1-t)*(1-t));
            Move(p);
            if(t>=1){SteelContact(structureTarget);timer=0;CurrentStage=Stage.HurricaneOpen;ShowHurricaneOpeningPose();}
            break;
        case Stage.HurricaneOpen:
            if(timer>=HurricaneOpenDuration){timer=0;CurrentStage=Stage.HurricaneSpin;hitThisStrike=false;}
            break;
        case Stage.HurricaneSpin:
            SampleHurricaneSpin(timer * hurricaneRotationSpeed / 360f);
            if(!hitThisStrike && CircleTouchesPlayer()){
                if(enhancedPattern){if(!health.IsInvulnerable)GrabAndThrow();}
                else{hitThisStrike=true;health.TryTakeDamage(new AttackHit(hurricaneDamage,playerBody.bounds.center,Vector2.right*facing,0,AttackHitSource.Boss));}
            }
            if(CurrentStage==Stage.HurricaneSpin && timer>=(enhancedPattern?hurricaneGrabTime:hurricaneSpinTime))BeginHurricaneLanding();
            break;
        case Stage.HurricaneThrow:
            float f=Mathf.Clamp01(timer/Mathf.Max(.01f,throwTime));
            if(capturedBody==null){BeginHurricaneLanding();break;}
            capturedBody.MovePosition(Vector2.Lerp(throwStart,throwTarget,f));
            if(f>=1){
                capturedBody.position=throwTarget;ReleasePlayer();
                GroundImpact(new Vector2(throwTarget.x,groundY),.86f);
                health.TryTakeDamage(new AttackHit(throwDamage,playerBody.bounds.center,Vector2.right*facing,0,AttackHitSource.Boss));
                patternsSinceTransition++;RestorePose();
                // The follow-up is a distinct rush pattern, so the next random rush is excluded.
                rushesLeft=1;BeginRush();
            }break;
        case Stage.HurricaneLand:
            float a=Mathf.Clamp01(timer/Mathf.Max(.01f,hurricaneLandingTime));
            float upFraction=Mathf.Clamp01(a/.35f);
            float y=a<.35f?moveStart.y+hurricaneLandingJump*(1-(1-upFraction)*(1-upFraction)):
                Mathf.Lerp(moveStart.y+hurricaneLandingJump,groundY,Mathf.Pow((a-.35f)/.65f,2));
            Move(new Vector2(moveStart.x,y));if(a>=1){GroundImpact(new Vector2(moveStart.x,groundY),.68f);FinishStructure();}break;
        }
        return true;
    }
    private void DamageRectangle(Rect rect,float damage)
    {
        attackBox.size=rect.size;attackBox.offset=new Vector2(rect.center.x*facing,rect.center.y);attackBox.enabled=true;
        Physics2D.SyncTransforms();
        if(!hitThisStrike && attackBox.Distance(playerBody).isOverlapped){hitThisStrike=true;health.TryTakeDamage(new AttackHit(damage,playerBody.bounds.center,Vector2.right*facing,0,AttackHitSource.Boss));}
    }
    private void SetKickPose(float progress)
    {
        Pose(kickSprite);
        float rotation=Mathf.Cos(progress*Mathf.PI*2*(enhancedPattern?2:1));
        visual.flipX=(facing>0) ^ (rotation<0);
    }
    private bool CircleTouchesPlayer(){Vector2 center=(Vector2)transform.position+hurricaneCenter;return ((Vector2)playerBody.ClosestPoint(center)-center).sqrMagnitude<=hurricaneRadius*hurricaneRadius;}
    private void ShowHurricaneOpeningPose()
    {
        Pose(hurricaneSprite);
        visual.flipX = false;
        SampleHurricaneSpin(0f);
        Vector3 center = Vector3.Scale(visual.sprite.bounds.center, visual.transform.localScale);
        visual.transform.localPosition = (Vector3)hurricaneCenter - center;
    }

    private void SampleHurricaneSpin(float turns)
    {
        if (hurricaneSpinFrames == null || hurricaneSpinFrames.Length == 0) return;

        // 콜라이더와 스프라이트 위치는 고정하고 그려진 각도만 교체한다.
        int frameCount = hurricaneSpinFrames.Length;
        int frame = Mathf.Min(Mathf.FloorToInt(Mathf.Repeat(turns, 1f) * frameCount), frameCount - 1);
        visual.sprite = hurricaneSpinFrames[frame];
    }

    private void GrabAndThrow()
    {
        capturedBody=player.GetComponent<Rigidbody2D>();if(capturedBody==null)return;
        hitThisStrike=true;capturedBodyType=capturedBody.bodyType;capturedGravity=capturedBody.gravityScale;
        foreach(var control in player.GetComponents<MonoBehaviour>())if(control.enabled && (control is PlayerMovement || control is PlayerAttack || control is PlayerChordStrike || control is PlayerGuitarSpin || control is PlayerRockAndRoll)){suspendedControls.Add(control);control.enabled=false;}
        capturedBody.bodyType=RigidbodyType2D.Kinematic;capturedBody.gravityScale=0;capturedBody.linearVelocity=Vector2.zero;
        float rootToFeet=capturedBody.position.y-playerBody.bounds.min.y;
        capturedBody.position=rb.position+hurricaneCenter+Vector2.down*.5f;
        throwStart=capturedBody.position;
        float half=playerBody.bounds.extents.x;
        float x=Mathf.Clamp(rb.position.x+Random.Range(-throwDistance,throwDistance),leftEdge+half+.02f,rightEdge-half-.02f);
        throwTarget=new Vector2(x,groundY+rootToFeet+.02f);
        timer=0;CurrentStage=Stage.HurricaneThrow;
        SteelContact(rb.position+hurricaneCenter);
    }
    private void ReleasePlayer()
    {
        if(capturedBody!=null){capturedBody.bodyType=capturedBodyType;capturedBody.gravityScale=capturedGravity;capturedBody.linearVelocity=Vector2.zero;capturedBody=null;}
        foreach(var control in suspendedControls)if(control!=null)control.enabled=true;
        suspendedControls.Clear();
    }
    private void BeginHurricaneLanding(){ReleasePlayer();RestorePose();Pose(jump);timer=0;moveStart=rb.position;CurrentStage=Stage.HurricaneLand;}
    private void FinishStructure(){hanging=false;RestorePose();Finish();}
}




