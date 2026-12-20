using UnityEngine;

public partial class Boss2Combat
{
    private Boss2EffectLines patternEffects;
    private Boss2EffectLines PatternEffects => patternEffects ??=
        new Boss2EffectLines(transform, visual, rebarMaterial);

    private void DrawPatternEffects()
    {
        if (visual == null) return;

        switch (CurrentStage)
        {
            case Stage.HurricaneOpen:
            case Stage.HurricaneSpin:
                DrawHurricane();
                break;
            case Stage.WhirlwindPrepare:
            case Stage.WhirlwindActive:
            case Stage.WhirlwindRecovery:
                DrawWhirlwind();
                break;
        }

        patternEffects?.EndFrame();
    }

    private void DrawHurricane()
    {
        Vector2 center = (Vector2)transform.position + hurricaneCenter;
        bool spinning = CurrentStage == Stage.HurricaneSpin;
        if (!spinning)
        {
            float opening = Mathf.Clamp01(timer / (enhancedPattern ? phase2HurricaneOpenTime : hurricaneOpenTime));
            PatternEffects.Ring(center, Vector2.one * hurricaneRadius, .045f,
                Boss2EffectLines.Alpha(Boss2EffectLines.Danger, Mathf.Lerp(.42f, .85f, opening)), -2);
            PatternEffects.Arc(center, Vector2.one * hurricaneRadius, -Mathf.PI / 2, opening * Mathf.PI * 2,
                .085f, Boss2EffectLines.Danger, -1, false);
        }
        else
        {
            float angle = timer * hurricaneRotationSpeed * Mathf.Deg2Rad;
            for (int i = 0; i < 4; i++)
            {
                float radius = hurricaneRadius * (i % 2 == 0 ? .98f : .72f);
                float sweep = i % 2 == 0 ? 1.55f : .95f;
                PatternEffects.Arc(center, Vector2.one * radius, angle + i * Mathf.PI / 2 - sweep, sweep,
                    i % 2 == 0 ? .12f : .065f,
                    Boss2EffectLines.Alpha(Boss2EffectLines.Wind, i % 2 == 0 ? .85f : .52f), i < 2 ? 2 : -1);
            }
            PatternEffects.Ring(center, Vector2.one * hurricaneRadius, .045f,
                Boss2EffectLines.Alpha(Boss2EffectLines.Danger, .5f), -2);
        }

        // 철근에 고정된 회전축을 바람 궤적과 구분한다.
        PatternEffects.Ring(center, new Vector2(.21f, .21f), .055f, Boss2EffectLines.Spark, 2);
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
        if (!recovering)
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
