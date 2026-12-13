using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class ChordNoteProjectile : MonoBehaviour
{
    [Tooltip("음표의 충돌 판정 반지름")]
    [SerializeField, Min(0.01f)] private float hitRadius = 0.1f;

    private const int PathSegments = 48;
    private readonly Vector2[] path = new Vector2[PathSegments + 1];
    private readonly float[] lengths = new float[PathSegments + 1];
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);
    private readonly List<Collider2D> overlaps = new List<Collider2D>(16);
    private Transform owner;
    private PlayerRhythmGauge rhythm;
    private PlayerEffector effector;
    private Damageable homingTarget;
    private Vector2 homingDirection;
    private bool homing;
    [Tooltip("유도탄의 초당 최대 회전 각도")]
    [SerializeField, Min(1f)] private float homingTurnSpeed = 540f;
    private uint ownerLifeVersion;
    private ContactFilter2D filter;
    private SpriteRenderer noteSprite;
    private ChordNoteVisual chordVisual;
    private Vector2 origin;
    private float speed;
    private float damage;
    private float travelled;
    private float range;
    private float facing;
    private bool launched;
    private bool spent;
    private int segment;

    public void Launch(Transform shooter, float direction, float lane, float spread, float curve,
        float maxRange, float travelSpeed, float hitDamage, LayerMask layers, int sortingLayer, int sortingOrder,
        float downwardAngle = 0f, bool applyDistortion = true)
    {
        owner = shooter;
        rhythm = shooter != null ? shooter.GetComponentInParent<PlayerRhythmGauge>() : null;
        effector = shooter != null ? shooter.GetComponentInParent<PlayerEffector>() : null;
        homing = false;
        ownerLifeVersion = rhythm != null ? rhythm.LifeVersion : 0;
        facing = direction < 0f ? -1f : 1f;
        origin = transform.position;
        speed = Mathf.Max(0.1f, travelSpeed);
        damage = Mathf.Max(0f, hitDamage) * (applyDistortion && rhythm != null ? rhythm.DistortionDamageMultiplier : 1f);
        range = Mathf.Max(0.1f, maxRange);
        travelled = 0f;
        segment = 0;
        spent = false;
        noteSprite = GetComponent<SpriteRenderer>();
        noteSprite.sortingLayerID = sortingLayer;
        noteSprite.sortingOrder = sortingOrder;
        filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(layers);
        float slope = Mathf.Tan(lane * Mathf.Clamp(spread, 0f, 90f) * 0.5f * Mathf.Deg2Rad);
        float bend = (Mathf.Abs(lane) < 0.01f ? 0.35f : lane) * Mathf.Max(0f, curve);
        float angle = -downwardAngle * Mathf.Deg2Rad;
        Vector2 forward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 up = new Vector2(-forward.y, forward.x);
        float total = 0f;
        for (int i = 0; i <= PathSegments; i++)
        {
            float t = i / (float)PathSegments;
            // 퍼짐도 점차 커지고 각 음표가 별도 곡선을 따라 휘어짐
            path[i] = forward * (range * t) + up * (range * slope * t * t + Mathf.Sin(t * Mathf.PI) * bend);
            if (i > 0) total += Vector2.Distance(path[i - 1], path[i]);
        }
        // 직선 거리가 아닌 실제 곡선 길이를 사거리로 맞춤
        lengths[0] = 0f;
        for (int i = 0; i <= PathSegments; i++)
        {
            path[i] *= range / total;
            path[i].x *= facing;
            if (i > 0) lengths[i] = lengths[i - 1] + Vector2.Distance(path[i - 1], path[i]);
        }
        launched = true;
    }

    public void LaunchHoming(Transform shooter, Damageable target, Vector2 direction, float maxRange,
        float travelSpeed, float hitDamage, LayerMask layers, int sortingLayer, int sortingOrder)
    {
        Launch(shooter, 1f, 0f, 0f, 0f, maxRange, travelSpeed, hitDamage, layers, sortingLayer, sortingOrder);
        homing = true;
        homingTarget = target;
        homingDirection = direction.normalized;
        noteSprite.color = EffectorEquipment.Tint(EffectorEquipment.OverdriveId);
    }

    public void PlayChordStrikeVisuals(bool overdrive)
    {
        chordVisual = GetComponent<ChordNoteVisual>();
        if (chordVisual != null) chordVisual.Begin(noteSprite, facing < 0f, overdrive);
    }

    private void FixedUpdate()
    {
        if (!launched || spent) return;
        if (owner == null) { Consume(); return; }
        if (homing) { UpdateHoming(); return; }
        float targetDistance = Mathf.Min(range, travelled + speed * Time.fixedDeltaTime);
        // 빠른 음표도 경로의 작은 구간마다 검사해 적이나 얇은 벽을 통과하지 않음
        while (travelled < targetDistance && !spent)
        {
            int next = Mathf.Min(segment + 1, PathSegments);
            float nextDistance = Mathf.Min(targetDistance, lengths[next]);
            Vector2 to = origin + Vector2.Lerp(path[segment], path[next],
                Mathf.InverseLerp(lengths[segment], lengths[next], nextDistance));
            Vector2 from = transform.position;
            if (CheckCollision(from, to)) return;
            transform.position = to;
            Vector2 delta = to - from;
            if (delta.sqrMagnitude > 0.000001f)
            {
                float tilt = Mathf.Atan2(delta.y, delta.x * facing) * Mathf.Rad2Deg * 0.35f;
                if (chordVisual != null) tilt *= facing;
                transform.rotation = Quaternion.Euler(0f, 0f, tilt);
            }
            travelled = nextDistance;
            if (nextDistance >= lengths[next]) segment = next;
            if (segment == PathSegments) break;
        }
        if (travelled >= range - 0.0001f || segment == PathSegments)
        {
            if (chordVisual != null)
                chordVisual.BurstAt(transform.position, path[PathSegments] - path[PathSegments - 1]);
            Consume();
        }
    }

    private void UpdateHoming()
    {
        if (homingTarget != null && homingTarget.isActiveAndEnabled && homingTarget.RemainingHealth > 0f)
        {
            var collider = homingTarget.GetComponent<Collider2D>();
            Vector2 target = collider != null ? (Vector2)collider.bounds.center : (Vector2)homingTarget.transform.position;
            Vector2 desired = target - (Vector2)transform.position;
            float angle = Vector2.SignedAngle(homingDirection, desired);
            homingDirection = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle,
                -homingTurnSpeed * Time.fixedDeltaTime, homingTurnSpeed * Time.fixedDeltaTime)) * homingDirection;
        }
        float step = Mathf.Min(range - travelled, speed * Time.fixedDeltaTime);
        Vector2 from = transform.position;
        Vector2 to = from + homingDirection * step;
        if (CheckCollision(from, to)) return;
        transform.position = to;
        travelled += step;
        if (travelled >= range - 0.0001f) Consume();
    }

    private bool CheckCollision(Vector2 from, Vector2 to)
    {
        Vector2 direction = (to - from).normalized;
        Physics2D.OverlapCircle(from, hitRadius, filter, overlaps);
        foreach (Collider2D other in overlaps)
            if (TryContact(other, from, direction)) return true;
        Physics2D.CircleCast(from, hitRadius, direction, filter, hits, Vector2.Distance(from, to));
        foreach (RaycastHit2D hit in hits)
            if (TryContact(hit.collider, hit.point, direction)) return true;
        return false;
    }

    private bool TryContact(Collider2D other, Vector2 point, Vector2 direction)
    {
        if (spent) return true;
        if (other == null || other.transform.IsChildOf(owner)) return false;
        Damageable target = other.GetComponentInParent<Damageable>();
        if (target != null)
        {
            if (!target.isActiveAndEnabled) return false;
            // 음표 하나는 첫 대상에게 한 번만 피해.
            if (target.TryTakeDamage(new AttackHit(damage, point, direction, 0)))
            {
                if (chordVisual != null) chordVisual.BurstAt(point, direction);
                if (rhythm == null || rhythm.LifeVersion == ownerLifeVersion)
                {
                    if (effector != null && effector.isActiveAndEnabled) effector.RecordHit(target, damage);
                    rhythm?.RecordConfirmedDamage(RhythmHitKind.Note, damage);
                }
            }
            Consume();
            return true;
        }
        if (other.isTrigger) return false;
        Consume();
        return true;
    }

    private void Consume()
    {
        spent = true;
        if (chordVisual != null) chordVisual.EndFlight();
        if (noteSprite != null) noteSprite.enabled = false;
        Destroy(gameObject);
    }
}
