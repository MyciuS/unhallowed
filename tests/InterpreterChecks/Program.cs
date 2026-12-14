using Isaac.DevTools;
using Isaac.DevTools.Interpreter;
using Isaac.Demos;
using Isaac.Game;
using Isaac.Game.Cheats;
using Isaac.Game.Commands;
using Isaac.Game.Items;

int checks = 0;
var world = new World();
var player = world.AddPlayer(0);
var proxy = new CheatProxy(world);
var history = new CommandHistory();
var context = new ConsoleContext(proxy, history, player);
var tree = ConsoleParser.Parse("heal; repeat 2 (give damage_up; reveal_map)");
Check(tree is SequenceExpression sequence && sequence.Children.Count == 2
    && sequence.Children[1] is RepeatExpression repeat && repeat.Body is SequenceExpression
    && repeat.Count == 2 && tree.OperationCount == 5, "parser builds a nested expression tree with the expanded operation count");
Check(player.Items.Count == 0 && !history.CanUndo, "parsing does not execute anything");
Check(ConsoleInterpreter.Execute("repeat 3 (give damage_up)", context) == 3 && player.Items.Count == 3, "repeat interprets its terminal three times");
Check(history.Done.Distinct(ReferenceEqualityComparer.Instance).Count() == 3, "each interpretation creates a fresh undoable command");
ConsoleInterpreter.Execute("undo", context);
Check(player.Items.Count == 2, "undo reverses one repeated operation");
ConsoleInterpreter.Execute("redo", context);
Check(player.Items.Count == 3, "redo restores one repeated operation");
for (int i = 0; i < 3; i++) ConsoleInterpreter.Execute("undo", context);
Check(player.Items.Count == 0 && player.Stats.Damage == 3.5f, "repeated give operations have independent undo snapshots");
history.Clear();

ConsoleInterpreter.Execute("GIVE DAMAGE_UP; give glass_cannon", context);
Check(player.Stats.Damage == 10, "sequence keeps item decorator order and supports case-insensitive input");
ConsoleInterpreter.Execute("undo; undo", context);
Check(player.Items.Count == 0, "sequence of undo operations");
ConsoleInterpreter.Execute("give glass_cannon; give damage_up", context);
Check(player.Stats.Damage == 8.5f, "reversing the sequence changes decorator order as expected");
ConsoleInterpreter.Execute("undo; undo", context);
history.Clear();

player.Health = 1;
ConsoleInterpreter.Execute("heal", context);
Check(player.Health == player.Stats.MaxHealth, "heal uses the existing command");
ConsoleInterpreter.Execute("undo", context);
Check(player.Health == 1, "heal undo preserves old health");
ConsoleInterpreter.Execute("redo", context);
Check(player.Health == player.Stats.MaxHealth, "heal redo");
history.Clear();
ConsoleInterpreter.Execute("toggle god_mode; toggle one_shot; undo; redo", context);
Check(world.GodMode && world.OneShotKills && history.Done.Count() == 2, "toggle and history expressions use the same shared history");
ConsoleInterpreter.Execute("undo; undo", context);
history.Clear();

var mapBefore = world.Floor.Rooms.Values.ToDictionary(room => room, room => room.Visited);
ConsoleInterpreter.Execute("reveal_map", context);
Check(world.Floor.Rooms.Values.All(room => room.Visited), "map expression uses the iterator-backed operation");
ConsoleInterpreter.Execute("undo", context);
Check(mapBefore.All(pair => pair.Key.Visited == pair.Value), "map undo retains explored rooms");
history.Clear();

string[] invalid = ["", " ", "heal;", ";heal", "heal heal", "give", "give invalid_item", "give 0", "toggle", "toggle invalid",
    "repeat 0 (heal)", "repeat -1 (heal)", "repeat 21 (heal)", "repeat 9999999999999 (heal)", "repeat 1.5 (heal)",
    "repeat 2 heal", "repeat 2 ()", "repeat 2 (heal", "repeat 2 (heal))", "heal; ?", "repeat 2 (heal;)",
    "give damage_up; unknown", "repeat 20 (repeat 20 (heal))", "repeat 5 (repeat 20 (heal)); heal"];
foreach (string text in invalid)
{
    Check(Throws<FormatException>(() => ConsoleInterpreter.Execute(text, context)), $"invalid syntax/limit: '{text}'");
    Check(player.Items.Count == 0 && !history.CanUndo && mapBefore.All(pair => pair.Key.Visited == pair.Value), "invalid script has no partial effects");
}
string nested = "heal";
for (int i = 0; i < ConsoleInterpreter.MaxDepth; i++) nested = $"repeat 1 ({nested})";
Check(ConsoleParser.Parse(nested).OperationCount == 1, "maximum repeat nesting is allowed");
Check(Throws<FormatException>(() => ConsoleParser.Parse($"repeat 1 ({nested})")), "excessive nesting rejected");
Check(ConsoleParser.Parse("repeat 5 (repeat 20 (heal))").OperationCount == 100, "exact operation limit allowed");
Check(ConsoleParser.Parse("heal" + new string(' ', ConsoleInterpreter.MaxInputLength - 4)).OperationCount == 1, "exact input length allowed");
Check(Throws<FormatException>(() => ConsoleParser.Parse(new string('x', ConsoleInterpreter.MaxInputLength + 1))), "oversized input rejected");
Check(Throws<ArgumentNullException>(() => ConsoleParser.Parse(null!)), "null input rejected");

var noPlayer = new ConsoleContext(proxy, history, null);
Check(Throws<InvalidOperationException>(() => ConsoleInterpreter.Execute("reveal_map; repeat 2 (heal)", noPlayer)), "all branches validated for a local player before execution");
Check(mapBefore.All(pair => pair.Key.Visited == pair.Value) && !history.CanUndo, "failed context validation has no partial effects");
ConsoleInterpreter.Execute("reveal_map", noPlayer);
Check(history.CanUndo, "world-only operations do not need a local player");
ConsoleInterpreter.Execute("undo", noPlayer);
history.Clear();
ConsoleInterpreter.Execute("undo; redo", context);
Check(!history.CanUndo, "empty undo and redo are harmless no-ops");
ConsoleInterpreter.Execute("give speed_up", context);
history.Undo();
proxy.Lock();
foreach (string text in new[] { "give damage_up", "reveal_map", "undo", "redo", "toggle god_mode" })
    Check(Throws<InvalidOperationException>(() => ConsoleInterpreter.Execute(text, context)), $"locked Proxy blocks '{text}'");
Check(player.Items.Count == 0 && !history.CanUndo && history.CanRedo && !world.GodMode
    && mapBefore.All(pair => pair.Key.Visited == pair.Value), "lock rejection preserves world and history");

var input = new ConsoleInputBuffer();
input.Insert("hea"); input.Move(-1); input.Insert("l");
Check(input.Text == "hela" && input.Cursor == 3, "insertion respects the caret");
input.Delete(); input.Home(); input.Delete(); input.End(); input.Backspace();
Check(input.Text == "e", "delete, home, end and backspace");
input.Home(); input.Backspace(); input.End(); input.Delete();
Check(input.Text == "e", "editing at boundaries is safe");
Check(input.Submit() == "e" && input.Text == "" && input.Cursor == 0, "submission clears input");
input.Insert("heal"); input.Submit(); input.Insert("draft"); input.Recall(-1);
Check(input.Text == "heal", "Up recalls latest submitted text");
input.Recall(-1); Check(input.Text == "e", "Up recalls earlier text");
input.Recall(1); input.Recall(1); Check(input.Text == "draft", "Down restores unsent draft");
input.Submit(); input.Insert(new string('x', ConsoleInterpreter.MaxInputLength + 20));
Check(input.Text.Length == ConsoleInterpreter.MaxInputLength, "input buffer enforces character limit");
Check(PatternCatalog.IsInBuild(PatternCatalog.All.Single(pattern => pattern.Name == "Interpreter"))
    && PatternDemos.Names.Contains("interpreter"), "Interpreter is discoverable in the pattern menu");

Console.WriteLine($"Passed {checks} interpreter checks.");

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
    checks++;
}

static bool Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return true; }
    return false;
}
