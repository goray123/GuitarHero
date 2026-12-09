using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Boss1DefeatPresentation : MonoBehaviour
{
    [SerializeField] private AnimationClip explosion;
    [SerializeField] private AudioClip explosionSound;
    [SerializeField, Range(0.1f, 1f)] private float slowMotionScale = 0.3f;
    [SerializeField, Range(0f, 0.25f)] private float zoom = 0.24f;

    private const float Duration = 3f;
    private const float FallDuration = 0.85f;
    private const float PosePlaybackRate = 0.55f;
    private const float FinalBlastTime = 1.85f;
    private const float FinalBlastDuration = 0.95f;
    private const float ZoomReleaseTime = 2.4f;

    private CityCameraFollow cameraFollow;
    private PlayerHitStop hitStop;
    private AudioSource audioSource;
    private GameObject blasts;
    private bool presenting;

    public IEnumerator Play(PlayerMovement player, Boss1Health boss, CityCameraFollow camera, float floorY)
    {
        var art = boss.GetComponent<Boss1SlamSpriteVisual>();
        var body = boss.GetComponent<Rigidbody2D>();
        var attacks = boss.GetComponent<Boss1ProximityAttack>();
        var shake = player.GetComponent<PlayerHitCameraShake>();
        cameraFollow = camera;
        hitStop = player.GetComponent<PlayerHitStop>();
        presenting = true;

        Vector3 start = boss.transform.position;
        float groundY = Mathf.Min(start.y, floorY);
        float height = 3.45f * attacks.Height * Mathf.Abs(boss.transform.lossyScale.y);
        float facing = attacks.Facing;
        body.linearVelocity = Vector2.zero;
        body.simulated = false;
        art.SetDefeatTime(0f);

        while (presenting && hitStop != null && hitStop.IsStopped) yield return null;
        if (!presenting) yield break;
        if (hitStop != null)
        {
            hitStop.EndSlowMotion();
            hitStop.SlowFor(Duration, slowMotionScale);
        }

        blasts = new GameObject("Boss Defeat Explosions");
        blasts.transform.SetParent(transform, false);
        var renderer = boss.GetComponent<SpriteRenderer>();
        var earlyBlast = CreateBlast("Boss Armor Blast", renderer);
        var secondBlast = CreateBlast("Boss Shoulder Blast", renderer);
        var finalBlast = CreateBlast("Boss Core Explosion", renderer);
        double startedAt = Time.unscaledTimeAsDouble;
        bool playedFinalBlast = false;
        for (float elapsed = 0f; presenting && elapsed < Duration; elapsed = (float)(Time.unscaledTimeAsDouble - startedAt))
        {
            float fall = Mathf.Clamp01(elapsed / FallDuration);
            boss.transform.position = new Vector3(start.x, Mathf.Lerp(start.y, groundY, fall * fall), start.z);
            art.SetDefeatTime(elapsed * PosePlaybackRate);

            float framing = Mathf.SmoothStep(0f, 1f, elapsed / 0.55f) *
                (1f - Mathf.SmoothStep(0f, 1f, (elapsed - ZoomReleaseTime) / (Duration - ZoomReleaseTime)));
            cameraFollow.SetCinematicFocus(boss.transform, framing, zoom);

            Vector3 origin = boss.transform.position;
            PoseBlast(earlyBlast, origin + new Vector3(facing * height * 0.13f, height * 0.55f), height * 0.45f,
                elapsed - 0.48f, 0.7f);
            PoseBlast(secondBlast, origin + new Vector3(facing * height * -0.21f, height * 0.58f), height * 0.53f,
                elapsed - 0.98f, 0.8f);
            PoseBlast(finalBlast, origin + new Vector3(facing * height * 0.14f, height * 0.29f), height * 1.55f,
                elapsed - FinalBlastTime, FinalBlastDuration);
            if (!playedFinalBlast && elapsed >= FinalBlastTime)
            {
                playedFinalBlast = true;
                if (shake != null) shake.Kick(Vector2.down, 0.26f, 0.32f);
                if (explosionSound != null)
                {
                    if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.pitch = 0.73f;
                    audioSource.PlayOneShot(explosionSound, 0.75f);
                }
            }
            yield return null;
        }

        if (!presenting) yield break;
        boss.transform.position = new Vector3(start.x, groundY, start.z);
        art.SetDefeatTime(Duration * PosePlaybackRate);
        ResetPresentation();
    }

    private SpriteRenderer CreateBlast(string label, SpriteRenderer body)
    {
        var blast = new GameObject(label).AddComponent<SpriteRenderer>();
        blast.transform.SetParent(blasts.transform, false);
        blast.sortingLayerID = body.sortingLayerID;
        blast.sortingOrder = body.sortingOrder + 20;
        blast.enabled = false;
        return blast;
    }

    private void PoseBlast(SpriteRenderer blast, Vector3 position, float width, float age, float duration)
    {
        blast.enabled = explosion != null && age >= 0f && age < duration;
        if (!blast.enabled) return;
        explosion.SampleAnimation(blast.gameObject, age / duration * explosion.length);
        blast.transform.position = position;
        if (blast.sprite != null)
            blast.transform.localScale = Vector3.one * (width * blast.sprite.pixelsPerUnit / blast.sprite.rect.width);
    }

    public void ResetPresentation()
    {
        if (!presenting) return;
        presenting = false;
        if (hitStop != null) hitStop.EndSlowMotion();
        if (cameraFollow != null) cameraFollow.ClearCinematicFocus();
        if (blasts != null)
        {
            blasts.SetActive(false);
            Destroy(blasts);
            blasts = null;
        }
    }

    private void OnDisable() => ResetPresentation();
}
