using UnityEngine;

[DisallowMultipleComponent]
public class ChordNoteVisual : MonoBehaviour
{
    [SerializeField] private Sprite overdriveSprite;
    [SerializeField] private Sprite impactSprite;
    [SerializeField, Min(1f)] private float noteScale = 1.4f;
    [SerializeField, Min(0.01f)] private float trailDuration = 0.11f;

    private static readonly Color NormalColor = new Color(1f, 0.22f, 0.65f);
    private static readonly Color OverdriveColor = new Color(1f, 0.55f, 0.22f);

    private SpriteRenderer note;
    private TrailRenderer trail;
    private bool overdrive;

    public void Begin(SpriteRenderer renderer, bool mirrored, bool enhanced)
    {
        note = renderer;
        overdrive = enhanced;
        Color accent = overdrive ? OverdriveColor : NormalColor;
        if (overdrive && overdriveSprite != null) note.sprite = overdriveSprite;
        note.flipX = mirrored;
        transform.localScale *= noteScale;

        var glow = new GameObject("Note Glow").AddComponent<SpriteRenderer>();
        glow.transform.SetParent(transform, false);
        glow.transform.localScale = Vector3.one * 1.25f;
        glow.sprite = note.sprite;
        glow.flipX = mirrored;
        glow.sharedMaterial = note.sharedMaterial;
        glow.sortingLayerID = note.sortingLayerID;
        glow.sortingOrder = note.sortingOrder - 1;
        glow.color = new Color(accent.r, accent.g, accent.b, 0.35f);

        trail = new GameObject("Note Trail").AddComponent<TrailRenderer>();
        trail.transform.SetParent(transform, false);
        trail.sharedMaterial = note.sharedMaterial;
        trail.sortingLayerID = note.sortingLayerID;
        trail.sortingOrder = note.sortingOrder - 2;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.minVertexDistance = 0.04f;
        trail.time = overdrive ? trailDuration * 1.25f : trailDuration;
        trail.startWidth = overdrive ? 0.13f : 0.09f;
        trail.endWidth = 0f;
        trail.colorGradient = new Gradient
        {
            colorKeys = new[]
            {
                new GradientColorKey(Color.Lerp(accent, Color.white, 0.6f), 0f),
                new GradientColorKey(accent, 0.45f)
            },
            alphaKeys = new[]
            {
                new GradientAlphaKey(0.85f, 0f),
                new GradientAlphaKey(0.4f, 0.35f),
                new GradientAlphaKey(0f, 1f)
            }
        };
        trail.Clear();
    }

    public void BurstAt(Vector2 point, Vector2 direction)
    {
        if (impactSprite == null) return;

        var burst = new GameObject("Chord Strike Impact").AddComponent<ChordStrikeImpact>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(burst.gameObject, gameObject.scene);
        burst.Play(impactSprite, note, point, direction, overdrive);
    }

    public void EndFlight()
    {
        if (trail == null) return;

        trail.emitting = false;
        trail.transform.SetParent(null, true);
        Destroy(trail.gameObject, trail.time);
        trail = null;
    }
}
