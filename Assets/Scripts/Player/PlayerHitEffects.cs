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

    private PlayerAttack attack;
    private PlayerRockAndRoll rockAndRoll;
    private SpriteRenderer playerSprite;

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
        }
    }

    private void OnTargetHit(Damageable target)
    {
        if (enemyFlashMaterial == null || enemyFlashDuration <= 0f) return;
        if (!target.TryGetComponent<EnemyHitFlash>(out var flash))
            flash = target.gameObject.AddComponent<EnemyHitFlash>();
        flash.Play(enemyFlashMaterial, enemyFlashDuration);
    }

    private void OnSlamLanded(Vector2 point)
    {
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
