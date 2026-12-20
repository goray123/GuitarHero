using UnityEngine;

[DefaultExecutionOrder(150), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAttack), typeof(SpriteRenderer))]
public sealed class PlayerAttackTrail : MonoBehaviour
{
    [SerializeField] private Material trailMaterial;
    [SerializeField] private Color basicColor = new Color(0.89f, 0.025f, 0.065f, 0.80f);
    [SerializeField] private Color thirdColor = new Color(1f, 0.07f, 0.075f, 0.91f);
    [Tooltip("Low부터 FEVER까지의 공격 트레일 길이 배율 범위")]
    [SerializeField] private Vector2 rhythmReach = new Vector2(1f, 1.22f);
    [Tooltip("Low부터 FEVER까지의 공격 트레일 폭 배율 범위")]
    [SerializeField] private Vector2 rhythmWidth = new Vector2(0.82f, 1.65f);
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.07f;
    [Tooltip("일반 콤보의 휘두르기 끝에서 트레일이 사라지는 시간")]
    [SerializeField, Min(0.01f)] private float comboFadeDuration = 0.11f;
    [SerializeField, Min(0.01f)] private float hitPulseDuration = 0.045f;
    [Tooltip("3타가 명중했을 때 트레일이 밝아졌다 돌아오는 실제 시간")]
    [SerializeField, Min(0.01f)] private float thirdHitPulseDuration = 0.085f;
    [SerializeField] private int sortingOrderOffset = 4;

    private const int Segments = 32;
    private static readonly float[] Radii = { 0.2f, 0.55f, 0.82f, 0.96f, 1f };
    private static readonly float[] Opacities = { 0f, 0.72f, 1f, 0.58f, 0f };
    // Bézier curves in player-local space, traced along the guitar body in each swing.
    private static readonly Vector2[][] SweepPaths =
    {
        new[] { new Vector2(-0.40f, 0.47f), new Vector2(0.31f, 1.22f), new Vector2(1.23f, 0.63f), new Vector2(0.91f, -0.56f) },
        new[] { new Vector2(-0.30f, -0.78f), new Vector2(0.40f, -0.72f), new Vector2(1.49f, -0.44f), new Vector2(0.76f, -0.04f) },
        new[] { new Vector2(-0.15f, 0.90f), new Vector2(0.52f, 1.02f), new Vector2(1.10f, 0.12f), new Vector2(0.87f, -0.79f) }
    };
    private readonly Vector3[] vertices = new Vector3[(Segments + 1) * Radii.Length];
    private readonly Color[] colors = new Color[(Segments + 1) * Radii.Length];
    private PlayerAttack attack;
    private PlayerRhythmGauge rhythm;
    private SpriteRenderer playerSprite;
    private Mesh mesh;
    private MeshRenderer trailRenderer;
    private BoxCollider2D hitbox;
    private Color swingColor;
    private float fadeStartedAt;
    private float fadeTime;
    private float pulseTime;
    private float fadeStartProgress;
    private double pulseStartedAt = double.NegativeInfinity;
    private bool directionalSwing;
    private bool playing;

    // 잔상은 완성된 휘두르기 모양을 시간차로 복사.
    public Mesh TrailMesh => mesh;
    public MeshRenderer TrailRenderer => trailRenderer;

    private void Awake()
    {
        attack = GetComponent<PlayerAttack>();
        rhythm = GetComponent<PlayerRhythmGauge>();
        playerSprite = GetComponent<SpriteRenderer>();
        var child = new GameObject("Attack Trail", typeof(MeshFilter), typeof(MeshRenderer));
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);
        mesh = new Mesh { name = "Player Attack Trail" };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.colors = colors;
        var uv = new Vector2[vertices.Length];
        for (int ring = 0; ring < Radii.Length; ring++)
        for (int segment = 0; segment <= Segments; segment++)
            uv[ring * (Segments + 1) + segment] = new Vector2(segment / (float)Segments,
                Mathf.InverseLerp(Radii[0], Radii[Radii.Length - 1], Radii[ring]));
        mesh.uv = uv;
        var triangles = new int[Segments * (Radii.Length - 1) * 6];
        int index = 0;
        for (int ring = 0; ring < Radii.Length - 1; ring++)
        for (int segment = 0; segment < Segments; segment++)
        {
            int a = ring * (Segments + 1) + segment;
            int b = a + Segments + 1;
            triangles[index++] = a;
            triangles[index++] = b;
            triangles[index++] = a + 1;
            triangles[index++] = a + 1;
            triangles[index++] = b;
            triangles[index++] = b + 1;
        }
        mesh.triangles = triangles;
        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        trailRenderer = child.GetComponent<MeshRenderer>();
        trailRenderer.sharedMaterial = trailMaterial;
        trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trailRenderer.receiveShadows = false;
        trailRenderer.enabled = false;
    }

    private void OnEnable()
    {
        attack.SwingStarted += OnSwing;
        attack.HitConfirmed += OnHit;
    }

    private void OnDisable()
    {
        attack.SwingStarted -= OnSwing;
        attack.HitConfirmed -= OnHit;
        Hide();
    }

    private void OnSwing(int comboStep)
    {
        hitbox = attack.CurrentAttackHitbox;
        if (hitbox == null || trailMaterial == null)
        {
            Hide();
            return;
        }
        directionalSwing = comboStep == 0;
        trailRenderer.sharedMaterial = trailMaterial;
        trailRenderer.transform.SetParent(directionalSwing ? hitbox.transform : transform, false);
        trailRenderer.transform.localPosition = directionalSwing ? (Vector3)hitbox.offset : Vector3.zero;
        trailRenderer.transform.localScale =
            !directionalSwing && playerSprite.flipX ? new Vector3(-1f, 1f, 1f) : Vector3.one;
        // 휘두르기 도중 게이지가 경계를 넘어도 궤적이 갑자기 커지지 않게 시작 단계 사용.
        float strength = rhythm != null ? (int)rhythm.Stage / (float)RhythmStage.Fever : 0f;
        float reach = Mathf.Lerp(rhythmReach.x, rhythmReach.y, strength);
        float width = Mathf.Lerp(rhythmWidth.x, rhythmWidth.y, strength);
        if (directionalSwing)
            BuildDirectionalSweep(attack.SwingDirection.y, reach, width);
        else
            BuildGuitarSweep(comboStep, reach, width);

        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        swingColor = comboStep == 3 ? thirdColor : basicColor;
        swingColor = Color.Lerp(swingColor, new Color(1f, 0.34f, 0.27f, 1f), strength * 0.72f);
        swingColor.a *= Mathf.Lerp(0.69f, 1f, strength);
        fadeStartedAt = float.PositiveInfinity;
        fadeTime = (directionalSwing ? fadeDuration : comboFadeDuration) / attack.CurrentAttackSpeedMultiplier;
        fadeStartProgress = comboStep == 1 || comboStep == 2 ? 0.9f : 1f;
        pulseTime = comboStep == 3 ? thirdHitPulseDuration : hitPulseDuration;
        pulseStartedAt = double.NegativeInfinity;
        playing = true;
        LateUpdate();
    }

    private void BuildDirectionalSweep(float direction, float reach, float width)
    {
        float innerRadius = 1f - Mathf.Min(0.92f, width * 0.54f);
        for (int ring = 0; ring < Radii.Length; ring++)
        for (int segment = 0; segment <= Segments; segment++)
        {
            float angle = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, segment / (float)Segments);
            float radius = Mathf.Lerp(innerRadius, 1f, Mathf.InverseLerp(Radii[0], 1f, Radii[ring]));
            float x = -1f + 2f * radius * Mathf.Cos(angle);
            float y = radius * Mathf.Sin(angle);
            vertices[ring * (Segments + 1) + segment] = Vector2.Scale(
                new Vector2(-direction * y, direction * x), hitbox.size * (0.5f * reach));
        }
    }

    private void BuildGuitarSweep(int comboStep, float reach, float widthScale)
    {
        Vector2[] path = SweepPaths[comboStep - 1];
        float maxWidth = comboStep == 3 ? 0.47f : comboStep == 2 ? 0.29f : 0.38f;
        for (int segment = 0; segment <= Segments; segment++)
        {
            float t = segment / (float)Segments;
            Vector2 a = Vector2.Lerp(path[0], path[1], t);
            Vector2 b = Vector2.Lerp(path[1], path[2], t);
            Vector2 c = Vector2.Lerp(path[2], path[3], t);
            Vector2 inner = Vector2.Lerp(a, b, t);
            Vector2 outer = Vector2.Lerp(b, c, t);
            Vector2 point = Vector2.Lerp(inner, outer, t);
            Vector2 tangent = (outer - inner).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            if (comboStep == 2) normal = -normal;

            float taper = Mathf.SmoothStep(0f, 1f, t / 0.38f) *
                (1f - Mathf.SmoothStep(0f, 1f, (t - 0.81f) / 0.19f));
            float width = maxWidth * Mathf.Lerp(0.04f, 1f, taper) * widthScale;
            for (int ring = 0; ring < Radii.Length; ring++)
                vertices[ring * (Segments + 1) + segment] =
                    point * reach + normal * (Radii[ring] - 0.82f) * width / 0.8f;
        }
    }

    private void OnHit(Vector2 point, Vector2 direction, int comboStep)
    {
        if (playing) pulseStartedAt = Time.unscaledTimeAsDouble;
    }

    private void LateUpdate()
    {
        if (!playing) return;
        if (!attack.isActiveAndEnabled || !attack.IsAttacking || attack.CurrentAttackHitbox != hitbox)
        {
            Hide();
            return;
        }
        float progress = attack.SwingProgress;
        if (progress >= fadeStartProgress && float.IsPositiveInfinity(fadeStartedAt))
            fadeStartedAt = Time.time;
        float fade = Mathf.Clamp01((Time.time - fadeStartedAt) / Mathf.Max(0.01f, fadeTime));
        float opacity = directionalSwing ? 1f - fade : 1f - Mathf.SmoothStep(0f, 1f, fade);
        // The sweep freezes with the pose; its brief impact pulse finishes in real time.
        float pulse = 1f - Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - pulseStartedAt) / Mathf.Max(0.01f, pulseTime));
        float head = directionalSwing ? progress : Mathf.Lerp(0.06f, 1.03f, progress);
        Color impactColor = new Color(1f, 0.79f, 0.73f, 1f);
        for (int ring = 0; ring < Radii.Length; ring++)
        for (int segment = 0; segment <= Segments; segment++)
        {
            float position = segment / (float)Segments;
            float taper = Mathf.Clamp01(Mathf.Min(position, 1f - position) * 8f);
            float sweep = 0.5f + 0.5f * (1f - Mathf.Clamp01(Mathf.Abs(position - head) * 3f));
            float reveal = directionalSwing ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (position - head) / 0.08f);
            float brightEdge = directionalSwing ? 0f : Mathf.Clamp01((Radii[ring] - 0.78f) * 2f) * sweep;
            Color color = Color.Lerp(Color.Lerp(swingColor, impactColor, brightEdge), impactColor, pulse);
            color.a = Opacities[ring] * taper * reveal * Mathf.Lerp(swingColor.a * sweep * opacity, 0.95f, pulse);
            colors[ring * (Segments + 1) + segment] = color;
        }
        mesh.colors = colors;
        trailRenderer.sortingLayerID = playerSprite.sortingLayerID;
        trailRenderer.sortingOrder = playerSprite.sortingOrder + sortingOrderOffset;
        trailRenderer.enabled = (opacity > 0f || pulse > 0f) && playerSprite.enabled && !playerSprite.forceRenderingOff;
    }

    private void Hide()
    {
        playing = false;
        if (trailRenderer != null) trailRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (trailRenderer != null) Destroy(trailRenderer.gameObject);
        if (mesh != null) Destroy(mesh);
    }
}
