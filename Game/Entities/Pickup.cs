using System.Numerics;
using Isaac.Game.Items;
using Isaac.Game.Visitors;

namespace Isaac.Game.Entities;

public enum PickupKind : byte
{
    Heart,
    Item,      // item pedestal
    Trapdoor,  // leads to the next floor
}

public abstract class Pickup(PickupKind kind, Vector2 pos, ItemKind item = default) : IEntity
{
    public PickupKind Kind { get; } = kind;
    public Vector2 Pos { get; } = pos;
    public ItemKind Item { get; } = item;
    public float Radius => Kind == PickupKind.Trapdoor ? 28f : 16f;

    public void Accept(IEntityVisitor visitor) => visitor.Visit(this);
}

public sealed class HeartPickup(Vector2 pos) : Pickup(PickupKind.Heart, pos);

public sealed class ItemPickup(Vector2 pos, ItemKind item) : Pickup(PickupKind.Item, pos, item);

public sealed class TrapdoorPickup(Vector2 pos) : Pickup(PickupKind.Trapdoor, pos);
