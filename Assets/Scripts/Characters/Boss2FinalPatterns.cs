using System.Collections.Generic;
using UnityEngine;

public partial class Boss2Combat
{
    [Header("Phase 2 — Whirlwind")]
    [SerializeField] private Sprite whirlwindSprite;
    [SerializeField, Min(.01f)] private float whirlwindPrepareTime=1, whirlwindDuration=3, whirlwindRecoveryTime=1;
    [SerializeField, Min(0)] private float whirlwindMoveSpeed=1.5f, whirlwindPullSpeed=1.2f, whirlwindDamage=15;
    [SerializeField, Min(.01f)] private float whirlwindHitInterval=.5f;
    [SerializeField] private Vector2 whirlwindCenter=new Vector2(0,1.3f);
    [SerializeField, Min(.01f)] private float whirlwindRadius=3, whirlwindPullRadius=5;
    [SerializeField, Min(0), Tooltip("회전 속도 (도/초)")] private float whirlwindRotationSpeed=720;
    [SerializeField, Range(.01f,1)] private float whirlwindMinWidth=.12f;
    [Header("Phase 2 — Rebar throw")]
    [SerializeField] private Sprite rebarSprite;
    [SerializeField] private Material rebarMaterial;
    [SerializeField, Min(.01f)] private float rebarClimbTime=.3f, rebarEquipTime=.3f, rebarThrowInterval=.52f;
    [SerializeField, Min(1)] private int rebarThrowCount=5;
    [Tooltip("World units per second. 40 travels 8 tiles in 0.2 seconds.")]
    [SerializeField, Min(.01f)] private float rebarSpeed=40, rebarLifetime=8;
    [SerializeField, Min(0)] private float rebarDamage=15;
    [SerializeField] private Vector2 rebarArtSize=new Vector2(.4f,4);
    [SerializeField] private Vector2 rebarSpawnOffset=new Vector2(1,1.2f);
    [Tooltip("Projectile-local box. Local +Y points along the thrown rebar.")]
    [SerializeField] private Rect rebarHitbox=new Rect(-.2f,-2,.4f,4);
    private float nextWhirlwindHit;
    private int rebarShots;
    private SpriteRenderer heldRebar;
    private Vector2 climbStart, climbTarget;
    private readonly List<Boss2RebarProjectile> thrownRebars=new List<Boss2RebarProjectile>();

    private void BeginWhirlwind()
    {
        lastPattern=6;hanging=false;timer=0;nextWhirlwindHit=0;
        CloseAttack();RestorePose();FacePlayer();Pose(leapReady);
        CurrentStage=Stage.WhirlwindPrepare;
    }
    private void BeginRebarThrow()
    {
        lastPattern=7;timer=0;rebarShots=0;CloseAttack();RestorePose();FacePlayer();
        selectedRail=VisibleStandingRail();
        climbStart=rb.position;climbTarget=new Vector2(rb.position.x,selectedRail);
        Pose(idle);CurrentStage=Stage.RebarClimb;
    }
    private float VisibleStandingRail()
    {
        if(railHeights.Length==0)return selectedRail;
        var cam=Camera.main;
        float top=cam!=null && cam.orthographic?cam.transform.position.y+cam.orthographicSize-.25f:float.PositiveInfinity;
        float height=Mathf.Max(idle==null?0:idle.bounds.max.y*ScaleForSprite(idle).y,rebarSpawnOffset.y+rebarArtSize.y*.5f);
        float best=railHeights[0],distance=float.PositiveInfinity;
        foreach(float rail in railHeights){if(rail+height>top)continue;float d=Mathf.Abs(rail-selectedRail);if(d<distance){best=rail;distance=d;}}
        return best;
    }
    private bool TickFinalPatterns(float dt)
    {
        if(CurrentStage<Stage.WhirlwindPrepare || CurrentStage>Stage.RebarVolley)return false;
        timer+=dt;
        switch(CurrentStage){
        case Stage.WhirlwindPrepare:
            if(timer>=whirlwindPrepareTime){timer=0;CurrentStage=Stage.WhirlwindActive;}
            break;
        case Stage.WhirlwindActive:
            float dx=playerBody.bounds.center.x-rb.position.x;
            Move(new Vector2(rb.position.x+Mathf.Sign(dx)*Mathf.Min(Mathf.Abs(dx),whirlwindMoveSpeed*dt),groundY));
            SetWhirlwindPose();
            Vector2 center=(Vector2)transform.position+whirlwindCenter;
            float distance=((Vector2)playerBody.ClosestPoint(center)-center).magnitude;
            if(distance<=whirlwindPullRadius){
                if(playerRb!=null && playerRb.bodyType==RigidbodyType2D.Dynamic)
                    playerRb.linearVelocity+=Vector2.right*Mathf.Sign(center.x-playerBody.bounds.center.x)*whirlwindPullSpeed;
            }
            if(distance<=whirlwindRadius && timer>=nextWhirlwindHit){
                health.TryTakeDamage(new AttackHit(whirlwindDamage,playerBody.bounds.center,Vector2.right*Mathf.Sign(dx),0,AttackHitSource.Boss));
                nextWhirlwindHit=timer+whirlwindHitInterval;
            }
            if(timer>=whirlwindDuration){timer=0;CurrentStage=Stage.WhirlwindRecovery;RestorePose();Pose(idle);}
            break;
        case Stage.WhirlwindRecovery:
            if(timer>=whirlwindRecoveryTime)Finish();break;
        case Stage.RebarClimb:
            float t=Mathf.Clamp01(timer/Mathf.Max(.01f,rebarClimbTime));Move(Vector2.Lerp(climbStart,climbTarget,t));
            if(t>=1){SteelContact(climbTarget);timer=0;CurrentStage=Stage.RebarEquip;ShowHeldRebar();}break;
        case Stage.RebarEquip:
            ShowHeldRebar();if(timer>=rebarEquipTime){timer=0;CurrentStage=Stage.RebarVolley;FireRebar();}break;
        case Stage.RebarVolley:
            if(rebarShots>=Mathf.Max(1,rebarThrowCount)){
                HideHeldRebar();patternsSinceTransition++;StartTransition(true,true);rushesLeft=0;break;
            }
            ShowHeldRebar();if(timer>=rebarThrowInterval){timer=0;FireRebar();}break;
        }
        return true;
    }
    private void SetWhirlwindPose()
    {
        Pose(whirlwindSprite);
        float projection=Mathf.Cos(timer*whirlwindRotationSpeed*Mathf.Deg2Rad);
        visual.flipX=(facing>0) ^ (projection<0);
        Vector3 scale=visual.transform.localScale;
        scale.x*=Mathf.Max(whirlwindMinWidth,Mathf.Abs(projection));
        visual.transform.localScale=scale;
        visual.transform.localRotation=Quaternion.identity;
        // Turn's pivot is at the feet. Only center the projected width on the attack.
        float centerX=visual.sprite.bounds.center.x*scale.x*(visual.flipX?-1:1);
        visual.transform.localPosition=new Vector3(whirlwindCenter.x-centerX,0,0);
    }
    private Vector2 RebarOrigin()=>rb.position+new Vector2(facing*rebarSpawnOffset.x,rebarSpawnOffset.y);
    private void ShowHeldRebar()
    {
        if(rebarSprite==null)return;
        if (heldRebar == null)
        {
            var go = new GameObject("Held rebar");
            go.transform.SetParent(transform);
            heldRebar = go.AddComponent<SpriteRenderer>();
            heldRebar.sprite = rebarSprite;
            heldRebar.sharedMaterial = rebarMaterial != null ? rebarMaterial : visual.sharedMaterial;
            heldRebar.sortingLayerID = visual.sortingLayerID;
            heldRebar.sortingOrder = visual.sortingOrder + 1;
        }
        heldRebar.enabled=true;
        heldRebar.transform.localScale=new Vector3(rebarArtSize.x/rebarSprite.bounds.size.x,rebarArtSize.y/rebarSprite.bounds.size.y,1);
        heldRebar.transform.position=(Vector3)RebarOrigin()-Vector3.Scale(rebarSprite.bounds.center,heldRebar.transform.localScale);
    }
    private void HideHeldRebar(){if(heldRebar!=null)heldRebar.enabled=false;}
    private void FireRebar()
    {
        FacePlayer();Vector2 origin=RebarOrigin();
        Vector2 target=playerBody.bounds.center;target.y=Mathf.Min(target.y,origin.y-.1f);
        SteelContact(origin);
        var go=new GameObject("Boss2 thrown rebar");go.transform.position=origin;
        var projectile=go.AddComponent<Boss2RebarProjectile>();
        var material = rebarMaterial != null ? rebarMaterial : visual.sharedMaterial;
        projectile.Initialize(rebarSprite, material, rebarArtSize, rebarHitbox, (target - origin).normalized,
            rebarSpeed, rebarDamage, rebarLifetime, playerBody, health, transform);
        thrownRebars.RemoveAll(p=>p==null);thrownRebars.Add(projectile);rebarShots++;HideHeldRebar();
    }
    private void CleanupFinalPatterns()
    {
        HideHeldRebar();
        foreach(var projectile in thrownRebars)
        {
            if (projectile == null) continue;
            projectile.gameObject.SetActive(false);
            Destroy(projectile.gameObject);
        }
        thrownRebars.Clear();
    }
}



