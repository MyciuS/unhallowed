using Isaac.Game.Entities;
using Isaac.Net;

namespace Isaac.Game.Visitors;

/// <summary>VISITOR pattern, a Concrete Visitor: adds what clients need to draw each entity to a <see cref="Snapshot"/>.</summary>
public sealed class SnapshotVisitor(Snapshot snapshot) : IEntityVisitor
{
    public void Visit(Player player) =>
        snapshot.Players.Add(new PlayerView
        {
            Id = (byte)player.Id,
            X = (short)player.Pos.X,
            Y = (short)player.Pos.Y,
            LookX = (sbyte)MathF.Round(player.LookDir.X),
            LookY = (sbyte)MathF.Round(player.LookDir.Y),
            Health = (byte)player.Health,
            MaxHealth = (byte)player.Stats.MaxHealth,
            Blink = player.Invuln > 0,
            Shielded = player.HitBlocks > 0,
            // Rounded so the JSON doesn't carry digits the HUD never shows.
            Damage = MathF.Round(player.Stats.Damage, 2),
            Speed = MathF.Round(player.Stats.Speed),
            TearsPerSecond = MathF.Round(1f / player.Stats.FireDelay, 2),
            ItemCount = (byte)player.Items.Count,
            Character = player.Character.Name,
        });

    public void Visit(Enemy enemy) =>
        snapshot.Enemies.Add(new EnemyView
        {
            Kind = enemy.Kind,
            X = (short)enemy.Pos.X,
            Y = (short)enemy.Pos.Y,
            Radius = (byte)enemy.Radius,
            HpPercent = (byte)Math.Clamp(enemy.Hp / enemy.MaxHp * 100, 0, 100),
            Flash = enemy.HitFlash > 0,
            Height = (byte)Math.Clamp(enemy.Height, 0, 255),
            Phase = enemy.Phase,
        });

    public void Visit(Tear tear) =>
        snapshot.Tears.Add(new TearView
        {
            X = (short)tear.Pos.X,
            Y = (short)tear.Pos.Y,
            Radius = (byte)tear.Radius,
            FromEnemy = tear.FromEnemy,
        });

    public void Visit(Pickup pickup) =>
        snapshot.Pickups.Add(new PickupView
        {
            Kind = pickup.Kind,
            X = (short)pickup.Pos.X,
            Y = (short)pickup.Pos.Y,
            Item = pickup.Item,
        });
}
