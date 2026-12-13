using System.Drawing;
using System.Numerics;
using Isaac.Core;
using Isaac.Demos;
using Isaac.DevTools;
using Isaac.Game;
using Isaac.Game.Entities;
using Isaac.Game.Items;
using Isaac.Game.Visitors;
using Isaac.Rendering;

int checks = 0;

var world = new World();
var empty = new RoomReportVisitor();
world.Accept(empty);
Check(empty.Lines.SequenceEqual(["Players: none", "Enemies: none", "Tears: 0 from players, 0 from enemies", "Pickups: none"]),
    "an empty room gives an empty report");

var player = world.AddPlayer(1);
player.Pos = new Vector2(100, 120);
player.GiveItem(ItemKind.HolyMantle);
player.Health = 3;
var enemy = new SpitterEnemy(new Vector2(300, 200), 1) { HitFlash = 1, Height = 12 };
enemy.Hp = enemy.MaxHp / 2;
world.Enemies.Add(enemy);
world.SpawnTear(new Vector2(50, 60), Vector2.Zero, 1, 8, 1, fromEnemy: true);
world.SpawnTear(new Vector2(70, 80), Vector2.Zero, 1, 9, 1, fromEnemy: false);
world.Room.Pickups.Add(PickupFactory.CreateHeart(new Vector2(400, 90)));
world.Room.Pickups.Add(PickupFactory.CreateItemPedestal(new Vector2(500, 90), ItemKind.Wafer));

// The snapshot is the network format, so every field has to survive the move into the visitor.
var s = world.BuildSnapshot();
Check(s.Players.Count == 1 && s.Enemies.Count == 1 && s.Tears.Count == 2 && s.Pickups.Count == 2, "every entity is visited once");
var p = s.Players[0];
Check(p is { Id: 1, X: 100, Y: 120, LookX: 0, LookY: 1, Health: 3, MaxHealth: 8, Blink: false, Shielded: true,
    Damage: 3.5f, Speed: 220, TearsPerSecond: 2.63f, ItemCount: 1, Character: "Magdalene" }, "player fields");
var e = s.Enemies[0];
Check(e is { Kind: EnemyKind.Spitter, X: 300, Y: 200, Radius: 18, HpPercent: 50, Flash: true, Height: 12 }, "enemy fields");
Check(s.Tears[0] is { X: 50, Y: 60, Radius: 8, FromEnemy: true } && s.Tears[1] is { X: 70, Y: 80, Radius: 9, FromEnemy: false }, "tear fields");
Check(s.Pickups[0] is { Kind: PickupKind.Heart, X: 400, Y: 90 } && s.Pickups[1] is { Kind: PickupKind.Item, Item: ItemKind.Wafer }, "pickup fields");
Check(s.Map.Count > 0 && s.Floor == 1, "the rest of the snapshot is still filled in");

var report = new RoomReportVisitor();
world.Accept(report);
Check(report.Lines.SequenceEqual(
    ["Players: P2 Magdalene 3/8", $"Enemies: Spitter ({enemy.Hp:0.#} health left in total)", "Tears: 1 from players, 1 from enemies", "Pickups: Heart, Wafer"]),
    "room report");

Check(Boxes() == 6, "one hitbox per entity");
Check(Hitboxes().Contains($"x=\"{Config.Wall + 100 - 18}\" y=\"{Config.HudHeight + Config.Wall + 120 - 18}\" width=\"36\""),
    "the box is at the entity's place on screen");
player.Health = 0;
Check(Boxes() == 5, "a dead player has no hitbox");

Check(PatternCatalog.IsInBuild(PatternCatalog.All.Single(x => x.Name == "Visitor")), "in the pattern catalog");
Check(PatternDemos.Names.Contains("visitor"), "demo is registered");

Console.WriteLine($"Passed {checks} visitor checks.");

string Hitboxes()
{
    var canvas = new SvgCanvas(Config.ScreenW, Config.ScreenH, Color.Black);
    world.Accept(new HitboxVisitor(canvas));
    return canvas.ToSvg();
}

// Each outline is 4 rectangles; the first rectangle is the background.
int Boxes() => (Hitboxes().Split("<rect").Length - 2) / 4;

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
    checks++;
}
