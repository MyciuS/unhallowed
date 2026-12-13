using System.Drawing;
using System.Globalization;
using System.Numerics;
using Isaac.Core;
using Isaac.Game.Entities;
using Isaac.Game.Visitors;

namespace Isaac.Rendering;

/// <summary>
/// VISITOR pattern, a Concrete Visitor: outlines the area each entity collides with, and writes the
/// health of players and enemies below it. It draws on an <see cref="ICanvas"/> (BRIDGE pattern),
/// so it works in the game window and in an SVG image. Collisions use circles; the box is the
/// square around one, since a canvas only has rectangles.
/// </summary>
public sealed class HitboxVisitor(ICanvas canvas) : IEntityVisitor
{
    private static readonly Color PlayerColor = Color.Lime;
    private static readonly Color EnemyColor = Color.OrangeRed;
    private static readonly Color PlayerTearColor = Color.DeepSkyBlue;
    private static readonly Color PickupColor = Color.Gold;

    public void Visit(Player player)
    {
        if (!player.Alive) return;
        Outline(player.Pos, Player.Radius, PlayerColor);
        Label(player.Pos, Player.Radius, $"{player.Health}/{player.Stats.MaxHealth}", PlayerColor);
    }

    public void Visit(Enemy enemy)
    {
        Outline(enemy.Pos, enemy.Radius, EnemyColor);
        Label(enemy.Pos, enemy.Radius,
            string.Create(CultureInfo.InvariantCulture, $"{enemy.Hp:0.#}/{enemy.MaxHp:0.#}"), EnemyColor);
    }

    public void Visit(Tear tear) => Outline(tear.Pos, tear.Radius, tear.FromEnemy ? EnemyColor : PlayerTearColor);

    public void Visit(Pickup pickup) => Outline(pickup.Pos, pickup.Radius, PickupColor);

    private void Outline(Vector2 center, float radius, Color color)
    {
        var (x, y) = TopLeft(center, radius);
        int size = (int)(radius * 2);
        canvas.FillRect(x, y, size, 1, color);
        canvas.FillRect(x, y + size - 1, size, 1, color);
        canvas.FillRect(x, y, 1, size, color);
        canvas.FillRect(x + size - 1, y, 1, size, color);
    }

    private void Label(Vector2 center, float radius, string text, Color color)
    {
        var (x, y) = TopLeft(center, radius);
        canvas.DrawText(text, x, y + (int)(radius * 2) + 8, 10, color);
    }

    // Entities are positioned inside the room, which starts below the HUD and inside the walls.
    private static (int X, int Y) TopLeft(Vector2 center, float radius) =>
        ((int)(Config.Wall + center.X - radius), (int)(Config.HudHeight + Config.Wall + center.Y - radius));
}
