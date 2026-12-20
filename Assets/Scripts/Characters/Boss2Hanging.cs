using UnityEngine;

public partial class Boss2Combat
{
    [Header("Hanging rails (world Y)")]
    [SerializeField] private float[] railHeights = { 5.5f, 8.5f };
    [SerializeField] private Sprite[] hangFrames = new Sprite[4];
    [SerializeField] private Sprite rushSprite;

    [Tooltip("Normalized point on the rush sprite that follows the aim line and meets the floor.")]
    [SerializeField] private Vector2 rushContactPoint = new Vector2(.13f,.42f);
    [SerializeField, Min(.01f)] private float transitionTime = .5f, phase2TransitionTime = .4f;
    [SerializeField, Min(.01f)] private float hangStepTime = .5f, phase2HangStepTime = .4f;
    [SerializeField, Min(0)] private float hangStepDistance = 2;
    [SerializeField, Min(1)] private int minimumHangSteps = 3, maximumHangSteps = 5;
    [Header("Shared boss art scale (based on hanging pose)")]
    [UnityEngine.Serialization.FormerlySerializedAs("hangingArtScale")]
    [SerializeField, Min(.01f)] private float bossArtScale = .65f;
    private Vector3 SharedVisualScale => originalVisualScale * bossArtScale;
    [Header("Straight rush")]
    [SerializeField, Min(.01f)] private float rushBraceTime = 1f, phase2RushBraceTime = .75f;
    [SerializeField, Min(.01f)] private float rushTrackingTime=.5f, phase2RushTrackingTime=.375f;
    [SerializeField, Min(.01f)] private float rushLockTime=.5f, phase2RushLockTime=.375f;
    [Tooltip("기본 회전 속도 (도/초). 추적 종료까지 각도를 맞추기 위해 필요하면 가속합니다.")]
    [SerializeField, Min(1)] private float rushRotationSpeed=300;
    [Tooltip("Jump 원본 기준 무릎 위치. 왼쪽 아래 (0,0), 오른쪽 위 (1,1).")]
    [SerializeField] private Vector2 rushKneePivot=new Vector2(.489f,.512f);
    [Tooltip("최상단 철근 중심에서 무릎까지의 높이 차이 (월드 단위)")]
    [SerializeField] private float rushRailOffset;
    [SerializeField, Min(.01f)] private float rushLineWidth=.065f;
    [SerializeField] private Color rushLineColor=new Color(1,.15f,.08f,.9f);
    [SerializeField, Min(.01f)] private float rushTravelTime = .2f, reboundTime = .5f;
    [SerializeField, Min(0)] private float reboundHeight = .7f, reboundDistance = 1, rushDamage = 15;
    [SerializeField, Min(1)] private int minimumRushRepeats = 1, maximumRushRepeats = 3;
    [SerializeField, Min(.01f)] private float returnToViewSpeed = 8;

    [Header("Attack rectangles — face RIGHT; edit with Scene handles")]
    [SerializeField] private Rect[] hitboxes = {
        new Rect(.6f,.65f,3f,1.15f), new Rect(.6f,.65f,3f,1.15f),
        new Rect(.4f,.65f,4.5f,1.15f), new Rect(.25f,0,1.62f,1.8f),
        new Rect(-1,-.0f,2,2.2f)
    };

    private int patternsSinceTransition, stepsLeft, rushesLeft, hangDirection, hangFrameOffset;
    private bool hanging, specialReturn;
    private float selectedRail, stepOrigin, trackingDuration, lockDuration, rushAngle;
    private Vector2 transitionTarget, diveTarget;
    private LineRenderer rushLine;
    private Vector3 originalVisualScale;

    private bool Phase2 => IsPhaseTwo;
    private float TransitionDuration => Phase2 ? phase2TransitionTime : transitionTime;
    private float StepDuration => Phase2 ? phase2HangStepTime : hangStepTime;

    private bool TryTransition()
    {
        if(patternsSinceTransition < 3 || Random.value >= (patternsSinceTransition-2f)/(patternsSinceTransition-1f))return false;
        StartTransition(!hanging, false);
        return true;
    }

    private void StartTransition(bool toRail, bool returning)
    {
        CloseAttack();  timer=0; moveStart=rb.position;
        hanging=toRail; specialReturn=returning;
        if(originalVisualScale==Vector3.zero)originalVisualScale=referenceVisualScale;
        RestorePose();
        if(toRail){
            if(!returning)selectedRail=railHeights.Length==0?8.5f:railHeights[Random.Range(0,railHeights.Length)];
            SetHangPose(0);
            transitionTarget=new Vector2(ClampX(rb.position.x),selectedRail-visual.sprite.bounds.max.y*visual.transform.localScale.y);
            transitionTarget.y=Mathf.Max(groundY,transitionTarget.y);
        }else{RestorePose();Pose(jump);transitionTarget=new Vector2(rb.position.x,groundY);}
        CurrentStage=Stage.Transition;
    }

    private void BeginHangingMove()
    {
        timer=0; stepsLeft=Random.Range(minimumHangSteps,Mathf.Max(minimumHangSteps,maximumHangSteps)+1);
        hangDirection=Random.value<.5f?-1:1; stepOrigin=rb.position.x;
        hangFrameOffset=Random.Range(0,2)*2;
        CurrentStage=Stage.HangingMove;SetHangPose(0);
    }

    private bool TickHanging(float dt)
    {
        if(CurrentStage != Stage.RushBrace &&
            (CurrentStage<Stage.Transition || CurrentStage>Stage.ReturnToView))return false;
        timer+=dt;
        switch(CurrentStage){
        case Stage.Transition:
            float t=Mathf.Clamp01(timer/Mathf.Max(.01f,TransitionDuration));
            Move(Vector2.Lerp(moveStart,transitionTarget,t));
            if(t>=1){
                if(hanging) SteelContact(new Vector2(transitionTarget.x, selectedRail));
                else GroundImpact(transitionTarget, .65f);
                if(!specialReturn){patternsSinceTransition=0;lastPattern=2;}
                if(hanging){if(specialReturn && rushesLeft>0)BeginRush();else BeginHangingMove();}
                else{RestorePose();Pose(idle);CurrentStage=Stage.Waiting;timer=PatternInterval;}
            }break;
        case Stage.HangingMove:
            float step=Mathf.Clamp01(timer/Mathf.Max(.01f,StepDuration));
            float x=stepOrigin+hangDirection*hangStepDistance*step;
            float edge=ClampX(x);Move(new Vector2(edge,rb.position.y));
            SetHangPose(Mathf.Min(3,Mathf.FloorToInt(step*4)));
            if(step>=1 || !Mathf.Approximately(x,edge)){
                SteelContact(new Vector2(edge + hangDirection * .58f, selectedRail));
                if(!Mathf.Approximately(x,edge))hangDirection=-hangDirection;
                timer=0;stepOrigin=edge;
                hangFrameOffset=Random.Range(0,2)*2;
                if(--stepsLeft<=0){
                    if(TryTransition())break;
                    SelectHangingPattern();
                }
            }break;
        case Stage.RushBrace:
            if(timer >= (Phase2 ? phase2RushBraceTime : rushBraceTime))
            {
                timer = 0f;
                CurrentStage = Stage.RushPrepare;
                TrackRush(0f);
            }
            break;
        case Stage.RushPrepare:
            TrackRush(dt);
            if(timer>=trackingDuration){
                timer-=trackingDuration;
                CurrentStage=Stage.RushAim;
                ShowRushLine();
            }break;
        case Stage.RushAim:
            if(timer>=lockDuration){
                RestorePose();
                rb.position=moveStart;
                Pose(rushSprite);SetRushPose();
                timer=0;hitThisStrike=false;CurrentStage=Stage.RushDive;
            }break;
        case Stage.RushDive:
            Vector2 next=Vector2.Lerp(moveStart,diveTarget,Mathf.Clamp01(timer/Mathf.Max(.01f,rushTravelTime)));
            // Sweep first. A long kinematic dive can exceed MovePosition's per-step speed limit.
            AttackShape(4,rushDamage,next-rb.position);
            if(CurrentStage!=Stage.RushDive)break;
            rb.position=next;
            if(timer>=rushTravelTime){GroundImpact(diveTarget,1f);CloseAttack();timer=0;moveStart=diveTarget;CurrentStage=Stage.RushRebound;RestorePose();Pose(jump);}
            break;
        case Stage.RushRebound:
            float r=Mathf.Clamp01(timer/Mathf.Max(.01f,reboundTime));
            Move(new Vector2(ClampX(moveStart.x-facing*reboundDistance*r),groundY+4*reboundHeight*r*(1-r)));
            if(r>=1){patternsSinceTransition++;rushesLeft--;timer=0;CurrentStage=Stage.ReturnToView;Pose(idle);}
            break;
        case Stage.ReturnToView:
            float targetX=rb.position.x;
            var cam=Camera.main;
            if(cam!=null && cam.orthographic){float half=cam.orthographicSize*cam.aspect;float margin=body.bounds.extents.x+.5f;
                targetX=Mathf.Clamp(targetX,cam.transform.position.x-half+margin,cam.transform.position.x+half-margin);}
            targetX=ClampX(targetX);
            Move(new Vector2(Mathf.MoveTowards(rb.position.x,targetX,returnToViewSpeed*dt),groundY));
            if(Mathf.Abs(rb.position.x-targetX)<.05f)StartTransition(true,true);
            break;
        }
        return true;
    }

    private void BeginRush()
    {
        lastPattern=3;
        timer=rushAngle=0;
        trackingDuration=Phase2?phase2RushTrackingTime:rushTrackingTime;
        lockDuration=Phase2?phase2RushLockTime:rushLockTime;
        selectedRail=railHeights.Length==0?8.5f:Mathf.Max(railHeights);
        moveStart=new Vector2(ClampX(rb.position.x),selectedRail+rushRailOffset);
        // Center the hurtbox on the knee while aiming. The dive uses the leading claw instead.
        rb.position=moveStart-body.offset;
        // Replace any last hanging step queued for this same physics tick.
        rb.MovePosition(rb.position);
        RestorePose();
        Pose(jump);
        CurrentStage=Stage.RushBrace;
        SteelContact(moveStart);
        TrackRush(0);
    }
    private void SetHangPose(int frame)
    {
        if(originalVisualScale==Vector3.zero)originalVisualScale=referenceVisualScale;
        if (CurrentStage == Stage.HangingMove)
        {
            frame = (frame + hangFrameOffset) % 4;
            visual.flipX = hangDirection > 0;
        }
        Pose(At(hangFrames,frame));
        // Keep the gripping hand height on the rail despite differing sprite pivots.
        if(CurrentStage==Stage.HangingMove)visual.transform.localPosition=new Vector3(0,selectedRail-rb.position.y-visual.sprite.bounds.max.y*visual.transform.localScale.y,0);
    }
    private void RestorePose()
    {
        HideRushLine();
        visual.flipX=facing>0;
        visual.transform.localScale=ScaleForSprite(visual.sprite);
        visual.transform.localPosition=Vector3.zero;
        visual.transform.localRotation=Quaternion.identity;
        visual.color=Color.white;
    }
    private void SetRushPose()
    {
        Vector2 dir=diveTarget-moveStart;
        visual.transform.localScale=ScaleForSprite(visual.sprite);
        float angle=Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg-(facing>0?0:180);
        visual.transform.localRotation=Quaternion.Euler(0,0,angle);
        Vector2 contact=(Vector2.Scale(visual.sprite.rect.size,rushContactPoint)-visual.sprite.pivot)/visual.sprite.pixelsPerUnit;
        if(facing>0)contact.x=-contact.x;
        visual.transform.localPosition=-(visual.transform.localRotation*Vector3.Scale(contact,visual.transform.localScale));
    }
    private void TrackRush(float dt)
    {
        Bounds target=playerBody.bounds;
        float dx=target.center.x-moveStart.x;
        facing=dx>0?1:-1;
        visual.flipX=facing>0;
        float drop=moveStart.y-groundY;
        diveTarget=new Vector2(ClampX(moveStart.x+dx*drop/Mathf.Max(.1f,moveStart.y-target.min.y)),groundY);

        // Solve in the original left-facing frame. Mirror both knee and angle for rightward dives.
        // Jump.png (1024 square, top-left coordinates): foot (655,845), raised claw (310,210).
        Vector2 footToClaw=new Vector2(-345,635);
        Vector2 direction=new Vector2(-Mathf.Abs(diveTarget.x-moveStart.x),-drop);
        float desired=Vector2.SignedAngle(footToClaw,direction);
        float fraction=dt/Mathf.Max(dt,trackingDuration-timer+dt);
        float step=Mathf.Max(rushRotationSpeed*dt,Mathf.Abs(desired-rushAngle)*fraction);
        rushAngle=Mathf.MoveTowards(rushAngle,desired,step);
        Vector2 knee=(Vector2.Scale(jump.rect.size,rushKneePivot)-jump.pivot)/jump.pixelsPerUnit;
        if(visual.flipX)knee.x=-knee.x;
        Transform art=visual.transform;
        art.localRotation=Quaternion.Euler(0,0,-facing*rushAngle);
        art.localPosition=(Vector3)body.offset-art.localRotation*Vector3.Scale(knee,art.localScale);
        if (CurrentStage == Stage.RushPrepare) ShowRushLine();
    }

    private void ShowRushLine()
    {
        if(rushLine==null){
            var lineObject=new GameObject("Rush trajectory");
            lineObject.transform.SetParent(transform,false);
            rushLine=lineObject.AddComponent<LineRenderer>();
            rushLine.sharedMaterial=rebarMaterial!=null?rebarMaterial:visual.sharedMaterial;
            rushLine.sortingLayerID=visual.sortingLayerID;
            rushLine.sortingOrder=visual.sortingOrder-1;
            rushLine.useWorldSpace=true;
            rushLine.positionCount=2;
        }
        rushLine.enabled=true;
        bool locked = CurrentStage == Stage.RushAim;
        rushLine.startWidth=rushLine.endWidth=rushLineWidth * (locked ? 1.6f : 1f);
        rushLine.startColor=rushLine.endColor=locked ? Color.Lerp(rushLineColor, Color.white, .3f) : rushLineColor;
        rushLine.SetPosition(0,moveStart);
        rushLine.SetPosition(1,diveTarget);
    }

    private void HideRushLine(){if(rushLine!=null)rushLine.enabled=false;}


    private void AttackShape(int index,float damage,Vector2 sweep=default)
    {
        if(attackBox==null || index>=hitboxes.Length)return;
        Rect shape=hitboxes[index];
        attackBox.size=new Vector2(Mathf.Max(.01f,shape.width),Mathf.Max(.01f,shape.height));
        attackBox.offset=new Vector2(shape.center.x*facing,shape.center.y);attackBox.enabled=true;
        if(index>=0 && index<=3)ShowMeleeSlash(index);
        Physics2D.SyncTransforms();
        bool overlap=attackBox.Distance(playerBody).isOverlapped;
        if(!overlap && sweep.sqrMagnitude>0){
            foreach(var hit in Physics2D.BoxCastAll(attackBox.bounds.center,attackBox.bounds.size,0,sweep.normalized,sweep.magnitude))
                if(hit.collider==playerBody){overlap=true;break;}
        }
        if(overlap && !hitThisStrike){hitThisStrike=true;health.TryTakeDamage(new AttackHit(damage,playerBody.bounds.center,Vector2.right*facing,combo+1,AttackHitSource.Boss));}
    }
}



