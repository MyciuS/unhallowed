using Isaac.DevTools.Interpreter;

namespace Isaac.DevTools;

/// <summary>Text editing and command recall, independent of Raylib input for testing.</summary>
public sealed class ConsoleInputBuffer
{
    private readonly List<string> _history = new();
    private int _historyIndex;
    private string _draft = "";

    public string Text { get; private set; } = "";
    public int Cursor { get; private set; }

    public void Insert(string text)
    {
        int remaining = ConsoleInterpreter.MaxInputLength - Text.Length;
        string inserted = text[..Math.Min(text.Length, remaining)];
        Text = Text.Insert(Cursor, inserted);
        Cursor += inserted.Length;
    }

    public void Move(int offset) => Cursor = Math.Clamp(Cursor + offset, 0, Text.Length);
    public void Home() => Cursor = 0;
    public void End() => Cursor = Text.Length;

    public void Backspace()
    {
        if (Cursor == 0) return;
        Text = Text.Remove(--Cursor, 1);
    }

    public void Delete()
    {
        if (Cursor < Text.Length) Text = Text.Remove(Cursor, 1);
    }

    public void Recall(int direction)
    {
        if (_history.Count == 0) return;
        if (_historyIndex == _history.Count) _draft = Text;
        _historyIndex = Math.Clamp(_historyIndex + direction, 0, _history.Count);
        Text = _historyIndex == _history.Count ? _draft : _history[_historyIndex];
        End();
    }

    public string Submit()
    {
        string text = Text;
        if (!string.IsNullOrWhiteSpace(text) && (_history.Count == 0 || _history[^1] != text))
        {
            _history.Add(text);
            if (_history.Count > 32) _history.RemoveAt(0);
        }
        Text = "";
        Cursor = 0;
        _historyIndex = _history.Count;
        _draft = "";
        return text;
    }
}
