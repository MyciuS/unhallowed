using Isaac.Game.Commands;
using Isaac.Game.Items;

namespace Isaac.DevTools.Interpreter;

/// <summary>INTERPRETER abstract expression: validates and evaluates a node of the console language.</summary>
public interface IConsoleExpression
{
    int OperationCount { get; }
    void Validate(ConsoleContext context);
    void Interpret(ConsoleContext context);
}

public sealed class GiveItemExpression(ItemKind item) : IConsoleExpression
{
    public ItemKind Item { get; } = item;
    public int OperationCount => 1;
    public void Validate(ConsoleContext context) => context.RequirePlayer();
    public void Interpret(ConsoleContext context) =>
        context.Execute(new GiveItemCommand(context.Cheats, context.RequirePlayer(), Item));
}

public sealed class HealExpression : IConsoleExpression
{
    public int OperationCount => 1;
    public void Validate(ConsoleContext context) => context.RequirePlayer();
    public void Interpret(ConsoleContext context) =>
        context.Execute(new HealCommand(context.Cheats, context.RequirePlayer()));
}

public sealed class RevealMapExpression : IConsoleExpression
{
    public int OperationCount => 1;
    public void Validate(ConsoleContext context) { }
    public void Interpret(ConsoleContext context) => context.Execute(new RevealMapCommand(context.Cheats));
}

public sealed class ToggleCheatExpression(Cheat cheat) : IConsoleExpression
{
    public Cheat Cheat { get; } = cheat;
    public int OperationCount => 1;
    public void Validate(ConsoleContext context) { }
    public void Interpret(ConsoleContext context) => context.Execute(new ToggleCheatCommand(context.Cheats, Cheat));
}

public sealed class HistoryExpression(bool redo) : IConsoleExpression
{
    public bool IsRedo { get; } = redo;
    public int OperationCount => 1;
    public void Validate(ConsoleContext context) { }
    public void Interpret(ConsoleContext context)
    {
        if (IsRedo) context.Redo();
        else context.Undo();
    }
}

/// <summary>Nonterminal: interprets child expressions in written order.</summary>
public sealed class SequenceExpression : IConsoleExpression
{
    public SequenceExpression(params IConsoleExpression[] children)
    {
        ArgumentNullException.ThrowIfNull(children);
        if (children.Length == 0 || children.Any(child => child is null))
            throw new ArgumentException("A sequence needs non-null expressions.", nameof(children));
        long count = children.Sum(child => (long)child.OperationCount);
        if (count > ConsoleInterpreter.MaxOperations)
            throw new ArgumentException("The script contains too many operations.", nameof(children));
        OperationCount = (int)count;
        Children = Array.AsReadOnly((IConsoleExpression[])children.Clone());
    }

    public IReadOnlyList<IConsoleExpression> Children { get; }
    public int OperationCount { get; }
    public void Validate(ConsoleContext context)
    {
        foreach (var child in Children) child.Validate(context);
    }
    public void Interpret(ConsoleContext context)
    {
        foreach (var child in Children) child.Interpret(context);
    }
}

/// <summary>Nonterminal: gives repetition its meaning by interpreting its body Count times.</summary>
public sealed class RepeatExpression : IConsoleExpression
{
    public RepeatExpression(int count, IConsoleExpression body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (count < 1 || count > ConsoleInterpreter.MaxRepeat || (long)count * body.OperationCount > ConsoleInterpreter.MaxOperations)
            throw new ArgumentOutOfRangeException(nameof(count), "Repeat exceeds the language limits.");
        Count = count;
        Body = body;
    }

    public int Count { get; }
    public IConsoleExpression Body { get; }
    public int OperationCount => Count * Body.OperationCount;
    public void Validate(ConsoleContext context) => Body.Validate(context);
    public void Interpret(ConsoleContext context)
    {
        for (int i = 0; i < Count; i++) Body.Interpret(context);
    }
}
