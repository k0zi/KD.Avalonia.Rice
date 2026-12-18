using KD.Avalonia.Rice.Controls.Markdowns;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// The built in decorator: colors the languages of <see cref="CodeHighlighter"/> (C#, XML / XAML / HTML, JSON,
/// JavaScript / TypeScript, Python, bash, SQL, YAML, PlantUML, Mermaid) with its patterns. It needs the whole text,
/// since a block comment or a multi line string is one match.
/// </summary>
public sealed class RegexCodeDecorator : CodeDecorator
{
    public RegexCodeDecorator(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        Language = language;
    }

    /// <summary>The language, as in a Markdown info string (<c>cs</c>, <c>json</c>, …).</summary>
    public string Language { get; }

    public override bool NeedsWholeText => true;

    public override int DecorateLine(ReadOnlySpan<char> line, int state, CodeLineBuilder output)
    {
        foreach (var token in CodeHighlighter.Highlight(line.ToString(), Language))
            output.Add(token.Start, token.Length, CodeClassification.From(token.Kind));
        return state;
    }

    /// <summary>Colors the whole text; a token over several lines (a block comment) is split into one piece a line.</summary>
    public override IReadOnlyList<CodeLine> Decorate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var starts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
                starts.Add(i + 1);
        }
        var spans = new List<CodeSpan>[starts.Count];
        foreach (var token in CodeHighlighter.Highlight(text, Language))
        {
            var start = token.Start;
            var end = token.Start + token.Length;
            var line = starts.BinarySearch(start);
            if (line < 0)
                line = ~line - 1;
            while (start < end && line < starts.Count)
            {
                var lineEnd = line + 1 < starts.Count ? starts[line + 1] - 1 : text.Length;
                if (lineEnd > starts[line] && text[lineEnd - 1] == '\r')
                    lineEnd--;
                var pieceEnd = Math.Min(end, lineEnd);
                if (pieceEnd > start)
                    (spans[line] ??= []).Add(new CodeSpan(start - starts[line], pieceEnd - start, CodeClassification.From(token.Kind)));
                line++;
                start = line < starts.Count ? starts[line] : end;
            }
        }
        var result = new CodeLine[starts.Count];
        for (var i = 0; i < result.Length; i++)
            result[i] = spans[i] is { } list ? new CodeLine(list, []) : CodeLine.Empty;
        return result;
    }
}
