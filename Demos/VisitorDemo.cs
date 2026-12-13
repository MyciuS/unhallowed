using System.Drawing;
using System.Numerics;
using Isaac.Core;
using Isaac.Game;
using Isaac.Game.Dungeon;
using Isaac.Game.Entities;
using Isaac.Game.Items;
using Isaac.Game.Visitors;
using Isaac.Net;
using Isaac.Rendering;

namespace Isaac.Demos;

/// <summary>
/// VISITOR pattern demo. Puts one entity of every type in a room and sends the three visitors the
/// game uses through it, then a fourth one written only here, without touching any entity class.
/// </summary>
public static class VisitorDemo
{
    public static void Run()
    {
        Console.WriteLine("VISITOR: new operations over the entities, without changing the entities");
        Console.WriteLine();
        Console.WriteLine("  Visitor            IEntityVisitor: Visit(Player), Visit(Enemy), Visit(Tear), Visit(Pickup)");
        Console.WriteLine("  Concrete visitors  SnapshotVisitor, RoomReportVisitor, HitboxVisitor");
        Console.WriteLine("  Element            IEntity: Accept(visitor)");
        Console.WriteLine("  Concrete elements  Player, Enemy, Tear, Pickup");
        Console.WriteLine("  Object structure   World.Accept(visitor)");

        var world = new World();
        world.AddPlayer(0);
        world.Enemies.Add(new GaperEnemy(Room.TileCenter(2, 2), 1));
        world.Enemies.Add(new SpitterEnemy(Room.TileCenter(10, 2), 1));
        world.SpawnTear(Room.Center, Vector2.UnitX, 3.5f, 8, 1, fromEnemy: false);
        world.SpawnTear(Room.TileCenter(9, 3), -Vector2.UnitX, 1, 8, 1, fromEnemy: true);
        world.Room.Pickups.Add(PickupFactory.CreateItemPedestal(Room.TileCenter(4, 5), ItemKind.HolyMantle));

        Console.WriteLine();
        Console.WriteLine("== SnapshotVisitor: what clients receive ==");
        var snapshot = new Snapshot();
        world.Accept(new SnapshotVisitor(snapshot));
        Console.WriteLine($"  {snapshot.Players.Count} player, {snapshot.Enemies.Count} enemies, " +
                          $"{snapshot.Tears.Count} tears, {snapshot.Pickups.Count} pickup");

        Console.WriteLine();
        Console.WriteLine("== RoomReportVisitor: F6 > Cheats > Room report ==");
        var report = new RoomReportVisitor();
        world.Accept(report);
        foreach (string line in report.Lines)
            Console.WriteLine($"  {line}");

        Console.WriteLine();
        Console.WriteLine("== HitboxVisitor: F6 > Cheats > Show hitboxes, here drawn to SVG ==");
        var canvas = new SvgCanvas(Config.ScreenW, Config.ScreenH, Color.Black);
        world.Accept(new HitboxVisitor(canvas));
        foreach (string label in canvas.ToSvg().Split('\n').Where(l => l.Contains("<text")))
            Console.WriteLine($"  {label.Trim()}");

        Console.WriteLine();
        Console.WriteLine("== Double dispatch: the same call, entity.Accept(visitor), on every entity ==");
        IEntity[] entities = [world.Players[0], world.Enemies[0], world.Tears[0], world.Room.Pickups[0]];
        foreach (var entity in entities)
        {
            Console.Write($"  {entity.GetType().Name,-12}");
            entity.Accept(new WhichMethodVisitor());
        }
        Console.WriteLine("  WhichMethodVisitor exists only in this demo. No entity class was changed for it.");
    }

    private sealed class WhichMethodVisitor : IEntityVisitor
    {
        public void Visit(Player player) => Console.WriteLine("-> Visit(Player)");
        public void Visit(Enemy enemy) => Console.WriteLine("-> Visit(Enemy)");
        public void Visit(Tear tear) => Console.WriteLine("-> Visit(Tear)");
        public void Visit(Pickup pickup) => Console.WriteLine("-> Visit(Pickup)");
    }
}
