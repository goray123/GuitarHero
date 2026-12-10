using UnityEngine;

public partial class Boss2Combat
{
    [Header("Hanging rails (world Y)")]
    [SerializeField] private float[] railHeights = { 5.5f, 8.5f };
    [SerializeField] private Sprite[] hangFrames = new Sprite[4];
    [SerializeField] private Sprite rushSprite;
    [SerializeField] private Material rushChargeMaterial;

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
    [SerializeField, Min(.01f)] private float rushPreparation = 1, phase2RushPreparation = .75f;
    [SerializeField, Min(.01f)] private float rushAimTime = 1, phase2RushAimTime = .75f;
    [SerializeField, Range(0, 1)] private float aimTrackingFraction = .5f;
    [SerializeField, Min(.01f)] private float rushTravelTime = .2f, reboundTime = .5f;
    [SerializeField, Min(0)] private float reboundHeight = .7f, reboundDistance = 1, rushDamage = 15;
    [SerializeField, Min(1)] private int minimumRushRepeats = 1, maximumRushRepeats = 3;
    [SerializeField, Min(.01f)] private float returnToViewSpeed = 8;

    [Header("Attack rectangles — face RIGHT; edit with Scene handles")]
    [SerializeField] private Rect[] hitboxes = {
        new Rect(1.3f,.65f,3,1.15f), new Rect(1.3f,.65f,3,1.15f),
        new Rect(1.3f,.65f,4.5f,1.15f), new Rect(1.3f,.1f,2,1.7f),
        new Rect(-1,-.0f,2,2.2f)
    };

    private int patternsSinceTransition, stepsLeft, rushesLeft, hangDirection;
    private bool hanging, specialReturn;
    private float selectedRail, stepOrigin, lockedAimTime;
    private Vector2 transitionTarget, diveTarget, aimTarget;
    private Vector3 originalVisualScale;

    private Material originalMaterial;
    private MaterialPropertyBlock chargeProperties;
    private bool Phase2 => IsPhaseTwo;
    private float TransitionDuration => Phase2 ? phase2TransitionTime : transitionTime;
    private float StepDuration => Phase2 ? phase2HangStepTime : hangStepTime;
    private float AimDuration => Phase2 ? phase2RushAimTime : rushAimTime;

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
        CurrentStage=Stage.HangingMove;SetHangPose(0);
    }

    private bool TickHanging(float dt)
    {
        if(CurrentStage<Stage.Transition || CurrentStage>Stage.ReturnToView)return false;
        timer+=dt;
        switch(CurrentStage){
        case Stage.Transition:
            float t=Mathf.Clamp01(timer/Mathf.Max(.01f,TransitionDuration));
            Move(Vector2.Lerp(moveStart,transitionTarget,t));
            if(t>=1){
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
                if(!Mathf.Approximately(x,edge))hangDirection=-hangDirection;
                timer=0;stepOrigin=edge;
                if(--stepsLeft<=0){
                    if(TryTransition())break;
                    SelectHangingPattern();
                }
            }break;
        case Stage.RushPrepare:
            if(timer>=(Phase2?phase2RushPreparation:rushPreparation)){
                timer=0;CurrentStage=Stage.RushAim;lockedAimTime=AimDuration;UpdateAimTarget();
            }break;
        case Stage.RushAim:
            if(timer<=lockedAimTime*aimTrackingFraction)UpdateAimTarget();
            
            SetFootCharge(Mathf.Clamp01(timer/lockedAimTime));
            if(timer>=lockedAimTime){
                RestorePose();Pose(rushSprite);moveStart=rb.position;diveTarget=aimTarget;SetRushPose();
                timer=0;hitThisStrike=false;CurrentStage=Stage.RushDive;
            }break;
        case Stage.RushDive:
            Vector2 next=Vector2.Lerp(moveStart,diveTarget,Mathf.Clamp01(timer/Mathf.Max(.01f,rushTravelTime)));
            AttackShape(4,rushDamage,next-rb.position);Move(next);
            if(timer>=rushTravelTime){CloseAttack();timer=0;moveStart=diveTarget;CurrentStage=Stage.RushRebound;RestorePose();Pose(jump);}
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

    private void BeginRush(){lastPattern=3;timer=0;FacePlayer();SetHangPose(0);CurrentStage=Stage.RushPrepare;}
    private void SetHangPose(int frame)
    {
        if(originalVisualScale==Vector3.zero)originalVisualScale=referenceVisualScale;
        Pose(At(hangFrames,frame));
        // Keep the gripping hand height on the rail despite differing sprite pivots.
        if(CurrentStage==Stage.HangingMove)visual.transform.localPosition=new Vector3(0,selectedRail-rb.position.y-visual.sprite.bounds.max.y*visual.transform.localScale.y,0);
    }
    private void RestorePose(){visual.transform.localScale=originalVisualScale==Vector3.zero?visual.transform.localScale:ScaleForSprite(visual.sprite);visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.identity;visual.color=Color.white;if(originalMaterial!=null)visual.sharedMaterial=originalMaterial;visual.SetPropertyBlock(null);}
    private void SetFootCharge(float amount)
    {
        if(rushChargeMaterial==null)return;
        if(originalMaterial==null)originalMaterial=visual.sharedMaterial;
        visual.sharedMaterial=rushChargeMaterial;
        if(chargeProperties==null)chargeProperties=new MaterialPropertyBlock();
        visual.GetPropertyBlock(chargeProperties);chargeProperties.SetFloat("_Charge",amount);visual.SetPropertyBlock(chargeProperties);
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
    private void UpdateAimTarget()
    {
        Vector2 start=rb.position;
        Vector2 target=new Vector2(playerBody.bounds.center.x,playerBody.bounds.min.y);
        Vector2 dir=target-start;
        // Intersect the locked ray with the floor. Clamp to arena edges to avoid crossing walls.
        float distanceY=Mathf.Max(.1f,start.y-groundY);
        float dx=dir.x*distanceY/Mathf.Max(.1f,start.y-target.y);
        aimTarget=new Vector2(ClampX(start.x+dx),groundY);
    }


    private void AttackShape(int index,float damage,Vector2 sweep=default)
    {
        if(attackBox==null || index>=hitboxes.Length)return;
        Rect shape=hitboxes[index];
        attackBox.size=new Vector2(Mathf.Max(.01f,shape.width),Mathf.Max(.01f,shape.height));
        attackBox.offset=new Vector2(shape.center.x*facing,shape.center.y);attackBox.enabled=true;
        Physics2D.SyncTransforms();
        bool overlap=attackBox.Distance(playerBody).isOverlapped;
        if(!overlap && sweep.sqrMagnitude>0){
            foreach(var hit in Physics2D.BoxCastAll(attackBox.bounds.center,attackBox.bounds.size,0,sweep.normalized,sweep.magnitude))
                if(hit.collider==playerBody){overlap=true;break;}
        }
        if(overlap && !hitThisStrike){hitThisStrike=true;health.TryTakeDamage(new AttackHit(damage,playerBody.bounds.center,Vector2.right*facing,combo+1));}
    }
}



