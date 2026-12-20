using UnityEngine;

public sealed class RockAndRollGroundImpact : MonoBehaviour
{
    private const float Lifetime = 0.76f;

    private struct Fragment
    {
        public SpriteRenderer Renderer;
        public float StartX;
        public Vector2 Velocity;
        public float Spin;
    }

    private readonly SpriteRenderer[] pillars = new SpriteRenderer[3];
    private readonly Vector2[] pillarScales = new Vector2[3];
    private readonly Fragment[] fragments = new Fragment[9];
    private SpriteRenderer fissure;
    private Vector2 fissureScale;
    private float groundWidth, facing;
    private float age;

    internal void Play(Sprite fissureSprite, Sprite pillarSprite, Sprite shardSprite, Material material,
        int layer, int groundOrder, int pillarOrder, Vector2 area, float facing)
    {
        groundWidth = area.x;
        this.facing = facing;
        fissure = CreateSprite("Red Ground Fissure", fissureSprite, material, layer, groundOrder);
        fissure.flipX = facing < 0f;
        fissureScale = new Vector2(area.x / fissureSprite.bounds.size.x, 1f);

        // 작은 음표에서 큰 음표로 터지며, 각 음표의 밑부분은 지면에 붙어 있습니다.
        for (int i = 0; i < pillars.Length; i++)
        {
            bool main = i == 1;
            var pillar = CreateSprite("Red Note Pillar", pillarSprite, material, layer, pillarOrder + (main ? 1 : 0));
            float x = area.x * (i - 1) * 0.31f * facing;
            pillar.transform.localPosition = new Vector2(x, 0f);
            pillar.flipX = (facing < 0f) ^ (i == 0);
            pillar.enabled = false;
            pillars[i] = pillar;
            pillarScales[i] = new Vector2(
                area.x * (main ? 0.43f : 0.27f) / pillarSprite.bounds.size.x,
                area.y * (main ? 1f : i == 0 ? 0.58f : 0.70f) / pillarSprite.bounds.size.y);
        }

        if (shardSprite != null)
        {
            var random = new System.Random(GetInstanceID());
            for (int i = 0; i < fragments.Length; i++)
            {
                float offset = (float)random.NextDouble() * 2f - 1f;
                var ember = CreateSprite("Red Stone Ember", shardSprite, material, layer, pillarOrder + 2);
                ember.transform.localScale = Vector3.one * Mathf.Lerp(0.26f, 0.64f, (float)random.NextDouble());
                fragments[i] = new Fragment
                {
                    Renderer = ember,
                    StartX = area.x * offset * 0.35f,
                    Velocity = new Vector2(offset * 1.7f, 3.2f + 3f * (float)random.NextDouble()),
                    Spin = Mathf.Lerp(-500f, 500f, (float)random.NextDouble())
                };
            }
        }
        Draw();
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Lifetime)
        {
            Destroy(gameObject);
            return;
        }
        Draw();
    }

    private void Draw()
    {
        float spread = Mathf.SmoothStep(0.28f, 1f, age / 0.10f);
        float groundFade = 1f - Mathf.InverseLerp(0.31f, Lifetime, age);
        fissure.transform.localPosition = Vector2.right * ((spread - 1f) * groundWidth * 0.5f * facing);
        fissure.transform.localScale = new Vector3(fissureScale.x * spread, fissureScale.y, 1f);
        fissure.color = new Color(1f, 1f, 1f, groundFade);

        for (int i = 0; i < pillars.Length; i++)
        {
            float localAge = age - 0.027f * i;
            var pillar = pillars[i];
            float alpha = 1f - Mathf.InverseLerp(0.36f, 0.61f, localAge);
            pillar.enabled = localAge >= 0f && alpha > 0f;
            if (!pillar.enabled) continue;

            float rise = Mathf.Clamp01(localAge / (i == 1 ? 0.11f : 0.085f));
            float height = 1f - (1f - rise) * (1f - rise) * (1f - rise);
            float settle = Mathf.SmoothStep(1f, 0.38f, Mathf.InverseLerp(0.32f, 0.61f, localAge));
            Vector2 scale = pillarScales[i];
            pillar.transform.localScale = new Vector3(scale.x * Mathf.Lerp(0.68f, 1f, rise),
                scale.y * Mathf.Max(0.015f, height) * settle, 1f);
            var shade = Color.Lerp(Color.white, new Color(0.77f, 0.42f, 0.45f), Mathf.InverseLerp(0.13f, 0.46f, localAge));
            shade.a = alpha;
            pillar.color = shade;
        }

        foreach (var fragment in fragments)
        {
            if (fragment.Renderer == null) continue;
            float height = (fragment.Velocity.y - 12f * age) * age;
            fragment.Renderer.enabled = height >= 0f;
            if (height < 0f) continue;
            float x = fragment.StartX + fragment.Velocity.x * age;
            fragment.Renderer.transform.localPosition = new Vector2(x, height);
            fragment.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, fragment.Spin * age);
            fragment.Renderer.color = new Color(1f, 0.37f, 0.32f, 1f - Mathf.InverseLerp(0.16f, 0.5f, age));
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
}
