using System.Reflection;
using Isaac;
using Isaac.Demos;
using Isaac.DevTools;
using Isaac.Game;
using Isaac.Game.Commands;
using Isaac.Net;
using Isaac.Screens;

// Uses the real menu, console and game screen, without a window.
int checks = 0;

var screens = new ScreenMediator();
Check(screens.Menu is { Visible: true, AcceptsInput: true } && screens.Play.Session == null, "starts in the menu");

screens.Console.Toggle();
Check(!screens.Menu.AcceptsInput, "the menu ignores keys while the console is open");
screens.Console.Toggle();
Check(screens.Menu.AcceptsInput, "and takes them again once it is closed");

screens.Menu.Choose(0);
var session = (HostSession)screens.Play.Session!;
var world = session.World!;
Check(!screens.Menu.Visible && session.Status == "Singleplayer", "choosing Singleplayer replaces the menu with a game");

screens.Console.Toggle();
uint tick = world.Tick;
session.Update(1f, default);
Check(session.Paused && world.Tick == tick, "opening the console pauses singleplayer");
world.GodMode = false;
world.Players[0].Health = 1;
session.Update(0.1f, default);
Check(session.Latest!.Players[0].Health == 1, "changes made while paused still reach the screen");

var player = world.Players[0];
screens.Console.Run(new HealCommand(world, player));
Check(screens.Console.CanUndo, "a cheat can be undone");
screens.Console.Toggle();
session.Update(0.05f, default);
Check(!session.Paused && world.Tick is > 0 and <= 5, "closing the console continues, without catching up on the paused time");

screens.RestartRun();
Check(!screens.Console.CanUndo && !ReferenceEquals(world.Players[0], player), "a restart makes the console forget the old run");

screens.Console.Toggle();
screens.Console.Run(new HealCommand(world, world.Players[0]));
screens.LeaveGame("Connection lost");
Check(screens.Menu is { Visible: true, Notice: "Connection lost", AcceptsInput: false } && screens.Play.Session == null,
    "a lost game shows the reason in the menu, and the open console keeps the keyboard");
Check(!screens.Console.CanUndo, "leaving drops the old game's cheats");
screens.Console.Toggle();

using (var coop = new HostSession(networked: true, port: 17777))
{
    Check(coop.Error == null, "co-op session started");
    screens.StartSession(coop);
    screens.Console.Toggle();
    coop.Update(0.05f, default);
    // Only one player so far, so the WorldProxy is still waiting and there is no World yet.
    Check(!coop.Paused && coop.World == null && coop.Latest!.Waiting, "co-op waits for a second player, unpaused, while the console is open");
    screens.Console.Toggle();
    screens.LeaveGame();
}

Check(!screens.QuitRequested, "not quitting yet");
screens.Menu.Choose(3);
Check(screens.QuitRequested, "Quit in the menu ends the program");

// The point of the pattern: no colleague holds a reference to another one.
Type[] colleagues = [typeof(Menu), typeof(DevConsole), typeof(PlayScreen)];
foreach (var colleague in colleagues)
    Check(!colleague.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Any(f => colleagues.Contains(f.FieldType) || f.FieldType == typeof(ScreenMediator)),
        $"{colleague.Name} knows only IScreenMediator");

Check(PatternCatalog.IsInBuild(PatternCatalog.All.Single(x => x.Name == "Mediator")), "in the pattern catalog");
Check(PatternDemos.Names.Contains("mediator"), "demo is registered");

Console.WriteLine($"Passed {checks} mediator checks.");

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
    checks++;
}
