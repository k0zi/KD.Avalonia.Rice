using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace KD.Avalonia.Rice.Controls.Markdowns;

/// <summary>
/// Selectable text of a <see cref="MarkdownView"/> that marks the places of a search term
/// (<see cref="MarkdownView.HighlightText"/>) behind the text, like the selection; one of them can be the current one.
/// </summary>
internal class MarkdownHighlightTextBlock : SelectableTextBlock
{
    private string? _term;
    private string? _searchedText;
    private IReadOnlyList<(int Start, int Length)> _matches = [];
    private int _current = -1;

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    /// <summary>The term to mark, case ignored; null or empty: nothing is marked.</summary>
    internal string? HighlightTerm
    {
        get => _term;
        set
        {
            if (string.Equals(_term, value, StringComparison.Ordinal))
                return;
            _term = value;
            _searchedText = null;
            _current = -1;
            InvalidateVisual();
        }
    }

    /// <summary>The places of the term in the text (character index and length).</summary>
    internal IReadOnlyList<(int Start, int Length)> Matches
    {
        get
        {
            if (string.IsNullOrEmpty(_term))
                return [];
            // By the text: the layout is made again on every change, and before the control is shown it can be empty.
            var text = LayoutText(TextLayout);
            if (!string.Equals(text, _searchedText, StringComparison.Ordinal))
            {
                _searchedText = text;
                _matches = FindAll(text, _term);
            }
            return _matches;
        }
    }

    /// <summary>The match drawn as the current one; -1: none.</summary>
    internal int CurrentMatch
    {
        get => _current;
        set
        {
            if (_current == value)
                return;
            _current = value;
            InvalidateVisual();
        }
    }

    /// <summary>The box of a match in this control's coordinates, for scrolling to it.</summary>
    internal Rect? MatchBounds(int index)
    {
        var matches = Matches;
        if (index < 0 || index >= matches.Count)
            return null;
        var rects = TextLayout.HitTestTextRange(matches[index].Start, matches[index].Length).ToList();
        if (rects.Count == 0)
            return null;
        var box = rects.Aggregate((a, b) => a.Union(b));
        return box.Translate(new Vector(Padding.Left, Padding.Top));
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        var matches = Matches;
        if (matches.Count > 0)
        {
            var brush = Brush("RiceTextHighlightBrush");
            var current = Brush("RiceTextCurrentHighlightBrush") ?? brush;
            for (var i = 0; i < matches.Count; i++)
            {
                if ((i == _current ? current : brush) is not { } fill)
                    continue;
                foreach (var rect in TextLayout.HitTestTextRange(matches[i].Start, matches[i].Length))
                    context.FillRectangle(fill, rect.Translate(origin), 2);
            }
        }
        base.RenderTextLayout(context, origin);
    }

    private IBrush? Brush(string key) => this.TryFindResource(key, ActualThemeVariant, out var value) ? value as IBrush : null;

    /// <summary>The text as the layout counts its characters: an inline that is not text (a line break, a picture) is a placeholder of its length.</summary>
    internal static string LayoutText(TextLayout layout)
    {
        var builder = new StringBuilder();
        foreach (var line in layout.TextLines)
        {
            foreach (var run in line.TextRuns)
            {
                var text = run.Text.Span;
                if (text.Length == run.Length)
                    builder.Append(text);
                else
                    builder.Append('￼', run.Length);
            }
        }
        return builder.ToString();
    }

    /// <summary>Every place of <paramref name="term"/> in <paramref name="text"/>, case ignored, not overlapping.</summary>
    internal static IReadOnlyList<(int Start, int Length)> FindAll(string text, string? term)
    {
        if (string.IsNullOrEmpty(term))
            return [];
        var result = new List<(int, int)>();
        for (var i = text.IndexOf(term, StringComparison.OrdinalIgnoreCase); i >= 0;
             i = text.IndexOf(term, i + term.Length, StringComparison.OrdinalIgnoreCase))
            result.Add((i, term.Length));
        return result;
    }
}
