using System.Numerics;
using Isaac.Game.Visitors;

namespace Isaac.Game.Entities;

/// <summary>A projectile.</summary>
public sealed class Tear : IEntity
{
    public Vector2 Pos;
    public Vector2 Vel;
    public float Damage;
    public float Radius;
    public float Life;
    public bool FromEnemy;
    public bool Dead;

    public void Accept(IEntityVisitor visitor) => visitor.Visit(this);
}
