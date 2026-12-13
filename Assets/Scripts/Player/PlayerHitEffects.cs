using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerAttack))]
public class PlayerHitEffects : MonoBehaviour
{
    [SerializeField] private BluntHitBurst hitEffectPrefab;
    [SerializeField] private BluntHitBurst slamEffectPrefab;
    [Tooltip("1, 2타 이펙트 크기 배율")]
    [SerializeField, Min(0.01f)] private float basicScale = 1f;
    [Tooltip("3타 이펙트 크기 배율")]
    [SerializeField, Min(0.01f)] private float thirdScale = 1.5f;
    [Tooltip("플레이어보다 앞에 표시할 순서 차이")]
    [SerializeField] private int sortingOrderOffset = 8;
    [SerializeField, Min(0.01f)] private float landingScale = 0.65f;
    [Header("Enemy Hit Flash")]
    [SerializeField] private Material enemyFlashMaterial;
    [SerializeField, Min(0f)] private float enemyFlashDuration = 0.045f;
    [Header("Rock and Roll")]
    [Tooltip("급강하 궤적이 사라지는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)] private float diveTrailDuration = 0.14f;
    [Tooltip("3타 착지 이펙트 대비 락앤롤 중앙 충격의 가로·세로 배율")]
    [SerializeField] private Vector2 rockImpactStretch = new Vector2(2.9f, 1.7f);
    [Tooltip("양쪽 충격파가 바깥으로 이동하는 거리")]
    [SerializeField, Min(0f)] private float rockWaveTravel = 1.5f;
    [SerializeField] private Sprite rockCraterSprite;
    [SerializeField] private Sprite rockShardSprite;
    [Tooltip("착지 후 패인 바닥이 화면에 남는 시간(초)")]
    [SerializeField, Min(0.1f)] private float rockCraterDuration = 0.95f;

    private PlayerAttack attack;
    private PlayerRockAndRoll rockAndRoll;
    private SpriteRenderer playerSprite;
    private GameObject diveVisuals;
    private SpriteRenderer diveAura;
    private readonly LineRenderer[] diveTrails = new LineRenderer[2];
    private readonly List<(Vector3 point, float time)> diveTrailSamples = new();
    private const float DiveTrailPointSpacing = 0.04f;
    private float diveTrailWidth;
    private float diveEndedAt;

    private void Awake()
    {
        attack = GetComponent<PlayerAttack>();
        rockAndRoll = GetComponent<PlayerRockAndRoll>();
        playerSprite = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        attack.HitConfirmed += OnHit;
        attack.TargetHitConfirmed += OnTargetHit;
        attack.SlamLanded += OnSlamLanded;
        if (rockAndRoll != null)
        {
            rockAndRoll.HitConfirmed += OnHit;
            rockAndRoll.TargetHitConfirmed += OnTargetHit;
            rockAndRoll.DiveStarted += OnDiveStarted;
            rockAndRoll.DiveCanceled += OnDiveCanceled;
        }
    }

    private void OnDisable()
    {
        attack.HitConfirmed -= OnHit;
        attack.TargetHitConfirmed -= OnTargetHit;
        attack.SlamLanded -= OnSlamLanded;
        if (rockAndRoll != null)
        {
            rockAndRoll.HitConfirmed -= OnHit;
            rockAndRoll.TargetHitConfirmed -= OnTargetHit;
            rockAndRoll.DiveStarted -= OnDiveStarted;
            rockAndRoll.DiveCanceled -= OnDiveCanceled;
        }
        StopDiveEffects(clearTrails: true);
    }

    private void OnDestroy()
    {
        if (diveVisuals != null) Destroy(diveVisuals);
    }

    private void OnDiveStarted(bool enhanced)
    {
        if (playerSprite == null) return;
        var source = slamEffectPrefab != null ? slamEffectPrefab : hitEffectPrefab;
        if (source == null || source.EffectMaterial == null) return;
        if (diveVisuals == null) CreateDiveEffects(source.EffectMaterial);

        diveTrailSamples.Clear();
        diveTrailWidth = enhanced ? 0.31f : 0.23f;
        Color accent = enhanced ? new Color(1f, 0.67f, 0.19f) : new Color(1f, 0.30f, 0.15f);
        diveAura.color = new Color(accent.r, accent.g, accent.b, 0.7f);
        diveAura.enabled = true;

        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.Lerp(accent, Color.white, 0.65f), 0f), new GradientColorKey(accent, 0.45f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.35f), new GradientAlphaKey(0f, 1f) });
        foreach (var trail in diveTrails)
        {
            trail.positionCount = 0;
            trail.colorGradient = gradient;
        }
    }

    private void CreateDiveEffects(Material material)
    {
        diveVisuals = new GameObject("Rock and Roll Dive Effects");
        diveVisuals.transform.SetParent(transform, false);
        diveAura = new GameObject("Dive Aura").AddComponent<SpriteRenderer>();
        diveAura.transform.SetParent(diveVisuals.transform, false);
        diveAura.transform.localPosition = Vector3.up * 0.06f;
        diveAura.transform.localScale = new Vector3(1.15f, 1.18f, 1f);
        diveAura.sharedMaterial = enemyFlashMaterial != null ? enemyFlashMaterial : material;
        diveAura.sortingLayerID = playerSprite.sortingLayerID;
        diveAura.sortingOrder = playerSprite.sortingOrder - 1;

        for (int i = 0; i < diveTrails.Length; i++)
        {
            var anchor = new GameObject(i == 0 ? "Left Dive Trail" : "Right Dive Trail");
            anchor.transform.SetParent(diveVisuals.transform, false);
            anchor.transform.localPosition = Vector3.right * (i == 0 ? -0.55f : 0.55f);
            var trail = anchor.AddComponent<LineRenderer>();
            trail.sharedMaterial = material;
            trail.sortingLayerID = playerSprite.sortingLayerID;
            trail.sortingOrder = playerSprite.sortingOrder - 2;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.useWorldSpace = true;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.positionCount = 0;
            diveTrails[i] = trail;
        }
    }

    private void LateUpdate()
    {
        if (diveAura == null || (!diveAura.enabled && diveTrailSamples.Count == 0)) return;
        float now = Time.time;
        float duration = Mathf.Max(0.01f, diveTrailDuration);
        if (diveAura.enabled)
        {
            diveAura.sprite = playerSprite.sprite;
            diveAura.flipX = playerSprite.flipX;
            diveAura.flipY = playerSprite.flipY;

            // 렌더 프레임에 보이는 위치를 기록해 물리 프레임 사이에서도 몸에 궤적을 붙입니다.
            Vector3 point = transform.TransformPoint(Vector3.down * 0.32f);
            int count = diveTrailSamples.Count;
            if (count == 0 ||
                (point - diveTrailSamples[count - 1].point).sqrMagnitude >= DiveTrailPointSpacing * DiveTrailPointSpacing)
                diveTrailSamples.Add((point, now));
        }
        int expired = 0;
        while (expired < diveTrailSamples.Count && now - diveTrailSamples[expired].time >= duration) expired++;
        diveTrailSamples.RemoveRange(0, expired);

        float fade = diveAura.enabled ? 1f : Mathf.Clamp01(1f - (now - diveEndedAt) / duration);
        foreach (var trail in diveTrails)
        {
            Vector3 offset = trail.transform.position - transform.position;
            int count = diveTrailSamples.Count;
            trail.positionCount = count;
            trail.widthMultiplier = diveTrailWidth * fade;
            for (int i = 0; i < count; i++)
                trail.SetPosition(i, diveTrailSamples[count - 1 - i].point + offset);
        }
    }

    private void OnDiveCanceled() => StopDiveEffects(clearTrails: true);

    private void StopDiveEffects(bool clearTrails)
    {
        if (diveAura == null) return;
        diveAura.enabled = false;
        diveEndedAt = Time.time;
        if (!clearTrails) return;
        diveTrailSamples.Clear();
        foreach (var trail in diveTrails) trail.positionCount = 0;
    }

    private void OnTargetHit(Damageable target)
    {
        if (enemyFlashMaterial == null || enemyFlashDuration <= 0f) return;
        if (!target.TryGetComponent<EnemyHitFlash>(out var flash))
            flash = target.gameObject.AddComponent<EnemyHitFlash>();
        flash.Play(enemyFlashMaterial, enemyFlashDuration);
    }

    private void OnSlamLanded(Vector2 point, bool isRockAndRoll)
    {
        if (isRockAndRoll)
        {
            StopDiveEffects(clearTrails: false);
            SpawnRockAndRollImpact(point);
            return;
        }

        if (slamEffectPrefab != null)
        {
            // Place the flash at the guitar body in the landing sprite.
            float facing = playerSprite != null && playerSprite.flipX ? -1f : 1f;
            point.x += 0.77f * facing * Mathf.Abs(transform.lossyScale.x);
            BluntHitBurst effect = Instantiate(slamEffectPrefab, point, Quaternion.identity);
            effect.Play(Vector2.right, 1f, playerSprite != null ? playerSprite.sortingLayerID : 0,
                (playerSprite != null ? playerSprite.sortingOrder : 0) + sortingOrderOffset);
            return;
        }

        if (hitEffectPrefab == null) return;
        // 지면 양옆으로 퍼지는 먼지. 명중 여부와 관계없이 착지를 표현.
        SpawnGroundShock(point + Vector2.left * 0.25f, Vector2.left);
        SpawnGroundShock(point + Vector2.right * 0.25f, Vector2.right);
    }

    private void SpawnRockAndRollImpact(Vector2 point)
    {
        var prefab = slamEffectPrefab != null ? slamEffectPrefab : hitEffectPrefab;
        if (prefab == null) return;
        int layer = playerSprite != null ? playerSprite.sortingLayerID : 0;
        int playerOrder = playerSprite != null ? playerSprite.sortingOrder : 0;
        int order = playerOrder + sortingOrderOffset;
        if (rockCraterSprite != null && rockShardSprite != null && prefab.EffectMaterial != null)
        {
            var groundImpact = new GameObject("Rock and Roll Ground Impact").AddComponent<RockAndRollGroundImpact>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(groundImpact.gameObject, gameObject.scene);
            groundImpact.transform.position = point;
            groundImpact.Play(rockCraterSprite, rockShardSprite, prefab.EffectMaterial, layer,
                playerOrder - 1, order - 2, rockCraterDuration);
        }
        BluntHitBurst center = Instantiate(prefab, point, Quaternion.identity);
        center.Play(Vector2.right, 1f, layer, order, stretch: rockImpactStretch);

        // 중앙 섬광에서 출발한 두 충격파가 지면을 따라 바깥으로 흩어집니다.
        Vector2 waveStretch = Vector2.Scale(rockImpactStretch, new Vector2(0.62f, 0.47f));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 outward = Vector2.right * side;
            BluntHitBurst wave = Instantiate(prefab, point + outward * 0.55f, Quaternion.identity);
            wave.Play(Vector2.right, 1f, layer, order - 1, stretch: waveStretch, travel: outward * rockWaveTravel);
        }
    }

    private void SpawnGroundShock(Vector2 point, Vector2 direction)
    {
        BluntHitBurst effect = Instantiate(hitEffectPrefab, point, Quaternion.identity);
        effect.Play(direction, landingScale,
            playerSprite != null ? playerSprite.sortingLayerID : 0,
            (playerSprite != null ? playerSprite.sortingOrder : 0) + sortingOrderOffset, true);
    }

    // 적마다 명중한 위치에 생성하고, 무기나 적의 이동과 분리
    private void OnHit(Vector2 point, Vector2 direction, int comboStep)
    {
        if (hitEffectPrefab == null) return;
        BluntHitBurst effect = Instantiate(hitEffectPrefab, point, Quaternion.identity);
        effect.Play(direction, comboStep == 3 ? thirdScale : basicScale,
            playerSprite != null ? playerSprite.sortingLayerID : 0,
            (playerSprite != null ? playerSprite.sortingOrder : 0) + sortingOrderOffset);
    }
}
