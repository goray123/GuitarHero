using System.Collections;
using UnityEngine;

public partial class Boss2Encounter
{
    private const int CoreRuptureFrame = 2;
    private const float DefeatDuration = 1.48f;
    private static readonly float[] DefeatFrameTimes = { 0f, .16f, .39f, .51f, .67f, .88f };

    [Header("Defeat")]
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private AudioClip defeatSound;
    [SerializeField, Range(.15f, .95f)] private float defeatSlowMotion = .4f;

    private PlayerHealth playerHealth;
    private PlayerHitStop defeatStop;
    private double combatStartedAt;
    private int hitsTaken;
    private bool jumped;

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

        boss.PoseDefeat(DeathFrame(0));
        float dropHeight = Mathf.Max(0f, start.y - floor.y);
        float approachTime = Mathf.Clamp(Mathf.Sqrt(dropHeight) * .25f, .18f, .63f);
        yield return Animate(approachTime, t =>
        {
            SetFraming(Ease(t * 1.4f));
            boss.SetPresentationPosition(Vector2.Lerp(start, floor, t * t));
            cameraAim = (Vector2)boss.transform.position + Vector2.up * 1.3f;
        });

        boss.GroundImpact(floor, 1.15f);
        PlayCue(landingSound, .73f, .76f);

        int frame = 0;
        yield return Animate(DefeatDuration, t =>
        {
            float elapsed = t * DefeatDuration;
            int previousFrame = frame;
            while (frame + 1 < DefeatFrameTimes.Length && elapsed >= DefeatFrameTimes[frame + 1])
                frame++;
            if (frame != previousFrame) boss.PoseDefeat(DeathFrame(frame));
            if (previousFrame < CoreRuptureFrame && frame >= CoreRuptureFrame)
            {
                PlayCue(defeatSound, .87f, .68f);
                if (player.TryGetComponent(out PlayerHitCameraShake shake))
                    shake.Kick(Vector2.down, .22f, .38f);
            }

            SetFraming(1f - Ease(Mathf.InverseLerp(.98f, DefeatDuration, elapsed)));
        });

        ResetDefeatEffects();
        FinishCinematic();
        RestoreControls();
        CurrentPhase = Phase.Cleared;
        BossClearMenu.Show(boss.DisplayName, clearTime, stars);
    }

    private Sprite DeathFrame(int frame) =>
        deathFrames != null && frame < deathFrames.Length ? deathFrames[frame] : null;

    private void ResetDefeatEffects()
    {
        if (defeatStop != null) defeatStop.EndSlowMotion();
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
