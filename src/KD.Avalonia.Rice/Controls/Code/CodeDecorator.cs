namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// Colors and marks code for the Rice code controls (<see cref="RiceCodeView"/>, <see cref="RiceCodeEditor"/>, the
/// <see cref="Diffs.RiceDiffView"/> and the code blocks of <see cref="Markdowns.MarkdownView"/>).
/// A decorator works a line at a time: <see cref="DecorateLine"/> gets a line without its line break and the state the
/// previous line ended in, adds the colored pieces and marked ranges of the line, and returns the state the line ends
/// in. A construct over several lines (a block comment, a multi line string) is carried as that small number, so after
/// an edit only the lines from the edit on are decorated again, and only until a line ends in the same state as before.
/// Register one for a language with <see cref="CodeDecorators.Register"/>, or give it to a control's <c>Decorator</c>.
/// </summary>
public abstract class CodeDecorator
{
    /// <summary>The state at the start of the text.</summary>
    public virtual int InitialState => 0;

    /// <summary>
    /// The decorator needs the whole text at once (it colors with patterns that span lines): <see cref="Decorate"/> is
    /// called for every change instead of <see cref="DecorateLine"/> line by line. Default false.
    /// </summary>
    public virtual bool NeedsWholeText => false;

    /// <summary>Decorates a line (without its line break) that starts in <paramref name="state"/>; returns the state it ends in.</summary>
    public abstract int DecorateLine(ReadOnlySpan<char> line, int state, CodeLineBuilder output);

    /// <summary>Decorates every line of <paramref name="text"/>: one <see cref="CodeLine"/> a line, the lines split at <c>\n</c>.</summary>
    public virtual IReadOnlyList<CodeLine> Decorate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new List<CodeLine>();
        var builder = new CodeLineBuilder();
        var state = InitialState;
        var start = 0;
        while (true)
        {
            var end = text.IndexOf('\n', start);
            var line = LineAt(text, start, end < 0 ? text.Length : end);
            state = Run(line, state, builder, out var decorated);
            result.Add(decorated);
            if (end < 0)
                break;
            start = end + 1;
        }
        return result;
    }

    /// <summary>The line from <paramref name="start"/> to <paramref name="end"/> without a closing <c>\r</c>.</summary>
    internal static ReadOnlySpan<char> LineAt(string text, int start, int end)
    {
        if (end > start && text[end - 1] == '\r')
            end--;
        return text.AsSpan(start, end - start);
    }

    internal int Run(ReadOnlySpan<char> line, int state, CodeLineBuilder builder, out CodeLine decorated)
    {
        builder.Begin(line.Length);
        var next = DecorateLine(line, state, builder);
        decorated = builder.Build();
        return next;
    }
}
