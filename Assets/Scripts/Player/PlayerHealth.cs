using UnityEngine;

[DisallowMultipleComponent]
public class PlayerHealth : Damageable
{
    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [Header("Damage Protection")]
    [SerializeField, Min(0f)] private float invulnerabilityDuration = 1f;

    public float CurrentHealth { get; private set; }
    public override float RemainingHealth => CurrentHealth;
    public float MaxHealth => Mathf.Max(1f, maxHealth);
    public bool IsDead => CurrentHealth <= 0f;
    public bool IsInvulnerable => BossPauseMenu.Realtime < invulnerableUntil;

    public event System.Action<AttackHit> Damaged;

    public event System.Action HealthChanged;
    public event System.Action Died;

    private Collider2D bodyCollider;
    private PlayerMovement movement;
    private PlayerGuitarSpin guitarSpin;
    private double invulnerableUntil;

    private void Awake()
    {
        bodyCollider = GetComponent<Collider2D>();
        movement = GetComponent<PlayerMovement>();
        guitarSpin = GetComponent<PlayerGuitarSpin>();
    }

    private void OnEnable() => ResetHealth();

    public void ResetHealth()
    {
        CurrentHealth = MaxHealth;
        invulnerableUntil = 0d;
        HealthChanged?.Invoke();
    }

    public void Heal(float amount)
    {
        if (!isActiveAndEnabled || IsDead || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
        float healed = Mathf.Min(MaxHealth, CurrentHealth + amount);
        if (healed == CurrentHealth) return;
        CurrentHealth = healed;
        HealthChanged?.Invoke();
    }

    public override bool TryTakeDamage(float damage)
    {
        Vector2 point = bodyCollider != null ? (Vector2)bodyCollider.bounds.center : (Vector2)transform.position;
        return TryTakeDamage(new AttackHit(damage, point, Vector2.zero, 0));
    }

    public override bool TryTakeDamage(AttackHit hit)
    {
        float damage = hit.Damage;
        if (!isActiveAndEnabled || BossPauseMenu.IsPaused || IsDead || IsInvulnerable || (movement != null && movement.IsEnhancedSliding) ||
            damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage))
            return false;
        if (guitarSpin != null) damage *= guitarSpin.DamageTakenMultiplier;
        float remainingHealth = Mathf.Max(0f, CurrentHealth - damage);
        if (remainingHealth == CurrentHealth) return false;
        CurrentHealth = remainingHealth;
        // Set protection before publishing the hit so simultaneous contacts cannot deal damage twice.
        invulnerableUntil = BossPauseMenu.Realtime + Mathf.Max(0f, invulnerabilityDuration);
        HealthChanged?.Invoke();
        Damaged?.Invoke(new AttackHit(damage, hit.Point, hit.DisplayPoint, hit.Direction, hit.ComboStep, hit.Source));
        if (IsDead && movement != null && Application.isPlaying)
            StartCoroutine(ShowDefeat(PlayerDeathPresentation.GetRemainingBossHealth(gameObject.scene)));
        return true;
    }

    private System.Collections.IEnumerator ShowDefeat(int? bossHealthPercent)
    {
        // Let the lethal hit finish dispatching its feedback before the result takes over.
        yield return null;
        if (!IsDead) yield break;
        Died?.Invoke();
        BossClearMenu.ShowDefeat(this, bossHealthPercent);
    }
}
