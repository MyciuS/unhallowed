using Isaac.Game.Cheats;
using Isaac.Game.Commands;
using Isaac.Game.Entities;

namespace Isaac.DevTools.Interpreter;

/// <summary>INTERPRETER context: shared command receiver, history and optional local player.</summary>
public sealed class ConsoleContext(CheatProxy cheats, CommandHistory history, Player? player)
{
    public CheatProxy Cheats { get; } = cheats;
    public CommandHistory History { get; } = history;
    public Player? Player { get; } = player;

    public void EnsureUnlocked()
    {
        if (Cheats.Locked) throw new InvalidOperationException("Blocked: cheats are locked.");
    }

    public Player RequirePlayer() => Player ?? throw new InvalidOperationException("This command needs a local player.");

    public void Execute(ICommand command)
    {
        EnsureUnlocked();
        History.Execute(command);
    }

    public void Undo()
    {
        EnsureUnlocked();
        History.Undo();
    }

    public void Redo()
    {
        EnsureUnlocked();
        History.Redo();
    }
}
