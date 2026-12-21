using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(125), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerRhythmGauge), typeof(PlayerHealth))]
[RequireComponent(typeof(PlayerMovement))]
public class PlayerRhythmGaugeUI : MonoBehaviour
{
    [SerializeField] private Sprite guitarArtwork;
    [SerializeField] private Sprite dashIcon;
    [SerializeField] private Sprite cooldownPixel;
    [Tooltip("대시 쿨타임의 검은 막 투명도 (%). 0이면 불투명, 100이면 완전히 투명합니다.")]
    [SerializeField, Range(0f, 100f)] private float dashCooldownTransparency = 90f;
    [SerializeField] private Vector2 screenOffset = new Vector2(24f, 24f);
    [SerializeField, Min(1f)] private float screenWidthDivisor = 3.36f;
    [SerializeField, Min(1f)] private float screenHeightDivisor = 6.05f;
    [Header("Rhythm Aura")]
    [Tooltip("스프라이트 높이 대비 실루엣 밖으로 뻗는 전기의 폭")]
    [SerializeField, Range(0.02f, 0.075f)] private float auraWidth = 0.055f;
    [SerializeField, Range(0f, 1f)] private float auraBaseAlpha = 0.54f;
    [SerializeField, Range(0f, 1f)] private float auraMaxAlpha = 0.95f;
    [SerializeField] private int auraSortingOrderOffset = 5;
    [Header("Rhythm Movement Trail")]
    [Tooltip("캐릭터 기준 이동 트레일 시작 높이")]
    [SerializeField] private float movementTrailHeight = 0.28f;
    [Tooltip("Low부터 FEVER까지의 트레일 폭 범위")]
    [SerializeField] private Vector2 movementTrailWidth = new Vector2(0.18f, 0.62f);
    [Tooltip("Low부터 FEVER까지 트레일이 남는 시간 범위 (초)")]
    [SerializeField] private Vector2 movementTrailLifetime = new Vector2(0.10f, 0.27f);
    [Header("Rhythm Screen Edge")]
    [SerializeField, Range(0f, 1f)] private float edgeBaseAlpha = 0.38f;
    [SerializeField, Range(0f, 1f)] private float edgeMaxAlpha = 0.78f;
    [Tooltip("화면 높이 대비 가장자리에서 안쪽으로 전기가 퍼지는 최대 폭")]
    [SerializeField, Range(0.02f, 0.1f)] private float edgeWidth = 0.055f;

    private const float AuraPadding = 0.16f;
    private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
    private static readonly int FrameId = Shader.PropertyToID("_Frame");
    private static readonly int EffectId = Shader.PropertyToID("_Effect");
    private static readonly int FlowTimeId = Shader.PropertyToID("_FlowTime");
    private static readonly int EdgeTintId = Shader.PropertyToID("_EdgeTint");

    private GameObject hudRoot;
    private PlayerRhythmGauge rhythm;
    private PlayerHealth health;
    private PlayerMovement movement;
    private PlayerChordStrike chordStrike;
    private PlayerGuitarSpin guitarSpin;
    private PlayerGuitarSpinVisual spinVisual;
    private PlayerRockAndRoll rockAndRoll;
    private PlayerEffector effector;
    private TMP_Text overdriveState;
    private Image dashCooldown;
    private Image equippedPick;
    private readonly int[] equippedSkills = new int[SkillEquipment.Capacity];
    private readonly Image[] skillIcons = new Image[SkillEquipment.Capacity];
    private readonly Image[] skillCooldowns = new Image[SkillEquipment.Capacity];
    private readonly TMP_Text[] skillTimers = new TMP_Text[SkillEquipment.Capacity];
    private RectTransform hpShade;
    [SerializeField, HideInInspector] private RectTransform[] rhythmShades = new RectTransform[4];
    private SpriteRenderer playerSprite;
    private MeshRenderer auraRenderer;
    private Mesh auraMesh;
    private Material auraMaterial;
    private MaterialPropertyBlock auraProperties;
    private Sprite auraFrame;
    private Vector2 auraFrameSize;
    private Vector2 auraFrameCenter;
    private readonly Vector2[] auraUVs = new Vector2[4];
    private TrailRenderer movementTrail;
    private Material movementTrailMaterial;
    private RhythmStage? movementTrailStage;
    private Vector3 lastTrailPosition;
    private GameObject edgeOverlayRoot;
    private RawImage edgeOverlayImage;
    private Material edgeMaterial;

    private void Awake()
    {
        rhythm = GetComponent<PlayerRhythmGauge>();
        health = GetComponent<PlayerHealth>();
        movement = GetComponent<PlayerMovement>();
        chordStrike = GetComponent<PlayerChordStrike>();
        guitarSpin = GetComponent<PlayerGuitarSpin>();
        spinVisual = GetComponent<PlayerGuitarSpinVisual>();
        rockAndRoll = GetComponent<PlayerRockAndRoll>();
        effector = GetComponent<PlayerEffector>();
        playerSprite = GetComponent<SpriteRenderer>();
        var trailMaterial = Resources.Load<Material>("RhythmElectricTrail");
        if (trailMaterial != null && trailMaterial.shader != null)
        {
            BuildAura(trailMaterial.shader);
            BuildMovementTrail(trailMaterial);
            BuildEdgeOverlay(trailMaterial.shader);
        }
    }

    private void OnEnable()
    {
        if (hudRoot == null || hpShade == null || equippedPick == null || rhythmShades[0] == null || skillIcons[0] == null)
        {
            if (hudRoot != null) Destroy(hudRoot);
            Build();
        }
        hudRoot.SetActive(true);
        if (edgeOverlayRoot != null) edgeOverlayRoot.SetActive(true);
        rhythm.Changed += RefreshRhythm;
        health.HealthChanged += RefreshHealth;
        EffectorEquipment.Changed += RefreshEquipment;
        SkillEquipment.Changed += RefreshEquipment;
        RefreshEquipment();
        RefreshRhythm();
        RefreshHealth();
        RefreshElectricity();
    }

    private void LateUpdate()
    {
        if (overdriveState != null)
        {
            bool overdriveReady = effector != null && effector.IsOverdriveReady;
            bool labOverdriveReady = PlayerEffector.LabOverdriveEnabled && overdriveReady;
            overdriveState.enabled = effector != null && (labOverdriveReady || EffectorEquipment.HasOverdrive);
            if (labOverdriveReady) overdriveState.text = "상시 강화";
            else if (overdriveState.enabled) overdriveState.text = overdriveReady ? "강화 준비" : effector.OverdriveUses + " / " + effector.OverdriveRequiredUses;
        }
        RefreshCooldowns();
        RefreshElectricity();
    }

    private void RefreshCooldowns()
    {
        dashCooldown.color = new Color(0f, 0f, 0f, 1f - dashCooldownTransparency / 100f);
        dashCooldown.fillAmount = movement.SlideCooldownFraction;
        for (int slot = 0; slot < equippedSkills.Length; slot++)
        {
            int skill = equippedSkills[slot];
            float remaining = 0f, fraction = 0f;
            if (skill == SkillEquipment.GuitarSpin && guitarSpin != null)
            {
                remaining = guitarSpin.CooldownRemaining;
                fraction = guitarSpin.CooldownFraction;
            }
            else if (skill == SkillEquipment.RockAndRoll && rockAndRoll != null)
            {
                remaining = rockAndRoll.CooldownRemaining;
                fraction = rockAndRoll.CooldownFraction;
            }
            else if ((skill == SkillEquipment.ChordStrike || skill == SkillEquipment.AirShot) && chordStrike != null)
            {
                bool downward = skill == SkillEquipment.AirShot;
                remaining = chordStrike.GetCooldownRemaining(downward);
                fraction = chordStrike.GetCooldownFraction(downward);
            }
            skillCooldowns[slot].fillAmount = fraction;
            skillTimers[slot].enabled = remaining > 0f;
            if (remaining > 0f) skillTimers[slot].SetText("{0:1}", Mathf.Ceil(remaining * 10f) / 10f);
        }
    }

    private void OnDisable()
    {
        rhythm.Changed -= RefreshRhythm;
        health.HealthChanged -= RefreshHealth;
        EffectorEquipment.Changed -= RefreshEquipment;
        SkillEquipment.Changed -= RefreshEquipment;
        if (hudRoot != null) hudRoot.SetActive(false);
        if (auraRenderer != null) auraRenderer.enabled = false;
        if (edgeOverlayRoot != null) edgeOverlayRoot.SetActive(false);
        StopMovementTrail();
    }

    private void OnDestroy()
    {
        if (hudRoot != null) Destroy(hudRoot);
        if (auraRenderer != null) Destroy(auraRenderer.gameObject);
        if (auraMesh != null) Destroy(auraMesh);
        if (auraMaterial != null) Destroy(auraMaterial);
        if (movementTrail != null) Destroy(movementTrail.gameObject);
        if (movementTrailMaterial != null) Destroy(movementTrailMaterial);
        if (edgeOverlayRoot != null) Destroy(edgeOverlayRoot);
        if (edgeMaterial != null) Destroy(edgeMaterial);
    }

    private void Build()
    {
        hudRoot = new GameObject("Player Guitar HUD", typeof(Canvas), typeof(CanvasScaler));
        var canvas = hudRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = hudRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var guitar = CreateImage("Guitar", hudRoot.transform);
        guitar.sprite = guitarArtwork;
        var rect = guitar.rectTransform;
        rect.anchorMin = rect.pivot = Vector2.zero;
        rect.anchorMax = new Vector2(1f / screenWidthDivisor, 1f / screenHeightDivisor);
        rect.offsetMin = rect.offsetMax = screenOffset;

        equippedPick = CreateImage("Equipped Effector", rect);
        equippedPick.preserveAspect = true;
        equippedPick.rectTransform.anchorMin = equippedPick.rectTransform.anchorMax = new Vector2(1f, .5f);
        equippedPick.rectTransform.pivot = new Vector2(0f, .5f);
        equippedPick.rectTransform.anchoredPosition = new Vector2(16f, 0f);
        equippedPick.rectTransform.sizeDelta = new Vector2(90f, 90f);

        var icon = CreateImage("Dash", rect);
        icon.sprite = dashIcon;
        icon.preserveAspect = true;
        PlaceOnArtwork(icon.rectTransform, new RectInt(245, 44, 46, 46));

        dashCooldown = CreateImage("Dash Cooldown", rect);
        dashCooldown.sprite = cooldownPixel;
        dashCooldown.type = Image.Type.Filled;
        dashCooldown.fillMethod = Image.FillMethod.Radial360;
        dashCooldown.fillOrigin = (int)Image.Origin360.Top;
        // As the counterclockwise remainder shrinks, the icon is revealed clockwise.
        dashCooldown.fillClockwise = false;
        PlaceOnArtwork(dashCooldown.rectTransform, new RectInt(241, 40, 54, 54));

        var font = Resources.Load<TMP_FontAsset>("Effector/EffectorFont");
        overdriveState = new GameObject("Overdrive State", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        overdriveState.transform.SetParent(equippedPick.transform, false);
        overdriveState.font = font;
        overdriveState.fontSize = 20;
        overdriveState.alignment = TextAlignmentOptions.Center;
        overdriveState.color = EffectorEquipment.Tint(EffectorEquipment.OverdriveId);
        overdriveState.raycastTarget = false;
        var stateRect = overdriveState.rectTransform;
        stateRect.anchorMin = new Vector2(0f, 0f);
        stateRect.anchorMax = new Vector2(1f, 0f);
        stateRect.pivot = new Vector2(0.5f, 1f);
        stateRect.anchoredPosition = Vector2.zero;
        stateRect.sizeDelta = new Vector2(30f, 28f);
        for (int slot = 0; slot < skillIcons.Length; slot++)
        {
            int x = 320 + 75 * slot;
            skillIcons[slot] = CreateImage("Skill " + SkillEquipment.SlotKey(slot), rect);
            skillIcons[slot].preserveAspect = true;
            PlaceOnArtwork(skillIcons[slot].rectTransform, new RectInt(x, 44, 46, 46));

            var cooldown = CreateImage("Skill Cooldown " + SkillEquipment.SlotKey(slot), rect);
            cooldown.sprite = cooldownPixel;
            cooldown.color = new Color(0f, 0f, 0f, 0.75f);
            cooldown.type = Image.Type.Filled;
            cooldown.fillMethod = Image.FillMethod.Radial360;
            cooldown.fillOrigin = (int)Image.Origin360.Top;
            cooldown.fillClockwise = false;
            PlaceOnArtwork(cooldown.rectTransform, new RectInt(x - 4, 40, 54, 54));
            skillCooldowns[slot] = cooldown;

            skillTimers[slot] = CreateLabel("Skill Timer " + SkillEquipment.SlotKey(slot), rect, font,
                new RectInt(x, 44, 46, 46), 22f);
            var key = CreateLabel("Skill Key " + SkillEquipment.SlotKey(slot), rect, font,
                new RectInt(x + 34, 77, 12, 14), 14f);
            key.text = SkillEquipment.SlotKey(slot);
        }

        // Bounds of the illuminated pixels, in upper-left artwork coordinates.
        hpShade = CreateShade("HP", rect, new RectInt(193, 103, 300, 18));
        for (int i = 0; i < rhythmShades.Length; i++)
            rhythmShades[i] = CreateShade("Rhythm " + (i + 1), rect, new RectInt(58 + 30 * i, 60, 30, 29));
    }

    private void BuildAura(Shader shader)
    {
        auraMaterial = new Material(shader);
        auraMaterial.EnableKeyword("RHYTHM_AURA");
        auraProperties = new MaterialPropertyBlock();
        auraMesh = new Mesh { name = "Rhythm Aura Quad" };
        auraMesh.MarkDynamic();
        auraMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f),
            new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f)
        };
        auraMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };

        var root = new GameObject("Rhythm Electric Aura", typeof(MeshFilter), typeof(MeshRenderer));
        root.layer = gameObject.layer;
        root.transform.SetParent(transform, false);
        root.GetComponent<MeshFilter>().sharedMesh = auraMesh;
        auraRenderer = root.GetComponent<MeshRenderer>();
        auraRenderer.sharedMaterial = auraMaterial;
        auraRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        auraRenderer.receiveShadows = false;
        auraRenderer.enabled = false;
    }

    private void BuildMovementTrail(Material material)
    {
        var root = new GameObject("Rhythm Movement Trail", typeof(TrailRenderer));
        root.layer = gameObject.layer;
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.up * movementTrailHeight;
        movementTrail = root.GetComponent<TrailRenderer>();
        movementTrailMaterial = new Material(material);
        movementTrailMaterial.EnableKeyword("RHYTHM_WAKE");
        movementTrail.sharedMaterial = movementTrailMaterial;
        movementTrail.alignment = LineAlignment.View;
        movementTrail.textureMode = LineTextureMode.Stretch;
        movementTrail.minVertexDistance = 0.045f;
        movementTrail.numCornerVertices = 2;
        movementTrail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
        movementTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        movementTrail.receiveShadows = false;
        StopMovementTrail();
    }

    private void BuildEdgeOverlay(Shader shader)
    {
        edgeMaterial = new Material(shader);
        edgeMaterial.EnableKeyword("RHYTHM_EDGE");
        edgeMaterial.SetFloat("_DepthTest", (float)UnityEngine.Rendering.CompareFunction.Always);
        edgeOverlayRoot = new GameObject("Rhythm Edge Overlay", typeof(RectTransform), typeof(Canvas));
        var canvas = edgeOverlayRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 49;

        edgeOverlayImage = new GameObject("Electric Edges", typeof(RectTransform), typeof(RawImage))
            .GetComponent<RawImage>();
        edgeOverlayImage.transform.SetParent(edgeOverlayRoot.transform, false);
        edgeOverlayImage.material = edgeMaterial;
        edgeOverlayImage.raycastTarget = false;
        edgeOverlayImage.rectTransform.anchorMin = Vector2.zero;
        edgeOverlayImage.rectTransform.anchorMax = Vector2.one;
        edgeOverlayImage.rectTransform.offsetMin = edgeOverlayImage.rectTransform.offsetMax = Vector2.zero;
        edgeOverlayImage.enabled = false;
    }

    private static Image CreateImage(string name, Transform parent)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text CreateLabel(string name, Transform parent, TMP_FontAsset font, RectInt pixels, float size)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        label.transform.SetParent(parent, false);
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.outlineColor = Color.black;
        label.outlineWidth = 0.25f;
        label.raycastTarget = false;
        PlaceOnArtwork(label.rectTransform, pixels);
        return label;
    }

    private static RectTransform CreateShade(string name, Transform parent, RectInt pixels)
    {
        var region = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        region.SetParent(parent, false);
        PlaceOnArtwork(region, pixels);

        var shade = CreateImage("Unlit", region);
        shade.color = new Color32(13, 10, 13, 246);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        return shade.rectTransform;
    }

    private static void PlaceOnArtwork(RectTransform region, RectInt pixels)
    {
        region.anchorMin = new Vector2(pixels.xMin / 571f, 1f - pixels.yMax / 179f);
        region.anchorMax = new Vector2(pixels.xMax / 571f, 1f - pixels.yMin / 179f);
        region.offsetMin = region.offsetMax = Vector2.zero;
    }

    private void RefreshHealth() => ShowCharge(hpShade, health.CurrentHealth / health.MaxHealth);

    private void RefreshEquipment()
    {
        if (edgeMaterial != null)
            edgeMaterial.SetColor(EdgeTintId, EffectorEquipment.EquippedPedalColor ?? Color.clear);

        if (equippedPick != null)
        {
            equippedPick.enabled = EffectorEquipment.HasEffector;
            equippedPick.sprite = EffectorEquipment.Icon(EffectorEquipment.EquippedId);
        }
        for (int slot = 0; slot < skillIcons.Length; slot++)
        {
            int skill = equippedSkills[slot] = SkillEquipment.AtSlot(slot);
            skillIcons[slot].sprite = skill >= 0 ? SkillEquipment.Icon(skill) : null;
            skillIcons[slot].enabled = skill >= 0;
        }
        RefreshCooldowns();
    }

    private void RefreshRhythm()
    {
        float charge = rhythm.CurrentGauge / PlayerRhythmGauge.StageWidth;
        for (int i = 0; i < rhythmShades.Length; i++)
            ShowCharge(rhythmShades[i], charge - i);
    }

    private void RefreshElectricity()
    {
        if (edgeOverlayImage == null) return;

        RhythmStage stage = rhythm.Stage;
        float flowTime = Time.unscaledTime;
        bool alive = !health.IsDead;
        edgeOverlayImage.enabled = alive && stage >= RhythmStage.High;
        if (edgeOverlayImage.enabled)
        {
            float strength = Mathf.InverseLerp(
                PlayerRhythmGauge.StageWidth * 2f, PlayerRhythmGauge.MaximumGauge, rhythm.CurrentGauge);
            float width = edgeWidth * Mathf.Lerp(0.67f, 1f, strength);
            edgeMaterial.SetVector(EffectId, new Vector4(width, strength,
                Mathf.Lerp(edgeBaseAlpha, edgeMaxAlpha, strength), 0f));
            edgeMaterial.SetFloat(FlowTimeId, flowTime);
        }

        var body = spinVisual != null ? spinVisual.BodyRenderer : playerSprite;
        var aimingBody = chordStrike != null ? chordStrike.AimRenderer : null;
        if (aimingBody != null && aimingBody.enabled) body = aimingBody;
        bool bodyVisible = alive && body != null && body.enabled && !body.forceRenderingOff && body.sprite != null;
        bool showAura = bodyVisible && stage >= RhythmStage.Normal;
        if (showAura) RefreshAura(body, flowTime);
        auraRenderer.enabled = showAura;

        if (bodyVisible && rhythm.CurrentGauge > 0f)
            RefreshMovementTrail(body, stage);
        else
            StopMovementTrail();
    }

    private void RefreshAura(SpriteRenderer body, float flowTime)
    {
        Sprite frame = body.sprite;
        if (auraFrame != frame)
        {
            auraFrame = frame;
            Rect rect = frame.rect;
            auraFrameSize = rect.size / frame.pixelsPerUnit;
            auraFrameCenter = (rect.size * 0.5f - frame.pivot) / frame.pixelsPerUnit;
            Texture2D texture = frame.texture;
            auraProperties.SetTexture(MainTextureId, texture);
            // 현재 프레임 안에서만 샘플링해 스프라이트 시트의 이웃 포즈가 비치지 않게 함.
            auraProperties.SetVector(FrameId, new Vector4(rect.xMin / texture.width, rect.yMin / texture.height,
                rect.xMax / texture.width, rect.yMax / texture.height));
            float xPadding = AuraPadding * auraFrameSize.y / auraFrameSize.x;
            auraUVs[0] = new Vector2(-xPadding, -AuraPadding);
            auraUVs[1] = new Vector2(-xPadding, 1f + AuraPadding);
            auraUVs[2] = new Vector2(1f + xPadding, 1f + AuraPadding);
            auraUVs[3] = new Vector2(1f + xPadding, -AuraPadding);
            auraMesh.uv = auraUVs;
        }

        Transform aura = auraRenderer.transform;
        if (aura.parent != body.transform) aura.SetParent(body.transform, false);
        var flip = new Vector2(body.flipX ? -1f : 1f, body.flipY ? -1f : 1f);
        aura.localPosition = Vector2.Scale(auraFrameCenter, flip);
        Vector2 paddedSize = auraFrameSize + Vector2.one * (auraFrameSize.y * AuraPadding * 2f);
        Vector2 scale = Vector2.Scale(paddedSize, flip);
        aura.localScale = new Vector3(scale.x, scale.y, 1f);
        auraRenderer.sortingLayerID = body.sortingLayerID;
        auraRenderer.sortingOrder = body.sortingOrder + auraSortingOrderOffset;

        float strength = Mathf.InverseLerp(PlayerRhythmGauge.StageWidth,
            PlayerRhythmGauge.MaximumGauge, rhythm.CurrentGauge);
        float radius = auraWidth * Mathf.Lerp(0.64f, 1.12f, strength);
        float opacity = Mathf.Lerp(auraBaseAlpha, auraMaxAlpha, strength) * body.color.a;
        auraProperties.SetVector(EffectId, new Vector4(auraFrameSize.x / auraFrameSize.y, radius, opacity, 0f));
        auraProperties.SetFloat(FlowTimeId, flowTime);
        auraRenderer.SetPropertyBlock(auraProperties);
    }

    private void RefreshMovementTrail(SpriteRenderer body, RhythmStage stage)
    {
        if (!movementTrail.emitting) lastTrailPosition = movementTrail.transform.position;
        Vector3 position = movementTrail.transform.position;
        if ((position - lastTrailPosition).sqrMagnitude > 9f) movementTrail.Clear();
        lastTrailPosition = position;

        if (movementTrailStage != stage)
        {
            movementTrailStage = stage;
            float strength = (int)stage / (float)RhythmStage.Fever;
            movementTrail.widthMultiplier = Mathf.Lerp(movementTrailWidth.x, movementTrailWidth.y, strength);
            movementTrail.time = Mathf.Lerp(movementTrailLifetime.x, movementTrailLifetime.y, strength);
            movementTrail.startColor = Color.Lerp(new Color(0.78f, 0.025f, 0.06f, 0.34f),
                new Color(1f, 0.28f, 0.24f, 0.94f), strength);
            movementTrail.endColor = new Color(0.58f, 0.014f, 0.045f, 0f);
        }
        movementTrail.sortingLayerID = body.sortingLayerID;
        movementTrail.sortingOrder = body.sortingOrder - 1;
        movementTrail.enabled = true;
        movementTrail.emitting = true;
    }

    private void StopMovementTrail()
    {
        if (movementTrail == null || !movementTrail.enabled) return;
        movementTrail.emitting = false;
        movementTrail.Clear();
        movementTrail.enabled = false;
    }

    private static void ShowCharge(RectTransform shade, float fraction)
    {
        if (shade == null) return;
        shade.anchorMin = new Vector2(Mathf.Clamp01(fraction), 0f);
    }
}
