using System.Collections;
using Isaac.Game;
using Isaac.Game.Commands;
using Isaac.Game.Dungeon;
using Isaac.Game.Entities;
using Isaac.Game.Characters;
using Isaac.Game.Items;
using Isaac.Game.Cheats;
using Isaac.DevTools;
using Isaac.Demos;

int checks = 0;
var start = new Room(0, 0) { Visited = true };
var up = new Room(0, -1);
var right = new Room(1, 0);
var corner = new Room(1, -1);
var disconnected = new Room(2, 0);
Connect(start, up, Direction.Up);
Connect(start, right, Direction.Right);
Connect(up, corner, Direction.Right);
Connect(right, corner, Direction.Up);
// Adjacent rooms without reciprocal doors must not be traversed.
right.Doors[(int)Direction.Right] = true;
Room[] rooms = [start, up, right, corner, disconnected];
var floor = new Floor(1, "Cycle fixture", rooms.ToDictionary(r => (r.GridX, r.GridY)),
    start, new StandardEnemyFactory());
var traversal = floor.TraverseRooms();

Check(traversal.SequenceEqual(new[] { start, up, right, corner }), "breadth-first order, cycle deduplication and door connectivity");
Check(traversal.SequenceEqual(traversal), "repeat enumeration");
Check(rooms.Count(r => r.Visited) == 1 && rooms.All(r => !r.Cleared), "traversal preserves exploration and combat flags");
Check(floor.TraverseRooms(right).First() == right, "custom starting room");
Check(floor.TraverseRooms(disconnected).SequenceEqual(new[] { disconnected }), "isolated start");
Check(((IEnumerable)traversal).Cast<Room>().Count() == 4, "non-generic enumeration");

using (var first = traversal.GetEnumerator())
using (var second = traversal.GetEnumerator())
{
    Check(Throws<InvalidOperationException>(() => { _ = first.Current; }), "Current before MoveNext");
    first.MoveNext();
    first.MoveNext();
    second.MoveNext();
    Check(first.Current == up && second.Current == start, "independent iterator state");
    first.Reset();
    Check(first.MoveNext() && first.Current == start, "Reset restarts traversal");
    while (first.MoveNext()) { }
    Check(!first.MoveNext() && Throws<InvalidOperationException>(() => { _ = first.Current; }), "exhausted iterator contract");
}
Check(Throws<ArgumentException>(() => floor.TraverseRooms(new Room(0, 0))), "rejects foreign room even at matching coordinates");

for (int seed = 0; seed < 10; seed++)
{
    var dungeon = new DungeonFacade(new Random(seed));
    for (int number = 1; number <= 6; number++)
    {
        var generated = dungeon.CreateFloor(number);
        var reached = generated.TraverseRooms().ToArray();
        Check(reached.Length == generated.Rooms.Count && reached.Distinct().Count() == reached.Length,
            $"all rooms reachable once: seed {seed}, floor {number}");
    }
}

var world = new World();
var initialFlags = world.Floor.Rooms.Values.ToDictionary(r => r, r => r.Visited);
var history = new CommandHistory();
history.Execute(new RevealMapCommand(world));
Check(world.Floor.Rooms.Values.All(r => r.Visited), "Reveal Map uses traversal");
history.Undo();
Check(initialFlags.All(pair => pair.Key.Visited == pair.Value), "undo restores original explored rooms");
history.Redo();
Check(world.Floor.Rooms.Values.All(r => r.Visited), "redo reveals map again");

// All three aggregates expose the same interface operations over different structures.
VerifyIterator(traversal, new[] { start, up, right, corner }, "Dictionary rooms");
var character = new Character("Iterator fixture", new BaseStats());
character.AddItem(ItemKind.DamageUp);
character.AddItem(ItemKind.SpeedUp);
VerifyIterator(character.Inventory, new[] { ItemKind.DamageUp, ItemKind.SpeedUp }, "List inventory");
VerifyIterator(new InventoryCollection(new List<ItemKind>()), Array.Empty<ItemKind>(), "empty inventory");
using (var inventorySnapshot = character.Inventory.GetEnumerator())
{
    character.AddItem(ItemKind.RangeUp);
    var snapshotItems = new List<ItemKind>();
    while (inventorySnapshot.MoveNext()) snapshotItems.Add(inventorySnapshot.Current);
    Check(snapshotItems.SequenceEqual(new[] { ItemKind.DamageUp, ItemKind.SpeedUp }), "active inventory iterator is a snapshot");
    Check(character.Inventory.Count() == 3, "fresh inventory iterator sees new items");
}
var deep = character.DeepClone();
deep.AddItem(ItemKind.TearsUp);
Check(character.Items.Count == 3 && deep.Items.Count == 4 && !ReferenceEquals(character.Stats, deep.Stats),
    "deep clone retains independent inventory and decorators");
var shallow = character.ShallowClone();
Check(ReferenceEquals(character.Items, shallow.Items), "shallow clone still shares inventory");

var commands = new CommandHistory();
VerifyIterator(commands.Done, Array.Empty<ICommand>(), "empty command history");
ICommand god = new ToggleCheatCommand(world, Cheat.GodMode);
ICommand oneShot = new ToggleCheatCommand(world, Cheat.OneShotKills);
commands.Execute(god);
commands.Execute(oneShot);
VerifyIterator(commands.Done, new[] { oneShot, god }, "Stack history");
Check(world.GodMode && world.OneShotKills && commands.CanUndo, "iterating commands does not execute or pop real history");
var liveView = commands.Done;
using (var commandSnapshot = liveView.GetEnumerator())
{
    commands.Undo();
    var snapshotCommands = new List<ICommand>();
    while (commandSnapshot.MoveNext()) snapshotCommands.Add(commandSnapshot.Current);
    Check(snapshotCommands.SequenceEqual(new[] { oneShot, god }), "active command iterator survives Undo");
    Check(liveView.SequenceEqual(new[] { god }) && !world.OneShotKills, "fresh iterator sees updated history");
}
commands.Redo();
Check(commands.Done.SequenceEqual(new[] { oneShot, god }) && world.OneShotKills, "Redo after traversal preserves ordering");
commands.Undo();
commands.Execute(new RevealMapCommand(world));
Check(!commands.CanRedo && commands.Done.First() is RevealMapCommand, "new command clears redo branch after iteration");
commands.Clear();
Check(!commands.CanUndo && !commands.CanRedo && !commands.Done.Any(), "Clear empties command traversal");

// The Proxy and Iterator must agree on RevealMap's return value for correct undo.
var proxyWorld = new World();
proxyWorld.Floor.TraverseRooms().Skip(1).First().Visited = true;
var beforeReveal = proxyWorld.Floor.Rooms.Values.ToDictionary(r => r, r => r.Visited);
var expectedHidden = proxyWorld.Floor.TraverseRooms().Where(r => !r.Visited).ToArray();
var revealed = proxyWorld.RevealMap();
Check(revealed.SequenceEqual(expectedHidden), "World returns exactly the rooms changed by the iterator");
Check(proxyWorld.RevealMap().Count == 0, "revealing an already explored map returns no changed rooms");
foreach (var room in revealed) room.Visited = false;

var proxy = new CheatProxy(proxyWorld);
var proxyHistory = new CommandHistory();
proxyHistory.Execute(new RevealMapCommand(proxy));
Check(proxyWorld.Floor.Rooms.Values.All(r => r.Visited), "Reveal Map command works through unlocked Proxy");
proxyHistory.Undo();
Check(beforeReveal.All(pair => pair.Key.Visited == pair.Value), "Proxy command Undo preserves previously explored rooms");
proxyHistory.Redo();
Check(proxyWorld.Floor.Rooms.Values.All(r => r.Visited), "Proxy command Redo reveals again");
proxyHistory.Undo();
proxy.Lock();
Check(proxy.RevealMap().Count == 0 && beforeReveal.All(pair => pair.Key.Visited == pair.Value), "locked Proxy neither reveals nor returns rooms");
proxyHistory.Execute(new RevealMapCommand(proxy));
proxyHistory.Undo();
proxyHistory.Redo();
Check(beforeReveal.All(pair => pair.Key.Visited == pair.Value), "blocked reveal remains harmless through Undo and Redo");

Check(PatternCatalog.All.Select(p => p.Letter).Distinct().Count() == PatternCatalog.All.Count, "pattern catalog letters are unique");
foreach (string name in new[] { "Template Method", "Proxy", "Iterator" })
    Check(PatternCatalog.IsInBuild(PatternCatalog.All.Single(p => p.Name == name)), $"catalog retains {name}");
Check(new[] { "template-method", "proxy", "iterator" }.All(PatternDemos.Names.Contains), "all merged demos remain registered");

Console.WriteLine($"Passed {checks} iterator checks.");

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
    checks++;
}

void VerifyIterator<T>(IEnumerable<T> source, T[] expected, string label)
{
    Check(source.SequenceEqual(expected), $"{label}: order");
    Check(source.SequenceEqual(expected), $"{label}: repeat enumeration");
    Check(((IEnumerable)source).Cast<T>().SequenceEqual(expected), $"{label}: non-generic contract");
    using var first = source.GetEnumerator();
    using var second = source.GetEnumerator();
    Check(Throws<InvalidOperationException>(() => { _ = first.Current; }), $"{label}: Current before start");
    foreach (var item in expected)
        Check(first.MoveNext() && EqualityComparer<T>.Default.Equals(first.Current, item), $"{label}: MoveNext/Current");
    Check(!first.MoveNext() && !first.MoveNext(), $"{label}: stable completion");
    Check(Throws<InvalidOperationException>(() => { _ = first.Current; }), $"{label}: Current after end");
    Check(second.MoveNext() == (expected.Length > 0), $"{label}: independent iterators");
    first.Reset();
    Check(first.MoveNext() == (expected.Length > 0), $"{label}: Reset");
    if (expected.Length > 0)
        Check(EqualityComparer<T>.Default.Equals(first.Current, expected[0]), $"{label}: Reset restores first element");
}

static bool Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return true; }
    return false;
}

static void Connect(Room from, Room to, Direction direction)
{
    from.Doors[(int)direction] = true;
    to.Doors[(int)direction.Opposite()] = true;
}
