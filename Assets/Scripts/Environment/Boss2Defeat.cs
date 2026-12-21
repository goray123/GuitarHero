using System.Collections;
using UnityEngine;

public partial class Boss2Encounter
{
    [Header("Defeat")]
    [SerializeField] private Sprite[] coreExplosionFrames;
    [SerializeField] private AudioClip defeatSound;
    [SerializeField, Range(.15f, .95f)] private float defeatSlowMotion = .4f;

    private PlayerHealth playerHealth;
    private PlayerHitStop defeatStop;
    private SpriteRenderer coreBurst;
    private double combatStartedAt;
    private int hitsTaken;
    private bool jumped;
    private float shutdownProgress = 1f;

    private void StartTrackingBattle()
    {
        hitsTaken = 0;
        jumped = false;
        combatStartedAt = Time.realtimeSinceStartupAsDouble;
    }

    private void OnJumped()
    {
        if (CurrentPhase == Phase.Combat) jumped = true;
    }

    private void OnPlayerDamaged(AttackHit hit)
    {
        if (CurrentPhase == Phase.Combat && hit.Source == AttackHitSource.Boss) hitsTaken++;
    }

    private void OnBossDefeated()
    {
        if (CurrentPhase != Phase.Combat || playerHealth.IsDead) return;

        CurrentPhase = Phase.Defeat;
        double clearTime = Time.realtimeSinceStartupAsDouble - combatStartedAt;
        BossStars stars = BossStars.None;
        if (clearTime <= 180d) stars |= BossStars.FastClear;
        if (hitsTaken <= 3) stars |= BossStars.LowHits;
        if (!jumped) stars |= BossStars.NoJump;
        BossProgress.MarkCleared(gameObject.scene.name, stars);

        StopAllCoroutines();
        StartCoroutine(PlayDefeat(clearTime, stars));
    }

    private IEnumerator PlayDefeat(double clearTime, BossStars stars)
    {
        // 마지막 공격의 히트스톱과 피해 표시가 먼저 시작될 수 있게 한 프레임을 기다린다.
        yield return null;
        SuspendControls();
        defeatStop = player.GetComponent<PlayerHitStop>();
        while (defeatStop != null && defeatStop.IsStopped) yield return null;

        boss.SetEncounterVisibility(true, false);
        Vector2 start = boss.transform.position;
        Vector2 floor = new Vector2(start.x, boss.ArenaFloor);
        BeginCamera(start + Vector2.up * 1.3f, .24f);
        if (defeatStop != null) defeatStop.SlowFor(2.5f, defeatSlowMotion);

        yield return Animate(.63f, t =>
        {
            SetFraming(Ease(t * 1.4f));
            boss.SetPresentationPosition(Vector2.Lerp(start, floor, t * t));
            boss.PoseShutdown(0f, t);
            cameraAim = (Vector2)boss.transform.position + Vector2.up * 1.3f;
        });

        boss.SetPresentationPosition(floor);
        boss.GroundImpact(floor, 1.15f);
        PlayCue(landingSound, .73f, .76f);
        yield return Animate(.51f, t =>
        {
            boss.PoseShutdown(Ease(t) * .64f, 1f);
            shutdownProgress = t;
        });

        PlayCue(defeatSound, .87f, .68f);
        if (player.TryGetComponent(out PlayerHitCameraShake shake)) shake.Kick(Vector2.down, .22f, .38f);
        yield return Animate(1.12f, t =>
        {
            boss.PoseShutdown(Mathf.Lerp(.64f, 1f, Ease(t * 2f)), 1f);
            shutdownProgress = t * .8f;
            ShowCoreExplosion(t);
            SetFraming(1f - Ease((t - .48f) / .52f));
        });

        ResetDefeatEffects();
        FinishCinematic();
        RestoreControls();
        CurrentPhase = Phase.Cleared;
        BossClearMenu.Show(clearTime, stars);
    }

    private void ShowCoreExplosion(float t)
    {
        if (coreExplosionFrames == null || coreExplosionFrames.Length == 0) return;
        if (coreBurst == null)
        {
            coreBurst = new GameObject("MONK-2Y core explosion").AddComponent<SpriteRenderer>();
            coreBurst.transform.SetParent(transform, false);
            coreBurst.sortingLayerID = boss.Art.sortingLayerID;
            coreBurst.sortingOrder = boss.Art.sortingOrder + 10;
        }

        int frame = Mathf.Min((int)(t * coreExplosionFrames.Length), coreExplosionFrames.Length - 1);
        coreBurst.sprite = coreExplosionFrames[frame];
        coreBurst.transform.position = (Vector2)boss.transform.position + new Vector2(0f, .75f);
        if (coreBurst.sprite != null)
            coreBurst.transform.localScale = Vector3.one * (5.1f / coreBurst.sprite.bounds.size.x);
        coreBurst.color = Boss2EffectLines.Alpha(Color.white, 1f - Ease((t - .62f) / .38f));
    }

    private void DrawDefeat()
    {
        if (shutdownProgress >= 1f) return;
        Vector2 center = (Vector2)boss.transform.position + Vector2.up * .75f;
        float age = shutdownProgress;
        for (int i = 0; i < 11; i++)
        {
            float angle = i * 2.39996f;
            Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Abs(Mathf.Sin(angle)) * .76f);
            Vector2 tip = center + ray * Mathf.Lerp(.35f, 3.2f + .35f * (i % 3), age);
            tip.y -= age * age * .85f;
            sceneEffects.Streak(tip - ray * .35f, tip, .058f,
                Boss2EffectLines.Alpha(i % 3 == 0 ? Boss2EffectLines.Wind : Boss2EffectLines.Spark, .88f * (1f - age)), 4);
        }
    }

    private void ResetDefeatEffects()
    {
        if (defeatStop != null) defeatStop.EndSlowMotion();
        if (coreBurst != null) coreBurst.enabled = false;
        shutdownProgress = 1f;
    }

    private void OnPlayerDied()
    {
        if (CurrentPhase == Phase.Cleared) return;
        CurrentPhase = Phase.PlayerDefeated;
        StopAllCoroutines();
        RestoreControls();
        ResetDefeatEffects();
        FinishCinematic();
        sceneEffects?.EndFrame();
        if (overlay != null) overlay.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (boss != null) boss.Defeated -= OnBossDefeated;
        if (player != null) player.Jumped -= OnJumped;
        if (playerHealth != null)
        {
            playerHealth.Damaged -= OnPlayerDamaged;
            playerHealth.Died -= OnPlayerDied;
        }
    }
}
