using System.Numerics;
using Isaac.Core;
using Isaac.Game;
using Isaac.Game.Cheats;
using Isaac.Game.Commands;
using Isaac.Game.Entities;
using Isaac.Game.Items;
using Isaac.Net;
using Isaac.Rendering;
using Isaac.DevTools.Interpreter;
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
/// </summary>
public sealed class DevConsole
{
    private enum Tab { Cheats, Console, Patterns }

    private const int Left = 50;
    private const int Top = 92;
    private const int ButtonW = 250, ButtonH = 34, Gap = 8;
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
    ];

    private readonly DemoRunner _demos = new();
    private readonly CommandHistory _history = new();
    private World? _historyWorld; // the commands in the history act on this World's players
    private CheatProxy _cheats = null!; // made together with the history, for the same World
    private Tab _tab = Tab.Cheats;
    private int _selected;
    private int _patternOffset;
    private int _scroll;
    private Rectangle _outputBox;
    private string _status = "";
    private Font _mono;
    private bool _monoLoaded;
    private readonly ConsoleInputBuffer _commandInput = new();
    private readonly List<string> _commandOutput = new();
    private bool _commandFocused = true;
    private bool _submitCommand;
    private int _commandScroll;

    public bool IsOpen { get; private set; }
    public bool CapturesGameInput => IsOpen && _tab == Tab.Console;

    /// <summary>
    /// Handles console keys before the game handles Esc. The Console tab captures local gameplay
    /// input, while the host keeps simulating for connected players.
    /// </summary>
    public void Update()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.F6))
            IsOpen = !IsOpen;
        else if (IsOpen && Raylib.IsKeyPressed(KeyboardKey.Escape))
            IsOpen = false;

        _demos.Poll();
        if (IsOpen && _tab == Tab.Console) UpdateCommandInput();
        if (IsOpen && _tab == Tab.Patterns)
        {
            float wheel = Raylib.GetMouseWheelMove();
            var mouse = Raylib.GetMousePosition();
            int steps = (int)MathF.Ceiling(MathF.Abs(wheel) * 3);
            if (wheel != 0 && Raylib.CheckCollisionPointRec(mouse, PatternListArea))
                _patternOffset = Math.Clamp(_patternOffset - Math.Sign(wheel) * steps,
                    0, Math.Max(0, PatternCatalog.All.Count - VisiblePatternRows));
            else if (wheel != 0 && Raylib.CheckCollisionPointRec(mouse, _outputBox))
                _scroll = Math.Max(0, _scroll - Math.Sign(wheel) * steps);
        }
    }

    /// <summary>Draws the console on top of everything and runs whatever was clicked.</summary>
    public void Draw(IGameSession? session)
    {
        var world = (session as HostSession)?.World;
        if (!IsOpen)
        {
            if (world != null) DrawActiveCheats(world);
            return;
        }

        Raylib.DrawRectangleRec(Panel, PanelColor);
        Raylib.DrawRectangleLinesEx(Panel, 2, Border);
        Raylib.DrawText("DEV CONSOLE", Left, 44, 22, Renderer.Text);
        Raylib.DrawText("F6 or Esc to close", Left + 180, 50, 14, Renderer.TextDim);
        if (Button(new Rectangle(Panel.X + Panel.Width - 338, 40, 102, 32), "Cheats", _tab == Tab.Cheats)) _tab = Tab.Cheats;
        if (Button(new Rectangle(Panel.X + Panel.Width - 224, 40, 102, 32), "Console", _tab == Tab.Console))
        {
            _tab = Tab.Console;
            _commandFocused = true;
        }
        if (Button(new Rectangle(Panel.X + Panel.Width - 110, 40, 102, 32), "Patterns", _tab == Tab.Patterns)) _tab = Tab.Patterns;

        if (world != null && world != _historyWorld)
        {
            _history.Clear();
            _historyWorld = world;
            _cheats = new CheatProxy(world);
        }

        if (_tab == Tab.Cheats) DrawCheats(session, world);
        else if (_tab == Tab.Console) DrawCommandConsole(session, world);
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
        DrawWorldColumn(session, world);
        DrawToggleColumn(world);

        int y = Top + 28 + 6 * (ButtonH + Gap) + 10;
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

    private void DrawWorldColumn(IGameSession session, World world)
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
            session.RequestRestart();
            // The restart replaces every player, so the old commands have nothing left to undo.
            _history.Clear();
            _status = "Run restarted";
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

    private void Run(ICommand command)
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

    private static Rectangle CommandInputArea => new(Left, Top + 30, Panel.Width - 152, ButtonH);
    private static Rectangle CommandOutputArea => new(Left, Top + 80, Panel.Width - 40, Panel.Y + Panel.Height - Top - 100);

    private void UpdateCommandInput()
    {
        if (Raylib.IsMouseButtonPressed(MouseButton.Left))
            _commandFocused = Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), CommandInputArea);
        if (Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), CommandOutputArea))
            _commandScroll = Math.Max(0, _commandScroll - (int)(Raylib.GetMouseWheelMove() * 3));
        if (!_commandFocused) return;
        bool ctrl = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
        if (ctrl) return;
        int codepoint;
        while ((codepoint = Raylib.GetCharPressed()) != 0)
            if (codepoint >= 32 && codepoint <= 126) _commandInput.Insert(((char)codepoint).ToString());
        if (Pressed(KeyboardKey.Backspace)) _commandInput.Backspace();
        if (Pressed(KeyboardKey.Delete)) _commandInput.Delete();
        if (Pressed(KeyboardKey.Left)) _commandInput.Move(-1);
        if (Pressed(KeyboardKey.Right)) _commandInput.Move(1);
        if (Raylib.IsKeyPressed(KeyboardKey.Home)) _commandInput.Home();
        if (Raylib.IsKeyPressed(KeyboardKey.End)) _commandInput.End();
        if (Raylib.IsKeyPressed(KeyboardKey.Up)) _commandInput.Recall(-1);
        if (Raylib.IsKeyPressed(KeyboardKey.Down)) _commandInput.Recall(1);
        if (Raylib.IsKeyPressed(KeyboardKey.Enter)) _submitCommand = true;
    }

    private static bool Pressed(KeyboardKey key) => Raylib.IsKeyPressed(key) || Raylib.IsKeyPressedRepeat(key);

    private void DrawCommandConsole(IGameSession? session, World? world)
    {
        Raylib.DrawText("CONSOLE", Left, Top, 16, Renderer.Text);
        Raylib.DrawText(world == null ? "No local game" : _cheats.Locked ? "Cheats locked" : "Local commands",
            Left + 120, Top, 16, world == null || _cheats.Locked ? Bad : Good);
        if (world != null) HandleUndoKeys();

        var input = CommandInputArea;
        Raylib.DrawRectangleRec(input, Color.Black);
        Raylib.DrawRectangleLinesEx(input, 1, _commandFocused ? Good : Border);
        float caretWidth = Raylib.MeasureTextEx(Mono, _commandInput.Text[.._commandInput.Cursor], 16, 0).X;
        float offset = Math.Max(0, caretWidth - (input.Width - 24));
        Raylib.BeginScissorMode((int)input.X + 2, (int)input.Y + 2, (int)input.Width - 4, (int)input.Height - 4);
        Raylib.DrawTextEx(Mono, _commandInput.Text.Length == 0 ? "heal; repeat 3 (give damage_up)" : _commandInput.Text,
            new Vector2(input.X + 10 - offset, input.Y + 9), 16, 0, _commandInput.Text.Length == 0 ? Renderer.TextDim : Renderer.Text);
        if (_commandFocused && Raylib.GetTime() % 1 < 0.5)
            Raylib.DrawLine((int)(input.X + 10 + caretWidth - offset), (int)input.Y + 7,
                (int)(input.X + 10 + caretWidth - offset), (int)input.Y + 26, Renderer.Text);
        Raylib.EndScissorMode();
        if (Button(new Rectangle(Panel.X + Panel.Width - 120, input.Y, 100, ButtonH), "Execute")) _submitCommand = true;
        if (_submitCommand)
        {
            _submitCommand = false;
            _commandFocused = true;
            string text = _commandInput.Submit();
            if (!string.IsNullOrWhiteSpace(text))
            {
                AppendCommandOutput($"> {text}");
                try
                {
                    if (world == null || session == null) throw new InvalidOperationException("Start a singleplayer or host game first.");
                    world.Players.TryGetValue(session.LocalPlayerId, out var player);
                    int count = ConsoleInterpreter.Execute(text, new ConsoleContext(_cheats, _history, player));
                    AppendCommandOutput($"OK: {count} operation(s).");
                }
                catch (Exception ex) when (ex is FormatException or InvalidOperationException)
                {
                    AppendCommandOutput($"Error: {ex.Message}");
                }
                _commandScroll = int.MaxValue;
            }
        }

        var box = CommandOutputArea;
        var wrapped = new List<string>();
        int columns = Math.Max(1, (int)((box.Width - 16) / Raylib.MeasureTextEx(Mono, "M", OutputSize, 0).X));
        foreach (string line in _commandOutput)
            for (int start = 0; start < line.Length; start += columns)
                wrapped.Add(line.Substring(start, Math.Min(columns, line.Length - start)));
        DrawOutputLines(box, wrapped, ref _commandScroll);
    }

    private void AppendCommandOutput(string text)
    {
        _commandOutput.Add(text);
        if (_commandOutput.Count > 100) _commandOutput.RemoveAt(0);
    }

    private static Rectangle PatternListArea => new(Left, Top, ButtonW, Panel.Y + Panel.Height - Top - 58);

    private static int VisiblePatternRows => Math.Max(1, (int)(PatternListArea.Height + 4) / (ButtonH + 4));

    private void DrawPatterns()
    {
        var patterns = PatternCatalog.All;
        int maxOffset = Math.Max(0, patterns.Count - VisiblePatternRows);
        _patternOffset = Math.Clamp(_patternOffset, 0, maxOffset);
        int footerY = (int)(PatternListArea.Y + PatternListArea.Height) + 8;
        if (Button(new Rectangle(Left + ButtonW - 60, footerY, 26, 26), "^", enabled: _patternOffset > 0))
            _patternOffset--;
        if (Button(new Rectangle(Left + ButtonW - 26, footerY, 26, 26), "v", enabled: _patternOffset < maxOffset))
            _patternOffset++;

        int end = Math.Min(patterns.Count, _patternOffset + VisiblePatternRows);
        Raylib.DrawText($"{_patternOffset + 1}-{end} / {patterns.Count}", Left, footerY + 6, 14, Renderer.TextDim);
        if (maxOffset > 0)
        {
            var track = new Rectangle(Left + ButtonW + 6, Top, 6, PatternListArea.Height);
            float thumbHeight = track.Height * VisiblePatternRows / patterns.Count;
            Raylib.DrawRectangleRec(track, ButtonColor);
            Raylib.DrawRectangleRec(new Rectangle(track.X,
                track.Y + (track.Height - thumbHeight) * _patternOffset / maxOffset, track.Width, thumbHeight), Border);
        }

        for (int i = _patternOffset; i < end; i++)
        {
            int y = Top + (i - _patternOffset) * (ButtonH + 4);
            var p = patterns[i];
            if (Button(new Rectangle(Left, y, ButtonW, ButtonH), "", i == _selected))
            {
                _selected = i;
                _scroll = 0;
            }
            Raylib.DrawText($"{p.Letter}  {p.Name}", Left + 10, y + 9, 16, Renderer.Text);
            bool merged = PatternCatalog.IsInBuild(p);
            string tag = merged ? "in build" : "missing";
            Raylib.DrawText(tag, Left + ButtonW - 10 - Raylib.MeasureText(tag, 14), y + 10, 14, merged ? Good : Bad);
        }
        DrawPatternDetails(patterns[_selected]);
    }

    private void DrawPatternDetails(PatternInfo pattern)
    {
        int x = Left + ButtonW + 30;
        int width = (int)(Panel.X + Panel.Width) - 20 - x;
        bool merged = PatternCatalog.IsInBuild(pattern);
        string? demo = PatternCatalog.DemoFor(pattern);

        Raylib.DrawText(pattern.Name, x, Top, 26, Renderer.Text);
        int y = DrawWrapped($"Requirement 10.{pattern.Letter}: {pattern.Requirement}", x, Top + 36, width, 16, Renderer.Text);
        y = DrawWrapped($"Code: {pattern.Where}", x, y + 6, width, 14, Renderer.TextDim) + 8;
        Raylib.DrawText(merged ? "In this build" : "Not in this build yet", x, y, 16, merged ? Good : Bad);

        var run = new Rectangle(x + width - 150, y, 150, ButtonH);
        if (Button(run, _demos.Running != null ? "Running..." : "Run demo", enabled: demo != null && _demos.Running == null))
        {
            _demos.Start(demo!);
            _scroll = 0;
        }

        int outputY = DrawWrapped(demo != null ? $"Demo: dotnet run -- --demo {demo}" : "No --demo for it yet",
            x, y + 44, width, 14, Renderer.TextDim) + 12;
        _outputBox = new Rectangle(x, outputY, width, Panel.Y + Panel.Height - 20 - outputY);
        DrawDemoOutput(_outputBox);
    }

    private void DrawDemoOutput(Rectangle box)
    {
        IReadOnlyList<string> lines = _demos.Running != null ? [$"Running --demo {_demos.Running} ..."]
            : _demos.Finished != null ? _demos.Lines
            : ["Pick a pattern and press Run demo. The output is the same as in the terminal."];

        DrawOutputLines(box, lines, ref _scroll);
    }

    private void DrawOutputLines(Rectangle box, IReadOnlyList<string> lines, ref int scroll)
    {
        Raylib.DrawRectangleRec(box, Color.Black);
        Raylib.DrawRectangleLinesEx(box, 1, Border);
        int visible = Math.Max(1, (int)(box.Height - 12) / OutputLine);
        scroll = Math.Clamp(scroll, 0, Math.Max(0, lines.Count - visible));

        Raylib.BeginScissorMode((int)box.X + 1, (int)box.Y + 1, (int)box.Width - 2, (int)box.Height - 2);
        for (int i = 0; i < visible && scroll + i < lines.Count; i++)
            Raylib.DrawTextEx(Mono, lines[scroll + i], new Vector2(box.X + 8, box.Y + 6 + i * OutputLine), OutputSize, 0, Renderer.Text);
        Raylib.EndScissorMode();

        if (lines.Count > visible)
            Raylib.DrawText($"{scroll + 1}-{Math.Min(lines.Count, scroll + visible)} of {lines.Count}  (mouse wheel)",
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
            // File paths can be longer than the column and contain no spaces.
            while (line.Length > 1 && Raylib.MeasureText(line, size) > width)
            {
                int length = line.Length;
                while (length > 1 && Raylib.MeasureText(line[..length], size) > width) length--;
                Raylib.DrawText(line[..length], x, y, size, color);
                y += size + 6;
                line = line[length..];
            }
        }
        Raylib.DrawText(line, x, y, size, color);
        return y + size + 6;
    }
}
