# Iterator: three data structures

The Iterator pattern separates how clients process elements from how collections store
and traverse them. This implementation satisfies the requirement to iterate through
different data structures in at least three classes.

## Participants

| Concrete collection/view | Source data structure | Concrete iterator | Element type and order |
|---|---|---|---|
| `RoomTraversal` | `Floor.Rooms`: `Dictionary<(int, int), Room>` with door connections | `BreadthFirstRoomIterator` | `Room`, breadth-first |
| `InventoryCollection` | `Character.Items`: `List<ItemKind>` | `InventoryIterator` | `ItemKind`, acquisition order |
| `CommandHistoryCollection` | `CommandHistory._undo`: `Stack<ICommand>` | `CommandHistoryIterator` | `ICommand`, newest first |

All three collection classes implement the .NET `IEnumerable<T>` contract. All three
iterator classes implement `IEnumerator<T>` with `Current`, `MoveNext()`, `Reset()`
and `Dispose()`. Generic and non-generic enumeration are both supported. The generic
parameter differs because rooms, items and commands are different element types;
the interface operations and client algorithm are the same.

The count is three concrete aggregate classes and three concrete iterator classes,
not the queue and set used internally by one iterator.

## Dictionary: connected rooms

`Floor.TraverseRooms()` starts at the entrance; an optional room selects another start.
The start must be the actual room object belonging to that floor.
Every call to `GetEnumerator()` creates an independent iterator with its own queue
and seen-room set. `MoveNext()` removes the next room from the queue, adds its unseen
neighbors, and exposes the room through `Current`. Neighbors are considered in
Up, Right, Down, Left order. Both rooms must have matching doors.

Breadth-first order visits rooms by increasing number of door connections from the
start. A room is added to the seen set when queued, so cycles never produce duplicate
results. This set is separate from `Room.Visited`, the player's exploration flag.
Combat locks (`Cleared == false`) do not block map traversal. Disconnected rooms are
not returned unless chosen as the start. Generated floors are connected.

`Current` throws before the first successful `MoveNext()` and after completion.
`Reset()` restarts traversal; `Dispose()` releases traversal references in the queue
and set. The floor's room/door topology must remain unchanged during enumeration.
No additional snapshot of the floor is made.

## List: inventory

`Character.Inventory` exposes the existing item list through `InventoryCollection`.
Every `GetEnumerator()` creates an `InventoryIterator` containing a private List
snapshot and an index initially set to -1. Each `MoveNext()` advances the index,
and `Current` returns the item at that position. Duplicate items remain duplicates.
Later additions to the inventory appear in a fresh enumeration, not an active one.

The Character copy constructor uses `original.Inventory` to copy the item list.
Deep clones retain independent item lists and decorator chains. Shallow clones
still share their original list. The existing public `Items` property is preserved.

## Stack: command history

`CommandHistory.Done` returns a `CommandHistoryCollection` over the real undo stack.
Every `CommandHistoryIterator` snapshots the command references and builds a private
Stack in the same newest-first order. `MoveNext()` pops only that private Stack.
It never executes or undoes a command, and never removes anything from the real
history. `Reset()` rebuilds its original Stack snapshot.

An active iterator keeps its membership and ordering even if Undo/Redo changes the
real history. A new iterator sees the latest history. Commands are referenced, not
deep-cloned, so their internal mutable state is not frozen. The F6 command history
and the Command demo already consume `Done`, so they now use this concrete iterator.

## Game integration

`World.RevealMap` collects unexplored rooms through the iterator, marks them explored,
and returns exactly that list through the `ICheats` contract. `RevealMapCommand`
calls `ICheats.RevealMap()` (through `CheatProxy` in the console) and stores the
returned list for Undo. Redo calls the operation again. A locked proxy returns an
empty list without revealing anything, so a blocked reveal cannot change rooms on Undo.
Boss selection and the per-frame network snapshot code keep their existing ordering.
The enemy attack and movement code is unchanged.

```csharp
static void Print<T>(IEnumerable<T> collection, Func<T, string> describe)
{
    using IEnumerator<T> iterator = collection.GetEnumerator();
    while (iterator.MoveNext())
        Console.WriteLine(describe(iterator.Current));
}

Print(floor.TraverseRooms(), room => $"({room.GridX}, {room.GridY})");
Print(player.Character.Inventory, ItemCatalog.Name);
Print(history.Done, command => command.Name);
```

Run the presentation demo with `dotnet run -- --demo iterator`, or from the F6
Patterns tab. Run checks with
`dotnet run --project tests/IteratorChecks/IteratorChecks.csproj`.
See `iterator-class-diagram.mmd` for the UML relationships.

For a presentation: "I implemented three enumerable collection classes over different
data structures: a dictionary of dungeon rooms, a list of inventory items and a stack
of commands. Each has a concrete iterator. The same client uses MoveNext and Current
without knowing the storage or traversal algorithm. Iteration does not change gameplay
state or consume the undo history."
