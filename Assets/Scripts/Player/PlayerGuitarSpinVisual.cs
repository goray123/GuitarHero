using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerGuitarSpin), typeof(SpriteRenderer))]
public class PlayerGuitarSpinVisual : MonoBehaviour
{
    [SerializeField] private Sprite noteSprite;
    [Tooltip("현재 주인공이 기타를 든 자세. 한 바퀴의 각도에 맞춰 재생")]
    [SerializeField] private Sprite[] spinFrames;
    [SerializeField] private Material trailMaterial;
    [SerializeField] private BluntHitBurst hitEffect;
    [Tooltip("초당 회전 수. 물리 몸체와 콜라이더는 회전시키지 않음")]
    [SerializeField, Min(0.1f)] private float turnsPerSecond = 2.5f;
    [SerializeField] private Color stormColor = new Color(0.66f, 0.72f, 1f, 0.78f);

    private const int Bands = 7, ArcSegments = 48;
    private const float FullTurn = Mathf.PI * 2f;
    private PlayerGuitarSpin spin;
    private PlayerMovement movement;
    private SpriteRenderer character, body;
    private SpriteRenderer[] notes;
    private Mesh frontMesh, backMesh;
    private readonly Vector3[] vertices = new Vector3[Bands * ArcSegments * 8];
    private readonly Color[] colors = new Color[Bands * ArcSegments * 8];
    private readonly List<int> frontTriangles = new List<int>(Bands * ArcSegments * 18);
    private readonly List<int> backTriangles = new List<int>(Bands * ArcSegments * 18);
    private GameObject visualRoot;
    private bool previousFlip, previousEnabled, showing;
    private float elapsed;
    private MaterialPropertyBlock bodyProperties;

    public SpriteRenderer BodyRenderer => showing ? body : character;

    private void Awake()
    {
        spin = GetComponent<PlayerGuitarSpin>();
        movement = GetComponent<PlayerMovement>();
        character = GetComponent<SpriteRenderer>();
        bodyProperties = new MaterialPropertyBlock();
        visualRoot = new GameObject("Guitar Spin Storm");
        visualRoot.transform.SetParent(transform, false);
        body = MakeSprite("Spinning Guitarist", null);
        notes = new SpriteRenderer[6];
        for (int i = 0; i < notes.Length; i++)
        {
            notes[i] = MakeSprite("Orbit Note " + i, noteSprite);
            notes[i].color = stormColor;
        }
        backMesh = MakeStormMesh("Storm Behind", -2);
        frontMesh = MakeStormMesh("Storm In Front", 2);
        visualRoot.SetActive(false);
    }

    private Mesh MakeStormMesh(string name, int order)
    {
        var layer = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        layer.transform.SetParent(visualRoot.transform, false);
        var mesh = new Mesh { name = name };
        mesh.MarkDynamic();
        layer.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = layer.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = trailMaterial;
        renderer.enabled = trailMaterial != null;
        renderer.sortingLayerID = character.sortingLayerID;
        renderer.sortingOrder = character.sortingOrder + order;
        return mesh;
    }

    private SpriteRenderer MakeSprite(string name, Sprite sprite)
    {
        var result = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        result.transform.SetParent(visualRoot.transform, false);
        result.sprite = sprite;
        result.sharedMaterial = character.sharedMaterial;
        result.sortingLayerID = character.sortingLayerID;
        result.sortingOrder = character.sortingOrder;
        return result;
    }

    private void OnEnable() => spin.HitConfirmed += OnHit;

    private void OnDisable()
    {
        spin.HitConfirmed -= OnHit;
        Hide();
    }

    private void OnHit(Vector2 point, Vector2 direction)
    {
        if (hitEffect == null) return;
        BluntHitBurst burst = Instantiate(hitEffect, point, Quaternion.identity);
        burst.Play(direction, 0.35f, character.sortingLayerID, character.sortingOrder + 12);
    }

    private void LateUpdate()
    {
        if (!spin.IsSpinning) { Hide(); return; }
        if (!showing)
        {
            previousFlip = character.flipX;
            previousEnabled = character.enabled;
            // Animator와 피격 효과는 원본을 계속 갱신하고, 회전 투영만 별도 렌더러에 적용한다.
            character.enabled = false;
            showing = true;
            elapsed = 0f;
            visualRoot.SetActive(true);
        }
        elapsed += Time.deltaTime;
        float rotation = elapsed * Mathf.Max(0.1f, turnsPerSecond) * FullTurn * (previousFlip ? -1f : 1f);
        Vector2 center = spin.Center;
        float radius = spin.AttackRadius;
        float height = movement.StandingColliderHeight;
        visualRoot.transform.SetPositionAndRotation(center, Quaternion.identity);
        Vector3 parentScale = transform.lossyScale;
        visualRoot.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
        body.sprite = spinFrames != null && spinFrames.Length > 0
            ? spinFrames[(int)(Mathf.Repeat(rotation / FullTurn, 1f) * spinFrames.Length)] : character.sprite;
        // forceRenderingOff는 피격 무적 깜빡임이 소유하므로 변경하지 않는다.
        body.enabled = previousEnabled && !character.forceRenderingOff;
        body.color = character.color;
        body.sharedMaterial = character.sharedMaterial;
        character.GetPropertyBlock(bodyProperties);
        body.SetPropertyBlock(bodyProperties);
        body.flipX = previousFlip ^ (Mathf.Cos(rotation) < 0f);
        body.flipY = character.flipY;
        body.transform.position = character.transform.position;
        // 세로축 회전에 맞춰 손에 든 기타와 몸체를 함께 반전·원근 축소한다.
        body.transform.localScale = new Vector3(Mathf.Abs(parentScale.x) * (0.45f + 0.55f * Mathf.Abs(Mathf.Cos(rotation))),
            Mathf.Abs(parentScale.y), 1f);
        body.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(rotation) * 4f);
        for (int i = 0; i < notes.Length; i++)
        {
            float angle = rotation + i * FullTurn / notes.Length;
            float orbit = radius * (0.76f + 0.16f * (i % 2));
            notes[i].transform.localPosition = new Vector3(Mathf.Cos(angle) * orbit,
                Mathf.Sin(angle) * orbit * 0.22f + (i % 3 - 1) * height * 0.24f, 0f);
            notes[i].transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(angle) * 20f);
            notes[i].sortingOrder = character.sortingOrder + (Mathf.Sin(angle) > 0f ? -3 : 3);
            ScaleToWidth(notes[i], 0.15f);
        }
        UpdateStorm(rotation, radius, height);
    }

    private void UpdateStorm(float rotation, float radius, float height)
    {
        frontTriangles.Clear();
        backTriangles.Clear();
        float appear = Mathf.SmoothStep(0f, 1f, elapsed / 0.1f);
        for (int band = 0; band < Bands; band++)
        {
            float level = (float)band / (Bands - 1);
            float orbit = radius * Mathf.Lerp(0.68f, 0.97f, Mathf.Sin(level * Mathf.PI));
            float altitude = ((level - 0.5f) * 0.95f + Mathf.Sin(rotation + band * 1.3f) * 0.035f) * height;
            Color tint = Color.Lerp(stormColor, new Color(0.95f, 0.97f, 1f, stormColor.a), band % 3 * 0.35f);
            for (int segment = 0; segment < ArcSegments; segment++)
            {
                int vertex = (band * ArcSegments + segment) * 8;
                float middleAngle = 0f;
                for (int end = 0; end < 2; end++)
                {
                    float progress = (segment + end) / (float)ArcSegments;
                    float angle = rotation + band * 1.7f - progress * 4.9f;
                    middleAngle += angle * 0.5f;
                    float taper = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(progress * Mathf.PI)), 0.65f);
                    Vector3 point = new Vector3(Mathf.Cos(angle) * orbit,
                        altitude + Mathf.Sin(angle) * orbit * 0.22f, 0f);
                    Vector3 normal = new Vector3(0.22f * Mathf.Cos(angle), Mathf.Sin(angle), 0f).normalized;
                    float width = radius * (0.035f + band % 3 * 0.009f) * taper * appear;
                    int index = vertex + end * 4;
                    vertices[index] = point + normal * width;
                    vertices[index + 1] = point + normal * (width * 0.2f);
                    vertices[index + 2] = point - normal * (width * 0.2f);
                    vertices[index + 3] = point - normal * width;
                    Color color = tint;
                    color.a *= taper * appear * (Mathf.Sin(angle) > 0f ? 0.65f : 0.9f);
                    colors[index + 1] = colors[index + 2] = color;
                    color.a = 0f;
                    colors[index] = colors[index + 3] = color;
                }
                var triangles = Mathf.Sin(middleAngle) > 0f ? backTriangles : frontTriangles;
                for (int strip = 0; strip < 3; strip++)
                {
                    int index = vertex + strip;
                    triangles.Add(index); triangles.Add(index + 4); triangles.Add(index + 1);
                    triangles.Add(index + 1); triangles.Add(index + 4); triangles.Add(index + 5);
                }
            }
        }
        UpdateMesh(frontMesh, frontTriangles);
        UpdateMesh(backMesh, backTriangles);
    }

    private void UpdateMesh(Mesh mesh, List<int> triangles)
    {
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0, false);
        mesh.RecalculateBounds();
    }

    private static void ScaleToWidth(SpriteRenderer sprite, float width)
    {
        if (sprite.sprite == null) return;
        float size = width / Mathf.Max(0.01f, sprite.sprite.bounds.size.x);
        // 부모 크기와 무관하게 공격 반지름과 같은 월드 크기로 맞춘다.
        Vector3 parentScale = sprite.transform.parent.lossyScale;
        sprite.transform.localScale = new Vector3(size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
            size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
    }

    private void Hide()
    {
        if (!showing) return;
        showing = false;
        if (character != null)
        {
            character.enabled = previousEnabled;
        }
        if (visualRoot != null) visualRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        Hide();
        if (visualRoot != null) Destroy(visualRoot);
        if (frontMesh != null) Destroy(frontMesh);
        if (backMesh != null) Destroy(backMesh);
    }
}
