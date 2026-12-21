using UnityEngine;

public partial class Boss2Combat
{
    private static readonly int RushChargeId = Shader.PropertyToID("_Charge");
    private MaterialPropertyBlock rushChargeProperties;
    private Boss2EffectLines patternEffects;
    private float groundImpactStarted = float.NegativeInfinity;
    private float groundImpactSize;
    private Vector2 groundImpactPoint;
    private float steelContactStarted = float.NegativeInfinity;
    private Vector2 steelContactPoint;
    private float phaseSurgeStarted = float.NegativeInfinity;

    private void ClearPatternEffects()
    {
        groundImpactStarted = steelContactStarted = phaseSurgeStarted = float.NegativeInfinity;
        patternEffects?.EndFrame();
        SetRushCharge(0f);
    }
    private Boss2EffectLines PatternEffects => patternEffects ??=
        new Boss2EffectLines(transform, visual, rebarMaterial);

    private void DrawPatternEffects()
    {
        if (visual == null || CurrentStage == Stage.PlayerDefeated) return;

        bool showRange = BossAttackRangeDebug.Visible;
        bool aimingRush = CurrentStage == Stage.RushPrepare || CurrentStage == Stage.RushAim;
        if (showRange && aimingRush) ShowRushLine();
        else HideRushLine();

        if (showRange && attackBox != null && attackBox.enabled)
        {
            Bounds bounds = attackBox.bounds;
            PatternEffects.Outline(bounds.min, bounds.max, .055f, Boss2EffectLines.Danger, 4);
        }

        float charge = CurrentStage == Stage.RushPrepare ? timer / Mathf.Max(.01f, trackingDuration) * .65f :
            CurrentStage == Stage.RushAim ? Mathf.Lerp(.65f, 1f, timer / Mathf.Max(.01f, lockDuration)) : 0f;
        SetRushCharge(charge);
        switch (CurrentStage)
        {
            case Stage.Windup:
            case Stage.LeapWindup:
                DrawClawWindup();
                break;
            case Stage.Leap:
                Vector2 leapPoint = transform.position;
                PatternEffects.Streak(leapPoint + new Vector2(-facing * 1.1f, .53f), leapPoint + Vector2.up * .42f,
                    .08f, Boss2EffectLines.Alpha(Boss2EffectLines.Wind, .5f), -1);
                break;
            case Stage.KickPrepare:
            case Stage.KickSpin:
                DrawKick();
                break;
            case Stage.HurricaneThrow:
                if (capturedBody != null)
                    PatternEffects.Streak(throwStart, capturedBody.position, .13f, Boss2EffectLines.Spark, -1);
                break;
            case Stage.RebarEquip:
            case Stage.RebarVolley:
                if (heldRebar != null && heldRebar.enabled)
                {
                    float duration = CurrentStage == Stage.RebarEquip ? rebarEquipTime : rebarThrowInterval;
                    float lift = Mathf.Clamp01(timer / duration);
                    Vector2 center = RebarOrigin() + Vector2.up * ((lift - .5f) * rebarArtSize.y);
                    PatternEffects.Arc(center, new Vector2(rebarArtSize.x * .7f, .21f), 0f, 5.3f, .075f,
                        Boss2EffectLines.Alpha(Boss2EffectLines.Wind, .82f), 2);
                }
                break;
            case Stage.RushPrepare:
            case Stage.RushAim:
                DrawDiveWindup((diveTarget - moveStart).normalized, charge);
                if (!showRange) break;
                Color floorWarning = Boss2EffectLines.Alpha(Boss2EffectLines.Danger,
                    CurrentStage == Stage.RushAim ? .92f : .42f);
                PatternEffects.Ring(diveTarget + Vector2.up * .08f, new Vector2(1f, .22f), .075f, floorWarning, -1);
                break;
            case Stage.RushDive:
                DrawRushStreaks();
                break;
            case Stage.HurricaneOpen:
            case Stage.HurricaneSpin:
                DrawHurricane();
                break;
            case Stage.WhirlwindPrepare:
            case Stage.WhirlwindActive:
            case Stage.WhirlwindRecovery:
                DrawWhirlwind();
                break;
            case Stage.DropSlamTrack:
            case Stage.DropSlamLock:
                float lockProgress = CurrentStage == Stage.DropSlamLock ? 1f :
                    Mathf.Clamp01(timer / (Phase2 ? .375f : .5f)) * .65f;
                DrawDiveWindup(Vector2.down, lockProgress);
                if (showRange) DrawDropSlamGuide();
                break;
            case Stage.DropSlamFall:
                PatternEffects.Streak(rb.position + Vector2.up * 2.2f, rb.position,
                    .18f, Boss2EffectLines.Wind, -1);
                break;
        }

        DrawSteelContact();
        DrawGroundImpact();
        DrawPhaseSurge();
        patternEffects?.EndFrame();
    }

    private void DrawClawWindup()
    {
        bool leaping = CurrentStage == Stage.LeapWindup;
        int index = leaping ? 3 : combo;
        if (index < 0 || index >= hitboxes.Length) return;
        Rect hit = hitboxes[index];
        Vector2 origin = (Vector2)transform.position + new Vector2(facing * hit.xMin, hit.center.y);
        float progress = Mathf.Clamp01(timer / Mathf.Max(.01f, leaping ? leapWindupTime : WindupDuration));
        Vector2 direction = leaping ? new Vector2(facing, 1f).normalized : new Vector2(facing, index == 2 ? -.14f : .15f);
        Color glint = Boss2EffectLines.Alpha(Boss2EffectLines.Spark, .08f + .87f * progress * progress);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 tip = origin + Vector2.up * (i * .17f) + direction * (.14f + progress * (.31f - .08f * Mathf.Abs(i)));
            PatternEffects.Streak(tip - direction * .29f, tip, .06f, glint, 2);
        }
    }

    private void DrawDiveWindup(Vector2 direction, float charge)
    {
        Vector2 center = visual.bounds.center;
        Vector2 across = Vector2.Perpendicular(direction);
        float phase = Mathf.Repeat(timer * 4f, 1f);
        Color wind = Boss2EffectLines.Alpha(Boss2EffectLines.Wind, .30f + charge * .55f);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 tip = center + direction * (.62f + phase * .45f) + across * (i * (.51f - .19f * phase));
            PatternEffects.Streak(tip - direction * (.48f + charge * .47f), tip, .09f, wind, 1);
        }
    }

    private void DrawKick()
    {
        Rect hit = enhancedPattern ? phase2KickHitbox : kickHitbox;
        Vector2 center = (Vector2)transform.position + new Vector2(hit.center.x * facing, hit.center.y);
        if (CurrentStage == Stage.KickPrepare)
        {
            float readiness = Mathf.Clamp01(timer / kickPrepareTime);
            Vector2 hip = (Vector2)transform.position + Vector2.up * hit.center.y;
            for (int i = 0; i < 2; i++)
            {
                float angle = i * Mathf.PI + readiness * 1.8f;
                Vector2 curl = new Vector2(hit.width * (.16f + .23f * readiness), .24f + .19f * readiness);
                PatternEffects.Arc(Vector2.Lerp(hip, center, readiness), curl, angle, 1.28f, .085f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Wind, .22f + .64f * readiness), 1);
            }
            if (!BossAttackRangeDebug.Visible) return;
            Vector2 half = hit.size * .5f;
            PatternEffects.Outline(center - half, center + half, .055f,
                Boss2EffectLines.Alpha(Boss2EffectLines.Danger, .25f + .45f * readiness), -2);
            return;
        }

        float turn = timer / kickSpinTime * Mathf.PI * (enhancedPattern ? 4f : 2f);
        for (int i = 0; i < 3; i++)
        {
            Vector2 radii = new Vector2(hit.width * (.50f - .075f * i), hit.height * (.48f - .10f * i));
            PatternEffects.Arc(center, radii, turn - 1.2f * i, 1.95f, .15f - .038f * i,
                Boss2EffectLines.Alpha(i == 0 ? Boss2EffectLines.Spark : Boss2EffectLines.Wind, .87f - .17f * i), 2 - i);
        }
    }

    private void DrawPhaseSurge()
    {
        float progress = (Time.time - phaseSurgeStarted) / .65f;
        if (progress >= 1f || CurrentStage == Stage.Dead || CurrentStage == Stage.PlayerDefeated) return;

        Vector2 center = visual.bounds.center;
        Color glow = Boss2EffectLines.Alpha(Boss2EffectLines.Danger, .8f * Mathf.Sin(Mathf.PI * progress));
        for (int i = 0; i < 7; i++)
        {
            float angle = i * 2.39996f + progress;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tip = center + direction * Mathf.Lerp(.48f, 2.4f, progress);
            PatternEffects.Streak(tip - direction * .38f, tip, .082f, glow, 3);
        }
    }

    private void SetRushCharge(float charge)
    {
        if (visual == null || (charge <= 0f && rushChargeProperties == null)) return;
        rushChargeProperties ??= new MaterialPropertyBlock();
        visual.GetPropertyBlock(rushChargeProperties);
        rushChargeProperties.SetFloat(RushChargeId, charge);
        visual.SetPropertyBlock(rushChargeProperties);
    }

    private void DrawRushStreaks()
    {
        Vector2 head = transform.position;
        Vector2 along = (diveTarget - moveStart).normalized;
        Vector2 across = Vector2.Perpendicular(along);
        float travel = Vector2.Distance(head, moveStart);
        for (int i = -2; i <= 2; i++)
        {
            Vector2 tip = head + across * (i * .29f) - along * (Mathf.Abs(i) * .32f);
            Vector2 tail = tip - along * Mathf.Min(travel + .35f, 2.9f - Mathf.Abs(i) * .48f);
            PatternEffects.Streak(tail, tip, i == 0 ? .16f : .072f,
                Boss2EffectLines.Alpha(i == 0 ? Boss2EffectLines.Spark : Boss2EffectLines.Wind, .78f), -1);
        }
    }

    private void SteelContact(Vector2 point)
    {
        steelContactStarted = Time.time;
        steelContactPoint = point;
    }

    private void DrawSteelContact()
    {
        float progress = (Time.time - steelContactStarted) / .26f;
        if (progress >= 1f) return;

        for (int i = 0; i < 6; i++)
        {
            float angle = i * 2.39996f;
            Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tip = steelContactPoint + ray * Mathf.Lerp(.14f, .89f, progress);
            tip.y -= .34f * progress * progress;
            PatternEffects.Streak(tip - ray * .26f, tip, .064f,
                Boss2EffectLines.Alpha(Boss2EffectLines.Spark, .94f * (1f - progress)), 3);
        }
    }

    internal void GroundImpact(Vector2 point, float size)
    {
        groundImpactStarted = Time.time;
        groundImpactPoint = point + Vector2.up * .075f;
        groundImpactSize = size;
        if (player != null && player.TryGetComponent(out PlayerHitCameraShake shake))
            shake.Kick(Vector2.down, .12f * size, .24f);
    }

    private void DrawGroundImpact()
    {
        float age = (Time.time - groundImpactStarted) / .42f;
        if (age >= 1f) return;

        float ease = 1f - (1f - age) * (1f - age);
        float width = groundImpactSize * Mathf.Lerp(.45f, 3.15f, ease);
        Color dust = Boss2EffectLines.Alpha(new Color(.74f, .59f, .47f), .78f * (1f - age));
        PatternEffects.Ring(groundImpactPoint, new Vector2(width, .13f + .1f * ease), .09f, dust, -1);
        for (int i = 0; i < 8; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float reach = .55f + .24f * (i / 2);
            Vector2 direction = new Vector2(side * reach, .16f + .13f * (i % 3));
            Vector2 end = groundImpactPoint + direction * width;
            end.y -= .26f * age * age;
            PatternEffects.Streak(end - direction * .42f, end, .074f,
                Boss2EffectLines.Alpha(Boss2EffectLines.Spark, .9f * (1f - age)), 2);
        }
    }

    private void DrawHurricane()
    {
        Vector2 center = (Vector2)transform.position + hurricaneCenter;
        bool spinning = CurrentStage == Stage.HurricaneSpin;
        if (!spinning)
        {
            float opening = Mathf.Clamp01(timer / HurricaneOpenDuration);
            Quaternion plane = HurricaneWindPlane;
            for (int i = 0; i < 3; i++)
            {
                float angle = i * Mathf.PI * 2f / 3f + opening * 2.2f;
                float radius = hurricaneRadius * Mathf.Lerp(.30f, .95f, opening);
                PatternEffects.Arc(center, Vector2.one * radius, angle - 1.4f, 1.4f, .105f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Wind, .35f + .49f * opening), i == 1 ? 2 : -1,
                    plane: plane);
            }
            if (BossAttackRangeDebug.Visible)
            {
                PatternEffects.Ring(center, Vector2.one * hurricaneRadius, .045f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Danger, Mathf.Lerp(.42f, .85f, opening)), -2);
                PatternEffects.Arc(center, Vector2.one * hurricaneRadius, -Mathf.PI / 2, opening * Mathf.PI * 2,
                    .085f, Boss2EffectLines.Danger, -1, false);
            }
        }
        else
        {
            float angle = timer * hurricaneRotationSpeed * Mathf.Deg2Rad;
            Quaternion plane = HurricaneWindPlane;
            for (int i = 0; i < 4; i++)
            {
                float radius = hurricaneRadius * (i % 2 == 0 ? .98f : .72f);
                float sweep = i % 2 == 0 ? 1.55f : .95f;
                PatternEffects.Arc(center, Vector2.one * radius, angle + i * Mathf.PI / 2 - sweep, sweep,
                    i % 2 == 0 ? .12f : .065f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Wind, i % 2 == 0 ? .85f : .52f), i < 2 ? 2 : -1,
                    plane: plane);
            }
            if (BossAttackRangeDebug.Visible)
                PatternEffects.Ring(center, Vector2.one * hurricaneRadius, .045f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Danger, .5f), -2);
        }

        // 회전 중에는 축 표시를 몸체 뒤에 그려 흉갑이 보이게 한다.
        if (BossAttackRangeDebug.Visible)
            PatternEffects.Ring(center, new Vector2(.21f, .21f), .055f, Boss2EffectLines.Spark, spinning ? -1 : 2);
    }

    private void DrawWhirlwind()
    {
        Vector2 center = (Vector2)transform.position + whirlwindCenter;
        bool spinning = CurrentStage == Stage.WhirlwindActive;
        bool recovering = CurrentStage == Stage.WhirlwindRecovery;
        float intensity = recovering ? 1f - Mathf.Clamp01(timer / .32f) :
            spinning ? 1f : Mathf.Lerp(.25f, .7f, Mathf.Clamp01(timer / whirlwindPrepareTime));
        if (intensity <= 0f) return;

        Vector2 dangerCenter = new Vector2(center.x, groundY + .08f);
        if (BossAttackRangeDebug.Visible && !recovering)
        {
            PatternEffects.Ring(center, Vector2.one * whirlwindRadius, .045f,
                Boss2EffectLines.Alpha(Boss2EffectLines.Danger, intensity * .58f), -2);
        }

        // 넓게 퍼진 바람은 안으로 모이고, 밝은 띠는 타격 반경 안에 머문다.
        float rotation = timer * (spinning ? whirlwindRotationSpeed : 220f) * Mathf.Deg2Rad;
        for (int row = 0; row < 3; row++)
        {
            float width = whirlwindRadius * (1f - .16f * row);
            Vector2 layer = Vector2.Lerp(dangerCenter, center + Vector2.up * .8f, row / 2f);
            for (int side = 0; side < 2; side++)
            {
                PatternEffects.Arc(layer, new Vector2(width, .25f + .13f * row),
                    rotation + row * .8f + side * Mathf.PI, 1.8f, .095f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Wind, intensity * .82f), side == 0 ? -1 : 2);
            }
        }

        if (spinning)
        {
            for (int i = 0; i < 10; i++)
            {
                float inward = Mathf.Repeat(timer * .95f + i * .37f, 1f);
                float radius = Mathf.Lerp(whirlwindPullRadius, whirlwindRadius * .4f, inward);
                float angle = rotation * .22f + i * 2.4f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .24f);
                Vector2 mote = center + direction * radius;
                PatternEffects.Streak(mote + direction * .56f, mote, .047f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Wind, .65f * Mathf.Sin(inward * Mathf.PI)), -1);
            }
        }
    }
}
