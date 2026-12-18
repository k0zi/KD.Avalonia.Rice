namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>A colored piece of a line; <see cref="Start"/> counts from the start of the line.</summary>
public readonly record struct CodeSpan(int Start, int Length, CodeClassification Classification)
{
    public int End => Start + Length;
}

/// <summary>What a <see cref="CodeDecorator"/> found in one line: colored pieces and marked ranges, both relative to the line.</summary>
public sealed class CodeLine
{
    public static readonly CodeLine Empty = new([], []);

    public CodeLine(IReadOnlyList<CodeSpan> spans, IReadOnlyList<CodeDecoration> decorations)
    {
        Spans = spans;
        Decorations = decorations;
    }

    /// <summary>The colored pieces, in order and not overlapping; the text between them keeps its color.</summary>
    public IReadOnlyList<CodeSpan> Spans { get; }

    public IReadOnlyList<CodeDecoration> Decorations { get; }

    public bool IsEmpty => Spans.Count == 0 && Decorations.Count == 0;
}

/// <summary>Collects what a <see cref="CodeDecorator"/> finds in a line; positions count from the start of the line.</summary>
public sealed class CodeLineBuilder
{
    private readonly List<CodeSpan> _spans = [];
    private readonly List<CodeDecoration> _decorations = [];
    private int _length;

    /// <summary>The length of the line being decorated; pieces past it are cut.</summary>
    public int LineLength => _length;

    /// <summary>Colors <paramref name="length"/> characters from <paramref name="start"/>.</summary>
    public CodeLineBuilder Add(int start, int length, CodeClassification classification)
    {
        start = Math.Max(0, start);
        length = Math.Min(length, _length - start);
        if (length > 0 && !string.IsNullOrEmpty(classification.Name))
            _spans.Add(new CodeSpan(start, length, classification));
        return this;
    }

    /// <summary>Marks a range of the line.</summary>
    public CodeLineBuilder Add(CodeDecoration decoration)
    {
        ArgumentNullException.ThrowIfNull(decoration);
        if (decoration.Length > 0 && decoration.Start < _length && decoration.End > 0)
            _decorations.Add(decoration);
        return this;
    }

    /// <summary>Marks <paramref name="length"/> characters from <paramref name="start"/>.</summary>
    public CodeLineBuilder Decorate(int start, int length, CodeDecorationKind kind, string? brushKey = null, object? toolTip = null) =>
        Add(new CodeDecoration(start, length, kind, brushKey) { ToolTip = toolTip });

    internal void Begin(int lineLength)
    {
        _spans.Clear();
        _decorations.Clear();
        _length = lineLength;
    }

    internal CodeLine Build()
    {
        if (_spans.Count == 0 && _decorations.Count == 0)
            return CodeLine.Empty;
        // In order, without overlaps: a later piece that starts inside an earlier one is cut to what is left of it.
        _spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        var spans = new List<CodeSpan>(_spans.Count);
        var end = 0;
        foreach (var span in _spans)
        {
            var start = Math.Max(span.Start, end);
            if (span.End <= start)
                continue;
            spans.Add(new CodeSpan(start, span.End - start, span.Classification));
            end = span.End;
        }
        return new CodeLine(spans, _decorations.ToArray());
    }
}
