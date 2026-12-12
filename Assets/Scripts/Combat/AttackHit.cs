using UnityEngine;

public enum AttackHitSource { Unspecified, Boss, BossMissile }

public readonly struct AttackHit
{
    public float Damage { get; }
    public Vector2 Point { get; }
    public Vector2 DisplayPoint { get; }
    public Vector2 Direction { get; }
    public int ComboStep { get; }
    public AttackHitSource Source { get; }

    public AttackHit(float damage, Vector2 point, Vector2 direction, int comboStep, AttackHitSource source = AttackHitSource.Unspecified)
        : this(damage, point, point, direction, comboStep, source)
    {
    }

    public AttackHit(float damage, Vector2 point, Vector2 displayPoint, Vector2 direction, int comboStep,
        AttackHitSource source = AttackHitSource.Unspecified)
    {
        Damage = damage;
        Point = point;
        DisplayPoint = displayPoint;
        Direction = direction;
        ComboStep = comboStep;
        Source = source;
    }
}
