using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class ChordStrikeImpact : MonoBehaviour
{
    private const float Duration = 0.17f;

    private SpriteRenderer burst;
    private Color tint;
    private float size;
    private float elapsed;

    public void Play(Sprite art, SpriteRenderer source, Vector2 point, Vector2 direction, bool overdrive)
    {
        burst = GetComponent<SpriteRenderer>();
        burst.sprite = art;
        burst.sharedMaterial = source.sharedMaterial;
        burst.sortingLayerID = source.sortingLayerID;
        burst.sortingOrder = source.sortingOrder + 2;
        tint = overdrive ? new Color(1f, 0.76f, 0.52f) : Color.white;
        size = overdrive ? 1.15f : 0.9f;
        transform.SetPositionAndRotation(point,
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
        Draw(0f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= Duration)
        {
            Destroy(gameObject);
            return;
        }
        Draw(elapsed / Duration);
    }

    private void Draw(float progress)
    {
        float remaining = 1f - progress;
        float expansion = 1f - remaining * remaining * remaining;
        transform.localScale = Vector3.one * (size * Mathf.Lerp(0.65f, 1.2f, expansion));
        Color color = tint;
        color.a = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.18f, 1f, progress));
        burst.color = color;
    }
}
