using UnityEngine;

public partial class Boss2Combat
{
    private const int DropSlamPattern = 8;

    [Header("Rail drop slam")]
    [SerializeField, Min(.01f)] private float dropSlamLaunchTime = .75f;
    [SerializeField, Min(.01f)] private float dropSlamFallTime = .25f;
    [SerializeField, Min(.01f)] private float dropSlamRecovery = 2f;
    [SerializeField, Min(.1f)] private float dropSlamRise = 1.7f;
    [SerializeField, Min(.1f)] private float dropSlamWidth = 2.8f;
    [SerializeField, Min(0f)] private float dropSlamDamage = 20f;
    private Vector2 slamApex;

    internal void BeginDropSlam()
    {
        lastPattern = DropSlamPattern;
        timer = 0f;
        moveStart = rb.position;
        slamApex = new Vector2(moveStart.x, Mathf.Max(moveStart.y + dropSlamRise, 7f));
        FacePlayer();
        RestorePose();
        Pose(At(hangFrames, 0));
        CurrentStage = Stage.DropSlamLaunch;
    }

    private bool TickDropSlam(float dt)
    {
        if (CurrentStage < Stage.DropSlamLaunch || CurrentStage > Stage.DropSlamRecovery) return false;

        timer += dt;
        float tracking = Phase2 ? .375f : .5f;
        switch (CurrentStage)
        {
            case Stage.DropSlamLaunch:
                float launch = Mathf.Clamp01(timer / dropSlamLaunchTime);
                if (launch >= .35f) Pose(jump);
                Move(Vector2.Lerp(moveStart, slamApex, Mathf.SmoothStep(0f, 1f, launch)));
                if (launch >= 1f)
                {
                    timer = 0f;
                    Pose(leapReady);
                    CurrentStage = Stage.DropSlamTrack;
                }
                break;
            case Stage.DropSlamTrack:
                slamApex.x = ClampX(playerBody.bounds.center.x);
                rb.position = slamApex;
                if (timer >= tracking)
                {
                    timer = 0f;
                    CurrentStage = Stage.DropSlamLock;
                }
                break;
            case Stage.DropSlamLock:
                if (timer >= tracking)
                {
                    timer = 0f;
                    hitThisStrike = false;
                    hanging = false;
                    Pose(leapAttack);
                    CurrentStage = Stage.DropSlamFall;
                }
                break;
            case Stage.DropSlamFall:
                float fall = Mathf.Clamp01(timer / dropSlamFallTime);
                Vector2 previous = rb.position;
                rb.position = new Vector2(slamApex.x, Mathf.Lerp(slamApex.y, groundY, fall * fall));
                float sweptHeight = previous.y - rb.position.y;
                DamageRectangle(new Rect(-dropSlamWidth * .5f, 0f, dropSlamWidth, sweptHeight + body.size.y),
                    dropSlamDamage);
                if (fall >= 1f)
                {
                    CloseAttack();
                    GroundImpact(rb.position, 1.35f);
                    timer = 0f;
                    CurrentStage = Stage.DropSlamRecovery;
                }
                break;
            case Stage.DropSlamRecovery:
                float unstuck = Mathf.SmoothStep(0f, 1f, (timer - dropSlamRecovery * .5f) / (dropSlamRecovery * .5f));
                visual.transform.localPosition = Vector3.down * (.28f * (1f - unstuck));
                if (timer >= dropSlamRecovery)
                {
                    FinishStructure();
                    patternsSinceTransition = 0;
                }
                break;
        }

        return true;
    }

    private void DrawDropSlamGuide()
    {
        float half = dropSlamWidth * .5f;
        bool tracking = CurrentStage == Stage.DropSlamTrack;
        Color tint = Boss2EffectLines.Alpha(Boss2EffectLines.Danger, tracking ? .47f : .93f);
        PatternEffects.Outline(new Vector2(slamApex.x - half, groundY + .025f),
            new Vector2(slamApex.x + half, slamApex.y), tracking ? .055f : .09f, tint, -2);
        for (int i = 0; i < 4; i++)
        {
            float y = Mathf.Lerp(groundY + .42f, slamApex.y, Mathf.Repeat(i * .25f - timer * 1.2f, 1f));
            var point = new Vector2(slamApex.x, y);
            PatternEffects.Streak(point + new Vector2(-half * .6f, .38f), point, .062f, tint, -1);
            PatternEffects.Streak(point + new Vector2(half * .6f, .38f), point, .062f, tint, -1);
        }
    }
}
