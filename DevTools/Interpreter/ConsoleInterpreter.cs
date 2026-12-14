namespace Isaac.DevTools.Interpreter;

public static class ConsoleInterpreter
{
    public const int MaxInputLength = 512;
    public const int MaxRepeat = 20;
    public const int MaxDepth = 8;
    public const int MaxOperations = 100;

    public static int Execute(string text, ConsoleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var expression = ConsoleParser.Parse(text);
        context.EnsureUnlocked();
        // Validate every branch before a syntactically valid script can change the game.
        expression.Validate(context);
        expression.Interpret(context);
        return expression.OperationCount;
    }
}
