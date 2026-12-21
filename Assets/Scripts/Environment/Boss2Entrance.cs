using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class Boss2Encounter
{
    [Header("Entrance (seconds)")]
    [SerializeField, Min(.05f)] private float railRevealTime = .55f;
    [SerializeField, Min(.05f)] private float arrivalDropTime = .48f;
    [SerializeField, Min(.05f)] private float titleHoldTime = 1.05f;
    [SerializeField, Min(.05f)] private float healthFillTime = .75f;
    [SerializeField] private AudioClip releaseSound, landingSound, startSound;

    private static bool entranceSeen;
    private readonly List<Behaviour> suspendedControls = new List<Behaviour>();
    private Vector3 cameraHome, cameraAim;
    private float cameraSize, framing, cameraZoom;
    private bool cameraActive;
    private Image dim, upperBar, lowerBar;
    private Text title, epithet;
    private AudioSource cues;
    private float descentProgress;
    private float landedAt = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSeenEntrance() => entranceSeen = false;

    private IEnumerator Enter()
    {
        CurrentPhase = Phase.Entrance;
        preparationLabel.gameObject.SetActive(false);
        if (arenaGate != null) arenaGate.enabled = true;
        rhythm.ResetGauge();
        SuspendControls();
        BuildCinematicHud();

        Vector2 rail = boss.PoseOnEntranceRail(landingPosition, player.transform.position.x);
        descentProgress = 0f;
        landedAt = float.NegativeInfinity;
        BeginCamera(new Vector3(rail.x, Mathf.Lerp(landingPosition.y, rail.y, .54f), 0f), .19f);
        boss.SetEncounterVisibility(true, false);
        PlayCue(releaseSound, .38f, .72f);
        yield return Animate(entranceSeen ? .24f : railRevealTime, t => SetFraming(Ease(t)));

        boss.PoseEntranceDrop();
        yield return Animate(arrivalDropTime, t =>
        {
            descentProgress = t;
            float drop = t * t;
            boss.SetPresentationPosition(Vector2.Lerp(rail, landingPosition, drop));
            cameraAim = new Vector3(landingPosition.x, Mathf.Lerp(rail.y * .54f, landingPosition.y + 2.3f, drop), 0f);
        });

        boss.SetPresentationPosition(landingPosition);
        boss.PoseEntranceLand(1f);
        landedAt = Time.unscaledTime;
        boss.GroundImpact(landingPosition, 1.45f);
        PlayCue(landingSound, .85f, .88f);
        if (player.TryGetComponent(out PlayerHitStop stop)) stop.StopFor(.07f, true);
        float hold = entranceSeen ? .41f : titleHoldTime;
        yield return Animate(hold, t =>
        {
            float pop = Ease(t * hold / .18f);
            SetTitleAlpha(pop);
            title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.08f, 1f, pop);
            boss.PoseEntranceLand(1f - Ease(t * hold / .24f));
        });

        cameraHome = combatCameraPosition;
        yield return Animate(.44f, t =>
        {
            SetTitleAlpha(1f - Ease(t * 1.8f));
            SetFraming(1f - Ease(t));
        });

        FinishCinematic();
        boss.PoseEntranceIdle();
        rhythm.ResetGauge();
        RestoreControls();
        entranceSeen = true;
        boss.SetHealthReveal(0f);
        boss.SetEncounterVisibility(true, true);
        StartTrackingBattle();
        CurrentPhase = Phase.Combat;
        PlayCue(startSound, .4f, 1f);
        for (float elapsed = 0f; elapsed < healthFillTime; elapsed += Time.deltaTime)
        {
            boss.SetHealthReveal(Ease(elapsed / healthFillTime));
            yield return null;
        }
        boss.SetHealthReveal(1f);
    }

    private void DrawEntrance()
    {
        if (landedAt > float.NegativeInfinity) return;

        float y = boss.transform.position.y;
        float heightRatio = Mathf.InverseLerp(landingPosition.y + 6f, landingPosition.y, y);
        Color marker = Boss2EffectLines.Alpha(Boss2EffectLines.Spark, framing * Mathf.Lerp(.27f, .85f, heightRatio));
        sceneEffects.Ring(landingPosition + Vector2.up * .075f, new Vector2(1.35f + .7f * heightRatio, .2f),
            .079f, marker, -1);

        Vector2 center = boss.transform.position;
        if (descentProgress <= 0f)
        {
            Vector2 beam = new Vector2(center.x, boss.EntranceRailHeight);
            float sweep = Mathf.Sin(framing * Mathf.PI) * 2.2f;
            sceneEffects.Arc(beam, new Vector2(.73f, .33f), 0f, Mathf.Max(.1f, sweep), .065f, marker, 2);
            return;
        }

        for (int i = -2; i <= 2; i++)
        {
            Vector2 tip = center + new Vector2(i * .34f, .55f + .26f * Mathf.Abs(i));
            sceneEffects.Streak(tip + Vector2.up * (1.3f + heightRatio * 1.75f), tip,
                .074f, Boss2EffectLines.Alpha(Boss2EffectLines.Wind, .7f), -1);
        }
    }

    private void BuildCinematicHud()
    {
        if (title != null) return;

        dim = MakePanel("Cinematic shade", Vector2.zero, Vector2.one, Color.clear);
        upperBar = MakePanel("Upper letterbox", Vector2.up, Vector2.one, Color.black);
        lowerBar = MakePanel("Lower letterbox", Vector2.zero, Vector2.right, Color.black);
        epithet = MakeLabel("Boss epithet", Boss2Combat.Epithet, 32, new Vector2(.07f, .29f), new Vector2(.93f, .37f));
        epithet.color = new Color(1f, .65f, .3f);
        title = MakeLabel("Boss title", boss.DisplayName, 83, new Vector2(.07f, .16f), new Vector2(.93f, .32f));
        SetTitleAlpha(0f);
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, .88f);
        shadow.effectDistance = new Vector2(3f, -4f);
    }

    private void SetTitleAlpha(float alpha)
    {
        epithet.color = Boss2EffectLines.Alpha(epithet.color, alpha);
        title.color = Boss2EffectLines.Alpha(title.color, alpha);
    }

    private Image MakePanel(string objectName, Vector2 min, Vector2 max, Color color)
    {
        var image = MakeRect(objectName, min, max).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void SetFraming(float amount)
    {
        framing = amount;
        upperBar.rectTransform.anchorMin = new Vector2(0f, 1f - .075f * amount);
        lowerBar.rectTransform.anchorMax = new Vector2(1f, .075f * amount);
        dim.color = new Color(.02f, .025f, .06f, .19f * amount);
    }

    private void BeginCamera(Vector3 target, float zoom)
    {
        cameraHome = view.transform.position;
        cameraAim = target;
        cameraSize = view.orthographicSize;
        cameraZoom = zoom;
        cameraActive = true;
    }

    private void ApplyCamera()
    {
        if (!cameraActive) return;
        Vector3 target = new Vector3(cameraAim.x, cameraAim.y, cameraHome.z);
        float size = cameraSize * (1f - cameraZoom * framing);
        float halfWidth = size * view.aspect;
        Vector2 edges = boss.ArenaEdges;
        if (framing > 0f)
        {
            float left = edges.x + halfWidth;
            float right = edges.y - halfWidth;
            target.x = left <= right ? Mathf.Clamp(target.x, left, right) : cameraHome.x;
        }
        view.transform.position = Vector3.Lerp(cameraHome, target, framing);
        view.orthographicSize = size;
    }

    private void FinishCinematic()
    {
        if (!cameraActive) return;
        SetTitleAlpha(0f);
        SetFraming(0f);
        ApplyCamera();
        cameraActive = false;
    }

    private void SuspendControls()
    {
        Suspend(player);
        Suspend(player.GetComponent<PlayerAttack>());
        Suspend(player.GetComponent<PlayerChordStrike>());
        Suspend(player.GetComponent<PlayerGuitarSpin>());
        Suspend(player.GetComponent<PlayerRockAndRoll>());
        Suspend(player.GetComponent<PlayerRhythmGaugeUI>());
        var playerBody = player.GetComponent<Rigidbody2D>();
        playerBody.linearVelocity = new Vector2(0f, playerBody.linearVelocity.y);
        player.GetComponent<Animator>().SetBool("IsMoving", false);
    }

    private void Suspend(Behaviour control)
    {
        if (control == null || !control.enabled) return;
        suspendedControls.Add(control);
        control.enabled = false;
    }

    private void RestoreControls()
    {
        foreach (Behaviour control in suspendedControls)
            if (control != null) control.enabled = true;
        suspendedControls.Clear();
    }

    private void PlayCue(AudioClip clip, float volume, float pitch)
    {
        if (clip == null) return;
        if (cues == null)
        {
            cues = gameObject.AddComponent<AudioSource>();
            cues.playOnAwake = false;
        }
        cues.pitch = pitch;
        cues.PlayOneShot(clip, volume);
    }

    private static IEnumerator Animate(float duration, Action<float> draw)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            draw(Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        draw(1f);
    }

    private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
}
