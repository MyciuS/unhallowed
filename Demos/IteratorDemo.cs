using Isaac.Game.Dungeon;
using Isaac.Game;
using Isaac.Game.Commands;
using Isaac.Game.Items;

namespace Isaac.Demos;

public static class IteratorDemo
{
    public static void Run()
    {
        var floor = new DungeonFacade(new Random(42)).CreateFloor(1);
        var traversal = floor.TraverseRooms();
        Console.WriteLine("Iterator: 3 collection classes, 3 different data structures");
        Print("RoomTraversal: Dictionary of connected rooms, breadth-first order", traversal,
            room => $"({room.GridX}, {room.GridY}) {room.Kind}");

        using var first = traversal.GetEnumerator();
        using var second = traversal.GetEnumerator();
        first.MoveNext();
        first.MoveNext();
        second.MoveNext();
        Console.WriteLine($"Independent iterators: first is at ({first.Current.GridX}, {first.Current.GridY}), " +
            $"second is still at the entrance ({second.Current.GridX}, {second.Current.GridY}).");
        Console.WriteLine($"Explored rooms after traversal: {floor.Rooms.Values.Count(r => r.Visited)} (unchanged).");

        var world = new World();
        var player = world.AddPlayer(0);
        var history = new CommandHistory();
        history.Execute(new GiveItemCommand(world, player, ItemKind.DamageUp));
        history.Execute(new GiveItemCommand(world, player, ItemKind.SpeedUp));
        history.Execute(new HealCommand(world, player));

        Print("InventoryCollection: List of items, acquisition order", player.Character.Inventory, ItemCatalog.Name);
        Print("CommandHistoryCollection: Stack of commands, newest first", history.Done, command => command.Name);
        history.Undo();
        Console.WriteLine($"Undo after iteration still works; redo available: {history.CanRedo}.");
    }

    // One client uses the same interface operations for all three data structures.
    private static void Print<T>(string title, IEnumerable<T> collection, Func<T, string> describe)
    {
        Console.WriteLine();
        Console.WriteLine(title);
        using IEnumerator<T> iterator = collection.GetEnumerator();
        while (iterator.MoveNext())
            Console.WriteLine($"  {describe(iterator.Current)}");
    }
}
