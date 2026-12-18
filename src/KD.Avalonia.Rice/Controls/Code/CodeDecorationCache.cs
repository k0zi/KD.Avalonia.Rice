namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// The decorated lines of a text, kept between changes. A line based decorator decorates again only from the first
/// changed line, and stops as soon as a line after the change starts in the state it started in before: from there on
/// the old lines are reused. A decorator that needs the whole text decorates it all again on every change.
/// </summary>
internal sealed class CodeDecorationCache
{
    private readonly CodeLineBuilder _builder = new();
    private CodeDecorator? _decorator;
    private string? _text;
    private string[] _lines = [];
    private int[] _states = [];
    private IReadOnlyList<CodeLine> _result = [];

    /// <summary>How many lines were decorated one by one so far (for tests).</summary>
    internal int LinesDecorated { get; private set; }

    /// <summary>Forgets everything: the next <see cref="Update"/> decorates the whole text.</summary>
    public void Reset()
    {
        _text = null;
        _lines = [];
        _states = [];
        _result = [];
    }

    /// <summary>The lines of <paramref name="text"/> decorated by <paramref name="decorator"/>; empty without a decorator.</summary>
    public IReadOnlyList<CodeLine> Update(string? text, CodeDecorator? decorator)
    {
        text ??= "";
        if (!ReferenceEquals(decorator, _decorator))
        {
            Reset();
            _decorator = decorator;
        }
        if (decorator is null)
            return _result = [];
        if (_text is not null && string.Equals(text, _text, StringComparison.Ordinal))
            return _result;

        if (decorator.NeedsWholeText)
        {
            _text = text;
            return _result = decorator.Decorate(text);
        }

        var lines = Split(text);
        var oldLines = _lines;
        var oldStates = _states;
        var oldResult = _result;
        var prefix = 0;
        var max = Math.Min(lines.Length, oldLines.Length);
        if (_text is not null)
        {
            while (prefix < max && string.Equals(lines[prefix], oldLines[prefix], StringComparison.Ordinal))
                prefix++;
        }
        var suffix = 0;
        if (_text is not null)
        {
            while (suffix < max - prefix
                   && string.Equals(lines[^(suffix + 1)], oldLines[^(suffix + 1)], StringComparison.Ordinal))
                suffix++;
        }
        var delta = lines.Length - oldLines.Length;

        var states = new int[lines.Length];
        var result = new CodeLine[lines.Length];
        for (var i = 0; i < prefix; i++)
        {
            states[i] = oldStates[i];
            result[i] = oldResult[i];
        }
        var state = prefix == 0 ? decorator.InitialState : StartState(oldStates, oldLines, prefix, decorator);
        for (var i = prefix; i < lines.Length; i++)
        {
            // In the unchanged lines at the end: once a line starts as it did before, the rest is as before.
            var old = i - delta;
            if (i >= lines.Length - suffix && old >= 0 && old < oldStates.Length && oldStates[old] == state)
            {
                for (var j = i; j < lines.Length; j++)
                {
                    states[j] = oldStates[j - delta];
                    result[j] = oldResult[j - delta];
                }
                break;
            }
            states[i] = state;
            state = decorator.Run(lines[i], state, _builder, out result[i]);
            LinesDecorated++;
        }

        _text = text;
        _lines = lines;
        _states = states;
        return _result = result;
    }

    // The state the first changed line starts in: as before when the old text had a line there, else the end state of
    // the old last line (lines were added at the end), which is decorated again for it.
    private int StartState(int[] oldStates, string[] oldLines, int index, CodeDecorator decorator)
    {
        if (index < oldStates.Length)
            return oldStates[index];
        var state = decorator.Run(oldLines[index - 1], oldStates[index - 1], _builder, out _);
        LinesDecorated++;
        return state;
    }

    internal static string[] Split(string text)
    {
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].EndsWith('\r'))
                lines[i] = lines[i][..^1];
        }
        return lines;
    }
}
