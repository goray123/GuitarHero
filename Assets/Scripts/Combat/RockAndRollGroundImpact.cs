using UnityEngine;

public sealed class RockAndRollGroundImpact : MonoBehaviour
{
    private const int FragmentCount = 13;
    private const float Gravity = 27f;
    private const float CraterExpandTime = 0.065f;
    private const float CraterFadeTime = 0.30f;

    private struct Fragment
    {
        public SpriteRenderer Renderer;
        public float StartX;
        public Vector2 Velocity;
        public float Angle;
        public float Spin;
    }

    private readonly Fragment[] fragments = new Fragment[FragmentCount];
    private SpriteRenderer crater;
    private float craterLifetime;
    private float lifetime;
    private float age;

    internal void Play(Sprite craterSprite, Sprite shardSprite, Material material, int layer,
        int craterOrder, int shardOrder, float markDuration)
    {
        craterLifetime = Mathf.Max(CraterExpandTime, markDuration);
        lifetime = craterLifetime;
        crater = CreateSprite("Crater", craterSprite, material, layer, craterOrder);
        crater.transform.localScale = new Vector3(0.65f, 0.55f, 1f);

        var random = new System.Random(GetInstanceID());
        for (int i = 0; i < fragments.Length; i++)
        {
            bool large = i < 5;
            float side = i % 2 == 0 ? -1f : 1f;
            float startX = side * Range(random, 0.05f, 0.48f);
            float angle = Range(random, -85f, 85f);
            float speedX = side * (large ? Range(random, 0.7f, 2.2f) : Range(random, 1.8f, 4.1f));
            float speedY = large ? Range(random, 8.5f, 10.2f) : Range(random, 6.1f, 8.3f);
            float scale = large ? Range(random, 1.25f, 1.7f) : Range(random, 0.52f, 0.96f);
            SpriteRenderer shard = CreateSprite("Stone Shard", shardSprite, material, layer, shardOrder);
            shard.color = Color.Lerp(new Color(0.73f, 0.70f, 0.79f), Color.white, Range(random, 0f, 1f));
            shard.flipX = side < 0f;
            shard.transform.localScale = Vector3.one * scale;
            shard.transform.localPosition = new Vector3(startX, 0f, 0f);
            shard.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            fragments[i] = new Fragment
            {
                Renderer = shard,
                StartX = startX,
                Velocity = new Vector2(speedX, speedY),
                Angle = angle,
                Spin = side * Range(random, 160f, 510f)
            };
            lifetime = Mathf.Max(lifetime, 2f * speedY / Gravity);
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // 움푹 팬 자국은 빠르게 드러나고 파편이 가라앉은 뒤 옅어집니다.
        float expansion = Mathf.SmoothStep(0f, 1f, age / CraterExpandTime);
        crater.transform.localScale = new Vector3(Mathf.Lerp(0.65f, 1f, expansion), Mathf.Lerp(0.55f, 1f, expansion), 1f);
        float fadeTime = Mathf.Min(CraterFadeTime, craterLifetime * 0.5f);
        crater.color = new Color(1f, 1f, 1f, Mathf.Clamp01((craterLifetime - age) / fadeTime));

        // 파편의 포물선은 연출에만 사용하고 지면에 돌아오면 숨깁니다.
        foreach (var fragment in fragments)
        {
            float height = (fragment.Velocity.y - 0.5f * Gravity * age) * age;
            fragment.Renderer.enabled = height >= 0f;
            if (height < 0f) continue;
            float x = fragment.StartX + fragment.Velocity.x * age;
            fragment.Renderer.transform.localPosition = new Vector3(x, height, 0f);
            fragment.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, fragment.Angle + fragment.Spin * age);
        }
    }

    private SpriteRenderer CreateSprite(string objectName, Sprite sprite, Material material, int layer, int order)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(transform, false);
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = material;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;
        return renderer;
    }

    private static float Range(System.Random random, float min, float max) =>
        Mathf.Lerp(min, max, (float)random.NextDouble());
}
