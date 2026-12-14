using Isaac.DevTools.Interpreter;
using Isaac.Game;
using Isaac.Game.Cheats;
using Isaac.Game.Commands;

namespace Isaac.Demos;

public static class InterpreterDemo
{
    public static void Run()
    {
        Console.WriteLine("INTERPRETER: console text -> parser -> expression tree -> Interpret(context)");
        Console.WriteLine("  Terminals: heal, give <item>, reveal_map, toggle <cheat>, undo, redo");
        Console.WriteLine("  Nonterminals: sequences separated by ';', repeat N (script)");
        var world = new World();
        var player = world.AddPlayer(0);
        var history = new CommandHistory();
        var proxy = new CheatProxy(world);
        var context = new ConsoleContext(proxy, history, player);
        string script = "repeat 3 (give damage_up); heal; reveal_map";
        var expression = ConsoleParser.Parse(script);
        Console.WriteLine($"  Tree: {expression.GetType().Name} -> RepeatExpression(3, GiveItemExpression), HealExpression, RevealMapExpression");
        Run(script, context);
        Console.WriteLine($"  Player: items={player.Items.Count}, damage={player.Stats.Damage}, health={player.Health}");
        Run("undo; redo", context);
        Run("give speed_up; not_a_command", context);
        Console.WriteLine("  Invalid scripts are parsed fully before any operations run.");
        proxy.Lock();
        Run("give speed_up", context);
        Console.WriteLine("  Command handles undo; Proxy controls access; Interpreter gives meaning to the language.");
    }

    private static void Run(string text, ConsoleContext context)
    {
        Console.WriteLine($"> {text}");
        try { Console.WriteLine($"  OK: {ConsoleInterpreter.Execute(text, context)} operation(s)."); }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            Console.WriteLine($"  Error: {ex.Message}");
        }
    }
}
