using System.Numerics;
using Isaac.Core;
using Isaac.Game;
using Isaac.Game.Cheats;
using Isaac.Game.Commands;
using Isaac.Game.Entities;
using Isaac.Game.Items;
using Isaac.Game.Visitors;
using Isaac.Net;
using Isaac.Rendering;
using Isaac.Screens;
using Raylib_cs;

namespace Isaac.DevTools;

/// <summary>
/// In-game developer console, opened with F6. The Cheats tab changes the <see cref="World"/>
/// directly, so it only works where the World lives: in singleplayer and for the host of a
/// co-op game. The Patterns tab lists the course's required patterns and runs their demos.
/// COMMAND pattern, the Client: the undoable cheats are made into commands and run through a
/// <see cref="CommandHistory"/>, so Undo and Redo (Ctrl+Z, Ctrl+Y) can step back through them.
/// PROXY pattern, the Client: every cheat goes through a <see cref="CheatProxy"/>, never straight
/// to the World, so the cheats can be locked.
/// MEDIATOR pattern, a Colleague: it tells the mediator when it opens, closes or wants a restart,
/// and the mediator hands it the session to work on.
/// </summary>
public sealed class DevConsole(IScreenMediator mediator)
{
    private enum Tab { Cheats, Patterns }

    private const int Left = 50;
    private const int Top = 92;
    private const int ButtonW = 250, ButtonH = 34, Gap = 8;
    private const int PatternW = 280;
    private const int OutputSize = 12, OutputLine = 14;

    private static readonly Rectangle Panel = new(30, 30, Config.ScreenW - 60, Config.ScreenH - 60);
    private static readonly Color PanelColor = new(14, 11, 10, 240);
    private static readonly Color Border = new(90, 70, 58, 255);
    private static readonly Color ButtonColor = new(52, 40, 34, 255);
    private static readonly Color ButtonHover = new(84, 64, 52, 255);
    private static readonly Color ButtonOn = new(56, 120, 56, 255);
    private static readonly Color Good = new(120, 210, 120, 255);
    private static readonly Color Bad = new(214, 96, 80, 255);
    private static readonly Color Warning = new(250, 220, 70, 255);

    private static readonly (string Label, ItemKind Item)[] ItemCheats =
    [
        ("Damage Up", ItemKind.DamageUp),
        ("Tears Up", ItemKind.TearsUp),
        ("Speed Up", ItemKind.SpeedUp),
        ("Range Up", ItemKind.RangeUp),
        ("HP Up (+1 heart)", ItemKind.HeartContainer),
        ("Holy Mantle", ItemKind.HolyMantle),
        ("Wafer", ItemKind.Wafer),
    ];

    private static readonly RaylibCanvas Canvas = new();

    private readonly DemoRunner _demos = new();
    private readonly CommandHistory _history = new();
    private IGameSession? _session;
    private CheatProxy _cheats = null!; // set whenever the session has a World
    private Tab _tab = Tab.Cheats;
    private int _selected;
    private int _scroll;
    private string _status = "";
    private bool _showHitboxes;
    private Font _mono;
    private bool _monoLoaded;

    public bool IsOpen { get; private set; }

    private World? World => (_session as HostSession)?.World;

    public bool CanUndo => _history.CanUndo;

    /// <summary>Starts working on another session, or on none. Old commands act on the old World's players, so they are dropped.</summary>
    public void UseSession(IGameSession? session)
    {
        _session = session;
        _status = "";
        ForgetHistory();
        if (World is { } world) _cheats = new CheatProxy(world);
    }

    public void ForgetHistory() => _history.Clear();

    public void Toggle()
    {
        IsOpen = !IsOpen;
        mediator.ConsoleToggled(IsOpen);
    }

    /// <summary>
    /// Handles the keys that open and close the console. Call after the menu and the game handled
    /// theirs, so the Esc that closes the console is not used twice.
    /// </summary>
    public void Update()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.F6) || IsOpen && Raylib.IsKeyPressed(KeyboardKey.Escape))
            Toggle();

        _demos.Poll();
        if (IsOpen && _tab == Tab.Patterns)
            _scroll = Math.Max(0, _scroll - (int)(Raylib.GetMouseWheelMove() * 3));
    }

    /// <summary>Draws the console on top of everything and runs whatever was clicked.</summary>
    public void Draw()
    {
        var world = World;
        if (_showHitboxes) world?.Accept(new HitboxVisitor(Canvas));
        if (!IsOpen)
        {
            if (world != null) DrawActiveCheats(world);
            return;
        }

        Raylib.DrawRectangleRec(Panel, PanelColor);
        Raylib.DrawRectangleLinesEx(Panel, 2, Border);
        Raylib.DrawText("DEV CONSOLE", Left, 44, 22, Renderer.Text);
        Raylib.DrawText("F6 or Esc to close", Left + 180, 50, 14, Renderer.TextDim);
        if (Button(new Rectangle(Panel.X + Panel.Width - 290, 40, 130, 32), "Cheats", _tab == Tab.Cheats)) _tab = Tab.Cheats;
        if (Button(new Rectangle(Panel.X + Panel.Width - 150, 40, 130, 32), "Patterns", _tab == Tab.Patterns)) _tab = Tab.Patterns;

        if (_tab == Tab.Cheats) DrawCheats(_session, world);
        else DrawPatterns();
    }

    // ---------------------------------------------------------------- cheats

    private void DrawCheats(IGameSession? session, World? world)
    {
        if (session == null || world == null)
        {
            string why = session == null
                ? "Start a game first: Singleplayer or Host Co-op."
                : "Cheats only work for the host. The host runs the only real copy of the game; " +
                  "a joined player can send nothing but movement and shooting, so nobody can cheat from a client.";
            DrawWrapped(why, Left, Top, (int)Panel.Width - 40, 18, Renderer.Text);
            return;
        }

        HandleUndoKeys();

        world.Players.TryGetValue(session.LocalPlayerId, out var me);
        DrawPlayerColumn(world, me);
        DrawWorldColumn(world);
        DrawToggleColumn(world);

        int y = Top + 28 + (ItemCheats.Length + 1) * (ButtonH + Gap) + 10; // below the items and the heal button
        if (me != null)
            Raylib.DrawText(
                $"P{me.Id + 1} {me.Character.Name}   HP {me.Health}/{me.Stats.MaxHealth}   DMG {me.Stats.Damage:0.#}" +
                $"   TEARS/S {1 / me.Stats.FireDelay:0.#}   SPEED {me.Stats.Speed:0}   ITEMS {me.Items.Count}",
                Left, y, 18, Renderer.Text);
        Raylib.DrawText($"Floor {world.Floor.Number}   Room {world.Room.Kind}   Enemies {world.Enemies.Count}   Score {world.Score}",
            Left, y + 28, 18, Renderer.TextDim);
        Raylib.DrawText(_status, Left, y + 64, 18, Good);
    }

    private void DrawPlayerColumn(World world, Player? me)
    {
        int x = Left;
        Raylib.DrawText("YOUR PLAYER", x, Top, 16, Renderer.TextDim);
        int y = Top + 28;
        foreach (var (label, item) in ItemCheats)
        {
            if (Button(new Rectangle(x, y, ButtonW, ButtonH), label, enabled: me is { Alive: true }))
                Run(new GiveItemCommand(_cheats, me!, item));
            y += ButtonH + Gap;
        }
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), "Full heal / revive", enabled: me != null))
            Run(new HealCommand(_cheats, me!));
    }

    private void DrawWorldColumn(World world)
    {
        int x = Left + ButtonW + 40;
        Raylib.DrawText("ROOM AND FLOOR", x, Top, 16, Renderer.TextDim);
        int y = Top + 28;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), "Kill all enemies", enabled: world.Enemies.Count > 0))
        {
            _status = world.Enemies.Count == 1 ? "Killed 1 enemy" : $"Killed {world.Enemies.Count} enemies";
            _cheats.KillAllEnemies();
            if (_cheats.Locked) _status = LockedMessage;
        }
        y += ButtonH + Gap;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), "Go to boss room"))
        {
            _status = _cheats.EnterBossRoom() ? "Entered the boss room" : "No other boss room left to fight on this floor";
            if (_cheats.Locked) _status = LockedMessage;
        }
        y += ButtonH + Gap;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), "Next floor"))
        {
            _cheats.SkipToNextFloor();
            _status = $"Skipped to floor {world.Floor.Number}";
            if (_cheats.Locked) _status = LockedMessage;
        }
        y += ButtonH + Gap;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), "Reveal map"))
            Run(new RevealMapCommand(_cheats));
        y += ButtonH + Gap;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), "Restart run"))
        {
            mediator.RestartRun();
            _status = "Run restarted";
        }
        y += ButtonH + Gap;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), "Room report"))
        {
            var report = new RoomReportVisitor();
            world.Accept(report);
            foreach (string line in report.Lines)
                GameLogger.Instance.Log(line);
            _status = $"Room report written to {GameLogger.FileName}";
        }
    }

    private void DrawToggleColumn(World world)
    {
        int x = Left + (ButtonW + 40) * 2;
        Raylib.DrawText("TOGGLES", x, Top, 16, Renderer.TextDim);
        int y = Top + 28;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), $"God mode: {OnOff(world.GodMode)}", world.GodMode))
            Run(new ToggleCheatCommand(_cheats, Cheat.GodMode));
        y += ButtonH + Gap;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), $"One-shot kills: {OnOff(world.OneShotKills)}", world.OneShotKills))
            Run(new ToggleCheatCommand(_cheats, Cheat.OneShotKills));
        y += ButtonH + Gap;
        // Only changes what this screen shows, so it is neither a cheat nor something to undo.
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), $"Show hitboxes: {OnOff(_showHitboxes)}", _showHitboxes))
            _showHitboxes = !_showHitboxes;
        y += ButtonH + Gap;
        if (Button(new Rectangle(x, y, ButtonW, ButtonH), _cheats.Locked ? "Cheats locked" : "Lock cheats", _cheats.Locked))
        {
            _cheats.Lock();
            _status = "Cheats are locked until you quit this game";
        }
        y += ButtonH + Gap;
        DrawHistory(x, y);
    }

    // -------------------------------------------------------------- commands

    private const string LockedMessage = "Blocked: cheats are locked";

    /// <summary>Runs a cheat and remembers it for undo.</summary>
    public void Run(ICommand command)
    {
        if (_cheats.Locked)
        {
            // The proxy blocks it anyway, but then it would show up in the history
            // as if it happened, so it is run without saving it.
            command.Execute();
            _status = LockedMessage;
            return;
        }
        _history.Execute(command);
        _status = command.Name;
    }

    private void Undo()
    {
        // Undo changes the game too, so it is not allowed once cheats are locked.
        if (_cheats.Locked)
        {
            _status = LockedMessage;
            return;
        }
        var command = _history.Undo();
        if (command != null) _status = $"Undid: {command.Name}";
    }

    private void Redo()
    {
        // Redo changes the game too, so it is not allowed once cheats are locked.
        if (_cheats.Locked)
        {
            _status = LockedMessage;
            return;
        }
        var command = _history.Redo();
        if (command != null) _status = $"Redid: {command.Name}";
    }

    private void HandleUndoKeys()
    {
        bool ctrl = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
        if (!ctrl) return;
        if (Raylib.IsKeyPressed(KeyboardKey.Z)) Undo();
        else if (Raylib.IsKeyPressed(KeyboardKey.Y)) Redo();
    }

    /// <summary>Undo and Redo buttons, and the last few commands, newest first.</summary>
    private void DrawHistory(int x, int y)
    {
        int half = (ButtonW - Gap) / 2;
        if (Button(new Rectangle(x, y, half, ButtonH), "Undo (Ctrl+Z)", enabled: _history.CanUndo)) Undo();
        if (Button(new Rectangle(x + half + Gap, y, half, ButtonH), "Redo (Ctrl+Y)", enabled: _history.CanRedo)) Redo();
        y += ButtonH + Gap;
        Raylib.DrawText("LAST ACTIONS", x, y, 14, Renderer.TextDim);
        y += 20;
        foreach (var command in _history.Done.Take(4))
        {
            Raylib.DrawText(command.Name, x, y, 14, Renderer.Text);
            y += 18;
        }
        if (!_history.CanUndo)
        {
            Raylib.DrawText("Nothing to undo yet.", x, y, 14, Renderer.TextDim);
            Raylib.DrawText("Kill all, boss room, next floor and", x, y + 22, 12, Renderer.TextDim);
            Raylib.DrawText("restart change the room, so no undo.", x, y + 36, 12, Renderer.TextDim);
        }
    }

    private static string OnOff(bool on) => on ? "ON" : "OFF";

    private static void DrawActiveCheats(World world)
    {
        string text = (world.GodMode ? "GOD MODE  " : "") + (world.OneShotKills ? "ONE-SHOT KILLS  " : "");
        if (text.Length > 0)
            Raylib.DrawText(text + "(F6)", 8, Config.ScreenH - 38, 14, Warning);
    }

    // -------------------------------------------------------------- patterns

    private void DrawPatterns()
    {
        var patterns = PatternCatalog.All;
        int y = Top;
        int rowH = Math.Min(ButtonH + 4, ((int)(Panel.Y + Panel.Height) - 10 - Top) / patterns.Count);
        int buttonH = rowH - 4;
        for (int i = 0; i < patterns.Count; i++)
        {
            var p = patterns[i];
            if (Button(new Rectangle(Left, y, PatternW, buttonH), "", i == _selected))
            {
                _selected = i;
                _scroll = 0;
            }
            Raylib.DrawText($"{p.Letter}  {p.Name}", Left + 10, y + (buttonH - 16) / 2, 16, Renderer.Text);
            bool merged = PatternCatalog.IsInBuild(p);
            string tag = merged ? "in build" : "missing";
            Raylib.DrawText(tag, Left + PatternW - 10 - Raylib.MeasureText(tag, 14), y + (buttonH - 14) / 2, 14, merged ? Good : Bad);
            y += rowH;
        }
        DrawPatternDetails(patterns[_selected]);
    }

    private void DrawPatternDetails(PatternInfo pattern)
    {
        int x = Left + PatternW + 20;
        int width = (int)(Panel.X + Panel.Width) - 20 - x;
        bool merged = PatternCatalog.IsInBuild(pattern);
        string? demo = PatternCatalog.DemoFor(pattern);

        Raylib.DrawText(pattern.Name, x, Top, 26, Renderer.Text);
        int y = DrawWrapped($"Requirement 10.{pattern.Letter}: {pattern.Requirement}", x, Top + 36, width, 16, Renderer.Text);
        Raylib.DrawText($"Code: {pattern.Where}", x, y + 6, 16, Renderer.TextDim);
        Raylib.DrawText(merged ? "In this build" : "Not in this build yet", x, y + 30, 16, merged ? Good : Bad);
        Raylib.DrawText(demo != null ? $"Demo: dotnet run -- --demo {demo}" : "No --demo for it yet", x, y + 54, 16, Renderer.TextDim);

        var run = new Rectangle(x + width - 150, y + 30, 150, ButtonH);
        if (Button(run, _demos.Running != null ? "Running..." : "Run demo", enabled: demo != null && _demos.Running == null))
        {
            _demos.Start(demo!);
            _scroll = 0;
        }

        DrawDemoOutput(new Rectangle(x, y + 84, width, Panel.Y + Panel.Height - 20 - (y + 84)));
    }

    private void DrawDemoOutput(Rectangle box)
    {
        Raylib.DrawRectangleRec(box, Color.Black);
        Raylib.DrawRectangleLinesEx(box, 1, Border);
        IReadOnlyList<string> lines = _demos.Running != null ? [$"Running --demo {_demos.Running} ..."]
            : _demos.Finished != null ? _demos.Lines
            : ["Pick a pattern and press Run demo. The output is the same as in the terminal."];

        int visible = (int)(box.Height - 12) / OutputLine;
        _scroll = Math.Min(_scroll, Math.Max(0, lines.Count - visible));

        Raylib.BeginScissorMode((int)box.X + 1, (int)box.Y + 1, (int)box.Width - 2, (int)box.Height - 2);
        for (int i = 0; i < visible && _scroll + i < lines.Count; i++)
            Raylib.DrawTextEx(Mono, lines[_scroll + i], new Vector2(box.X + 8, box.Y + 6 + i * OutputLine), OutputSize, 0, Renderer.Text);
        Raylib.EndScissorMode();

        if (lines.Count > visible)
            Raylib.DrawText($"{_scroll + 1}-{Math.Min(lines.Count, _scroll + visible)} of {lines.Count}  (mouse wheel)",
                (int)box.X, (int)(box.Y + box.Height + 2), 12, Renderer.TextDim);
    }

    // The demos print tables, which only line up in a monospaced font.
    private Font Mono
    {
        get
        {
            if (_monoLoaded) return _mono;
            string consolas = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "consola.ttf");
            if (File.Exists(consolas))
            {
                _mono = Raylib.LoadFontEx(consolas, OutputSize * 2, null!, 0);
                Raylib.SetTextureFilter(_mono.Texture, TextureFilter.Bilinear);
            }
            else
            {
                // Raylib's default font is shared with all other text, so its filter is left alone.
                _mono = Raylib.GetFontDefault();
            }
            _monoLoaded = true;
            return _mono;
        }
    }

    // ---------------------------------------------------------------- widgets

    private static bool Button(Rectangle r, string label, bool active = false, bool enabled = true)
    {
        bool hover = enabled && Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), r);
        Raylib.DrawRectangleRec(r, active ? ButtonOn : hover ? ButtonHover : ButtonColor);
        Raylib.DrawRectangleLinesEx(r, 1, Border);
        if (label.Length > 0)
        {
            int w = Raylib.MeasureText(label, 16);
            Raylib.DrawText(label, (int)(r.X + (r.Width - w) / 2), (int)(r.Y + (r.Height - 16) / 2), 16,
                enabled ? Renderer.Text : Renderer.TextDim);
        }
        return hover && Raylib.IsMouseButtonPressed(MouseButton.Left);
    }

    /// <returns>The y just below the last line.</returns>
    private static int DrawWrapped(string text, int x, int y, int width, int size, Color color)
    {
        string line = "";
        foreach (string word in text.Split(' '))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Raylib.MeasureText(next, size) > width)
            {
                Raylib.DrawText(line, x, y, size, color);
                y += size + 6;
                line = word;
            }
            else
            {
                line = next;
            }
        }
        Raylib.DrawText(line, x, y, size, color);
        return y + size + 6;
    }
}
