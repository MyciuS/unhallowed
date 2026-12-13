using System.Collections;

namespace Isaac.Game.Commands;

/// <summary>ITERATOR aggregate: a read-only traversal view of the undo Stack, newest command first.</summary>
public sealed class CommandHistoryCollection : IEnumerable<ICommand>
{
    private readonly Stack<ICommand> _commands;

    internal CommandHistoryCollection(Stack<ICommand> commands) => _commands = commands;

    public IEnumerator<ICommand> GetEnumerator() => new CommandHistoryIterator(_commands);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Pops a private Stack snapshot, never the real undo history. Reset restores that snapshot.</summary>
public sealed class CommandHistoryIterator : IEnumerator<ICommand>
{
    private readonly ICommand[] _snapshot;
    private readonly Stack<ICommand> _remaining = new();
    private ICommand? _current;

    internal CommandHistoryIterator(Stack<ICommand> commands)
    {
        _snapshot = commands.ToArray();
        Reset();
    }

    public ICommand Current => _current ?? throw new InvalidOperationException("The iterator is not positioned on a command.");

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        _current = null;
        if (!_remaining.TryPop(out var command)) return false;
        _current = command;
        return true;
    }

    public void Reset()
    {
        _current = null;
        _remaining.Clear();
        for (int i = _snapshot.Length - 1; i >= 0; i--)
            _remaining.Push(_snapshot[i]);
    }

    public void Dispose()
    {
        _current = null;
        _remaining.Clear();
    }
}
