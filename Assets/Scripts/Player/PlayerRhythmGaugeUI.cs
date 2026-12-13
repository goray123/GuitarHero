using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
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
    [SerializeField, Range(0.5f, 2f)] private float characterSizeMultiplier = 1f;
    [SerializeField, Range(0f, 1f)] private float auraBaseAlpha = 0.08f;
    [SerializeField, Range(0f, 1f)] private float auraMaxAlpha = 0.55f;
    [SerializeField, Min(0f)] private float auraPulseSpeed = 2.2f;
    [SerializeField, Range(0f, 0.25f)] private float auraPulseAmount = 0.06f;
    [SerializeField] private float auraHeightOffset = 0.15f;
    [SerializeField] private int auraSortingOrderOffset = 5;
    [Header("Rhythm Aura Ghost")]
    [SerializeField, Min(2)] private int ghostCount = 7;
    [SerializeField, Range(0.02f, 0.25f)] private float ghostInterval = 0.04f;
    [SerializeField, Range(0f, 1f)] private float ghostBaseAlpha = 0.58f;
    [SerializeField, Range(0f, 1.5f)] private float ghostFade = 0.95f;
    [Header("Rhythm Screen Edge")]
    [SerializeField, Range(0f, 1f)] private float edgeBaseAlpha = 0.12f;
    [SerializeField, Range(0f, 1f)] private float edgeMaxAlpha = 0.48f;
    [Tooltip("가장자리에서 화면 안쪽으로 효과가 퍼지는 폭 비율")]
    [SerializeField, Range(0.02f, 0.5f)] private float edgeWidth = 0.08f;
    [SerializeField, Min(0f)] private float edgePulseSpeed = 2.8f;
    [SerializeField, Range(0f, 0.25f)] private float edgePulseAmount = 0.08f;

    private GameObject hudRoot;
    private PlayerRhythmGauge rhythm;
    private PlayerHealth health;
    private PlayerMovement movement;
    private PlayerChordStrike chordStrike;
    private PlayerGuitarSpin guitarSpin;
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
    private GameObject auraRoot;
    private SpriteRenderer auraRenderer;
    private Texture2D auraTexture;
    private Sprite auraSprite;
    private SpriteRenderer[] ghostRenderers;
    private GameObject[] ghostRoots;
    private Vector3[] ghostPositions;
    private float nextGhostTime;
    private GameObject edgeOverlayRoot;
    private RawImage edgeOverlayImage;
    private Texture2D edgeOverlayTexture;

    private void Awake()
    {
        rhythm = GetComponent<PlayerRhythmGauge>();
        health = GetComponent<PlayerHealth>();
        movement = GetComponent<PlayerMovement>();
        chordStrike = GetComponent<PlayerChordStrike>();
        guitarSpin = GetComponent<PlayerGuitarSpin>();
        rockAndRoll = GetComponent<PlayerRockAndRoll>();
        effector = GetComponent<PlayerEffector>();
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
        if (auraRoot != null) auraRoot.SetActive(true);
        RefreshAuraGhost();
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
        RefreshAura();
        RefreshAuraGhost();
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
        if (auraRoot != null) auraRoot.SetActive(false);
        if (edgeOverlayRoot != null) edgeOverlayRoot.SetActive(false);
        SetGhostVisible(false);
    }

    private void OnDestroy()
    {
        if (hudRoot != null) Destroy(hudRoot);
        if (auraRoot != null) Destroy(auraRoot);
        if (auraSprite != null) Destroy(auraSprite);
        if (auraTexture != null) Destroy(auraTexture);
        if (edgeOverlayRoot != null) Destroy(edgeOverlayRoot);
        if (edgeOverlayTexture != null) Destroy(edgeOverlayTexture);
        if (ghostRoots != null)
        {
            for (int i = 0; i < ghostRoots.Length; i++)
            {
                if (ghostRoots[i] != null) Destroy(ghostRoots[i]);
            }
        }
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

        BuildAura();
        BuildEdgeOverlay();
    }

    private void BuildAura()
    {
        const int size = 128;
        auraTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Rhythm Rainbow Aura",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            if (radius > 0.56f)
            {
                pixels[y * size + x] = new Color32(0, 0, 0, 0);
                continue;
            }
            float disk = 1f - Mathf.SmoothStep(0.50f, 0.56f, radius);
            float ring = Mathf.SmoothStep(0.40f, 0.46f, radius)
                         * (1f - Mathf.SmoothStep(0.50f, 0.56f, radius));
            float alpha = Mathf.Clamp01(disk * 0.12f + ring * 0.88f);
            float hue = Mathf.Repeat(Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 0.5f, 1f);
            Color rainbow = Color.HSVToRGB(hue, 0.85f, 1f);
            pixels[y * size + x] = new Color32(
                (byte)Mathf.RoundToInt(rainbow.r * 255f),
                (byte)Mathf.RoundToInt(rainbow.g * 255f),
                (byte)Mathf.RoundToInt(rainbow.b * 255f),
                (byte)Mathf.RoundToInt(alpha * 255f));
        }
        auraTexture.SetPixels32(pixels);
        auraTexture.Apply(false, true);

        auraSprite = Sprite.Create(auraTexture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, size);
        auraSprite.name = "Rhythm Rainbow Aura Sprite";

        auraRoot = new GameObject("Rhythm Aura");
        auraRoot.layer = gameObject.layer;
        auraRoot.transform.SetParent(transform, false);
        auraRoot.transform.localPosition = Vector3.up * auraHeightOffset;
        auraRenderer = auraRoot.AddComponent<SpriteRenderer>();
        auraRenderer.sprite = auraSprite;

        var playerSprite = GetComponent<SpriteRenderer>();
        if (playerSprite != null)
        {
            auraRenderer.sortingLayerID = playerSprite.sortingLayerID;
            auraRenderer.sortingOrder = playerSprite.sortingOrder + auraSortingOrderOffset;
        }
        auraRenderer.enabled = false;

        ghostRoots = new GameObject[ghostCount];
        ghostRenderers = new SpriteRenderer[ghostCount];
        ghostPositions = new Vector3[ghostCount];
        var ghostPlayerSprite = GetComponent<SpriteRenderer>();
        for (int i = 0; i < ghostCount; i++)
        {
            ghostRoots[i] = new GameObject("Rhythm Aura Ghost " + (i + 1));
            ghostRoots[i].layer = gameObject.layer;
            ghostRoots[i].transform.SetParent(transform, false);
            ghostRoots[i].transform.localPosition = Vector3.up * auraHeightOffset;
            ghostRenderers[i] = ghostRoots[i].AddComponent<SpriteRenderer>();
            ghostRenderers[i].sprite = auraSprite;
            ghostPositions[i] = ghostRoots[i].transform.position;
            ghostRenderers[i].enabled = false;
            if (ghostPlayerSprite != null)
            {
                ghostRenderers[i].sortingLayerID = ghostPlayerSprite.sortingLayerID;
                ghostRenderers[i].sortingOrder = ghostPlayerSprite.sortingOrder + auraSortingOrderOffset - i - 1;
            }
        }
    }

    private void BuildEdgeOverlay()
    {
        const int size = 128;
        edgeOverlayTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Rhythm Edge Overlay",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Abs(x * 2f / (size - 1) - 1f);
            float dy = Mathf.Abs(y * 2f / (size - 1) - 1f);
            float edge = Mathf.Max(dx, dy);
            float inner = Mathf.Max(0f, 1f - edgeWidth);
            float alpha = Mathf.InverseLerp(inner, 1f, edge);
            alpha = Mathf.SmoothStep(0f, 1f, alpha);
            float hue = Mathf.Repeat(
                Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + (x >= size / 2 ? 0.25f : 0f),
                1f);
            Color rainbow = Color.HSVToRGB(hue, 0.9f, 1f);
            pixels[y * size + x] = new Color32(
                (byte)Mathf.RoundToInt(rainbow.r * 255f),
                (byte)Mathf.RoundToInt(rainbow.g * 255f),
                (byte)Mathf.RoundToInt(rainbow.b * 255f),
                (byte)Mathf.RoundToInt(alpha * 255f));
        }
        edgeOverlayTexture.SetPixels32(pixels);
        edgeOverlayTexture.Apply(false, true);

        edgeOverlayRoot = new GameObject("Rhythm Edge Overlay", typeof(RectTransform), typeof(Canvas));
        var canvas = edgeOverlayRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 49;

        edgeOverlayImage = new GameObject("Rainbow Edges", typeof(RectTransform), typeof(RawImage))
            .GetComponent<RawImage>();
        edgeOverlayImage.transform.SetParent(edgeOverlayRoot.transform, false);
        edgeOverlayImage.texture = edgeOverlayTexture;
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
        RefreshAura();
        RefreshEdgeOverlay();
    }

    private void RefreshAura()
    {
        if (auraRenderer == null || auraRoot == null || rhythm == null) return;

        float strength = Mathf.InverseLerp(
            PlayerRhythmGauge.StageWidth,
            PlayerRhythmGauge.MaximumGauge,
            rhythm.CurrentGauge);
        strength = Mathf.Pow(strength, 0.75f);
        bool visible = rhythm.Stage >= RhythmStage.Normal;
        if (!visible)
        {
            auraRenderer.enabled = false;
            return;
        }

        float pulse = 1f + Mathf.Sin(Time.unscaledTime * auraPulseSpeed) * auraPulseAmount * strength;
        var playerSprite = GetComponent<SpriteRenderer>();
        float characterSize = playerSprite != null
            ? Mathf.Max(playerSprite.bounds.size.x, playerSprite.bounds.size.y)
            : 1f;
        auraRoot.transform.localScale = Vector3.one * characterSize * characterSizeMultiplier * pulse;

        float alpha = Mathf.Lerp(auraBaseAlpha, auraMaxAlpha, strength);
        auraRenderer.color = new Color(1f, 1f, 1f, alpha);
        auraRenderer.enabled = true;
    }

    private void RefreshAuraGhost()
    {
        if (ghostRoots == null || ghostRenderers == null || auraRoot == null) return;

        bool visible = auraRenderer != null && auraRenderer.enabled;
        if (!visible)
        {
            SetGhostVisible(false);
            return;
        }

        float interval = Mathf.Max(0.02f, ghostInterval);
        if (Time.unscaledTime >= nextGhostTime)
        {
            nextGhostTime = Time.unscaledTime + interval;
            for (int i = ghostRoots.Length - 1; i > 0; i--)
            {
                ghostPositions[i] = ghostPositions[i - 1];
                ghostRoots[i].transform.position = ghostPositions[i];
            }
            ghostPositions[0] = auraRoot.transform.position;
            ghostRoots[0].transform.position = ghostPositions[0];
            ghostRoots[0].transform.localScale = auraRoot.transform.localScale;
        }

        float alpha = Mathf.Clamp01(ghostBaseAlpha * Mathf.Lerp(0.7f, 1f,
            Mathf.InverseLerp(auraBaseAlpha, auraMaxAlpha, auraRenderer.color.a)));
        for (int i = 0; i < ghostRenderers.Length; i++)
        {
            float fade = Mathf.Pow(1f - Mathf.Clamp01(i / (float)ghostRenderers.Length), ghostFade);
            ghostRenderers[i].color = new Color(1f, 1f, 1f, alpha * fade);
            ghostRenderers[i].enabled = alpha * fade > 0.01f;
            ghostRoots[i].transform.localScale = auraRoot.transform.localScale *
                                                Mathf.Lerp(1f, 0.92f, i / (float)ghostRenderers.Length);
        }
    }

    private void SetGhostVisible(bool visible)
    {
        if (ghostRenderers == null) return;
        for (int i = 0; i < ghostRenderers.Length; i++)
            ghostRenderers[i].enabled = visible;
    }

    private void RefreshEdgeOverlay()
    {
        if (edgeOverlayImage == null || rhythm == null) return;

        bool visible = rhythm.Stage >= RhythmStage.High;
        if (!visible)
        {
            edgeOverlayImage.enabled = false;
            return;
        }

        float strength = Mathf.InverseLerp(
            PlayerRhythmGauge.StageWidth * 2f,
            PlayerRhythmGauge.MaximumGauge,
            rhythm.CurrentGauge);
        strength = Mathf.Pow(strength, 0.75f);
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * edgePulseSpeed) * edgePulseAmount;
        float alpha = Mathf.Lerp(edgeBaseAlpha, edgeMaxAlpha, strength) * pulse;
        edgeOverlayImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        edgeOverlayImage.enabled = true;
    }

    private static void ShowCharge(RectTransform shade, float fraction)
    {
        if (shade == null) return;
        shade.anchorMin = new Vector2(Mathf.Clamp01(fraction), 0f);
    }
}
