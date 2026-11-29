using System.Collections;

namespace Isaac.Game.Dungeon;

/// <summary>ITERATOR pattern, the aggregate: creates independent traversals of a floor's connected rooms.</summary>
public sealed class RoomTraversal : IEnumerable<Room>
{
    private readonly Floor _floor;
    private readonly Room _start;

    public RoomTraversal(Floor floor, Room start)
    {
        ArgumentNullException.ThrowIfNull(floor);
        ArgumentNullException.ThrowIfNull(start);
        if (!ReferenceEquals(floor.Rooms.GetValueOrDefault((start.GridX, start.GridY)), start))
            throw new ArgumentException("The start room must belong to the floor.", nameof(start));

        _floor = floor;
        _start = start;
    }

    public IEnumerator<Room> GetEnumerator() => new BreadthFirstRoomIterator(_floor, _start);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// ITERATOR pattern, the concrete iterator: visits each reachable room once, nearest first.
/// Doors are map connections, even when combat temporarily locks them. Floor topology must
/// stay unchanged during enumeration; gameplay flags such as Room.Visited may change.
/// </summary>
public sealed class BreadthFirstRoomIterator : IEnumerator<Room>
{
    private static readonly Direction[] Directions =
        [Direction.Up, Direction.Right, Direction.Down, Direction.Left];

    private readonly Floor _floor;
    private readonly Room _start;
    private readonly Queue<Room> _pending = new();
    private readonly HashSet<Room> _seen = new();
    private Room? _current;

    internal BreadthFirstRoomIterator(Floor floor, Room start)
    {
        _floor = floor;
        _start = start;
        Reset();
    }

    public Room Current => _current ?? throw new InvalidOperationException("The iterator is not positioned on a room.");

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        _current = null;
        if (!_pending.TryDequeue(out var room)) return false;

        foreach (var direction in Directions)
        {
            if (room.HasDoor(direction)
                && _floor.Neighbor(room, direction) is { } neighbor
                && neighbor.HasDoor(direction.Opposite())
                && _seen.Add(neighbor))
                _pending.Enqueue(neighbor);
        }

        _current = room;
        return true;
    }

    public void Reset()
    {
        _current = null;
        _pending.Clear();
        _seen.Clear();
        _seen.Add(_start);
        _pending.Enqueue(_start);
    }

    public void Dispose()
    {
        _current = null;
        _pending.Clear();
        _seen.Clear();
    }
}
