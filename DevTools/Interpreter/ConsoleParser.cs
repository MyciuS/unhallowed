using System.Globalization;
using Isaac.Game.Commands;
using Isaac.Game.Items;

namespace Isaac.DevTools.Interpreter;

/// <summary>Recursive-descent parser. Builds the complete expression tree without executing commands.</summary>
public sealed class ConsoleParser
{
    private readonly string _text;
    private int _position;
    private int _depth;

    private ConsoleParser(string text) => _text = text;

    public static IConsoleExpression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > ConsoleInterpreter.MaxInputLength)
            throw new FormatException($"Input is limited to {ConsoleInterpreter.MaxInputLength} characters.");
        var parser = new ConsoleParser(text);
        var expression = parser.ReadSequence();
        parser.SkipWhitespace();
        if (parser._position != text.Length) throw parser.Error("Unexpected input; separate commands with ';'");
        return expression;
    }

    private IConsoleExpression ReadSequence()
    {
        var children = new List<IConsoleExpression> { ReadExpression() };
        int count = children[0].OperationCount;
        while (Take(';'))
        {
            var child = ReadExpression();
            count += child.OperationCount;
            if (count > ConsoleInterpreter.MaxOperations) throw Error("Script exceeds the operation limit");
            children.Add(child);
        }
        return children.Count == 1 ? children[0] : new SequenceExpression(children.ToArray());
    }

    private IConsoleExpression ReadExpression()
    {
        string word = ReadWord().ToLowerInvariant();
        switch (word)
        {
            case "heal": return new HealExpression();
            case "reveal_map": return new RevealMapExpression();
            case "undo": return new HistoryExpression(redo: false);
            case "redo": return new HistoryExpression(redo: true);
            case "give":
                string item = ReadWord();
                if (!char.IsLetter(item[0]) || !Enum.TryParse<ItemKind>(item.Replace("_", ""), true, out var kind) || !Enum.IsDefined(kind))
                    throw Error($"Unknown item '{item}'");
                return new GiveItemExpression(kind);
            case "toggle":
                string cheat = ReadWord().ToLowerInvariant();
                return new ToggleCheatExpression(cheat switch
                {
                    "god_mode" => Cheat.GodMode,
                    "one_shot" => Cheat.OneShotKills,
                    _ => throw Error($"Unknown toggle '{cheat}'"),
                });
            case "repeat":
                if (++_depth > ConsoleInterpreter.MaxDepth) throw Error("Repeat nesting is too deep");
                string number = ReadWord();
                if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int repetitions)
                    || repetitions < 1 || repetitions > ConsoleInterpreter.MaxRepeat)
                    throw Error($"Repeat count must be 1..{ConsoleInterpreter.MaxRepeat}");
                Require('(');
                var body = ReadSequence();
                Require(')');
                _depth--;
                if ((long)repetitions * body.OperationCount > ConsoleInterpreter.MaxOperations)
                    throw Error("Script exceeds the operation limit");
                return new RepeatExpression(repetitions, body);
            default: throw Error($"Unknown command '{word}'");
        }
    }

    private string ReadWord()
    {
        SkipWhitespace();
        int start = _position;
        while (_position < _text.Length && (char.IsLetterOrDigit(_text[_position]) || _text[_position] == '_')) _position++;
        if (start == _position) throw Error("Expected a command or argument");
        return _text[start.._position];
    }

    private bool Take(char token)
    {
        SkipWhitespace();
        if (_position >= _text.Length || _text[_position] != token) return false;
        _position++;
        return true;
    }

    private void Require(char token)
    {
        if (!Take(token)) throw Error($"Expected '{token}'");
    }

    private void SkipWhitespace()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position])) _position++;
    }

    private FormatException Error(string message) => new($"{message} (position {_position + 1}).");
}
