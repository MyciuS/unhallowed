using Isaac.Core;
using Isaac.Game;
using Isaac.Game.Commands;
using Isaac.Game.Entities;
using Isaac.Game.Items;
using Isaac.Net;
using Isaac.Screens;

namespace Isaac.Demos;

/// <summary>
/// MEDIATOR pattern demo. Uses the real menu, dev console and game screen without a window, and
/// shows after each action what the mediator made the other two do.
/// </summary>
public static class MediatorDemo
{
    public static void Run()
    {
        Console.WriteLine("MEDIATOR: the menu, the dev console and the game screen only talk to ScreenMediator");
        Console.WriteLine();
        Console.WriteLine("  Mediator            IScreenMediator: StartSession, LeaveGame, RestartRun, ConsoleToggled, Quit");
        Console.WriteLine("  Concrete mediator   ScreenMediator");
        Console.WriteLine("  Colleagues          Menu, DevConsole, PlayScreen (none of them knows another)");
        Console.WriteLine();

        var screens = new ScreenMediator();
        Show("program start", screens);

        screens.Menu.Choose(0);
        Show("Menu: Singleplayer", screens);

        screens.Console.Toggle();
        Show("DevConsole: opened", screens);

        var world = ((HostSession)screens.Play.Session!).World!;
        uint tick = world.Tick;
        screens.Play.Session.Update(1f, default);
        Console.WriteLine($"    one second passes: the game moved {world.Tick - tick} ticks, it is paused");

        screens.Console.Run(new GiveItemCommand(world, world.Players[0], ItemKind.HolyMantle));
        Show("DevConsole: gave an item", screens);

        screens.Console.Toggle();
        Show("DevConsole: closed", screens);

        tick = world.Tick;
        screens.Play.Session.Update(Config.TickDt * 3, default);
        Console.WriteLine($"    the game runs again: {world.Tick - tick} ticks");

        screens.RestartRun();
        Show("PlayScreen: R pressed", screens);

        screens.LeaveGame();
        Show("PlayScreen: Esc pressed", screens);

        ShowObserver();
    }

    private static void Show(string action, ScreenMediator s) =>
        Console.WriteLine(
            $"  {action,-25}menu {(s.Menu.Visible ? "shown " : "hidden")}  game {(s.Play.Session == null ? "none   " : s.Play.Session.Paused ? "paused " : "running")}" +
            $"  console {(s.Console.IsOpen ? "open  " : "closed")}  can undo {(s.Console.CanUndo ? "yes" : "no")}");

    private static void ShowObserver()
    {
        Console.WriteLine();
        Console.WriteLine("== How Observer differs: the EventBus ==");
        var bus = new EventBus();
        var enemy = new GaperEnemy(default, 1);
        bus.Publish(new EnemyKilled(enemy));
        Console.WriteLine("  Nobody subscribed: Publish() still works, nothing happens, and the sender cannot tell.");
        var score = new ScoreKeeper(bus);
        bus.Publish(new EnemyKilled(enemy));
        Console.WriteLine($"  ScoreKeeper subscribed: it decides by itself to add {score.Score} points.");
        Console.WriteLine();
        Console.WriteLine("  Observer  one sender announces what happened; each listener holds its own rule.");
        Console.WriteLine("  Mediator  a colleague asks for something; the mediator knows every colleague and holds the rules.");
    }
}
