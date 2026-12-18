using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>A piece of text with one look: its classification (null: the text color) and the decorations over it.</summary>
internal readonly record struct CodeSegment(int Start, int Length, CodeClassification? Classification, IReadOnlyList<CodeDecoration> Decorations)
{
    public bool IsFaded => Classification is { IsFaded: true } || Decorations.Any(d => d.Kind == CodeDecorationKind.Faded);
}

/// <summary>
/// Turns decorated lines into what the code controls draw: the run properties of a <see cref="TextLayout"/> (colors,
/// italics, faded text) and the decorations drawn behind (backgrounds) and over (lines, squiggles) the text. The brushes
/// come from the theme resources of the owner, kept until <see cref="Reset"/> (a theme change).
/// </summary>
internal sealed class CodeTextRenderer(Control owner)
{
    private const double FadedOpacity = 0.5;
    private readonly Dictionary<string, IBrush?> _brushes = [];

    public void Reset() => _brushes.Clear();

    public IBrush? Brush(string key)
    {
        if (_brushes.TryGetValue(key, out var brush))
            return brush;
        brush = owner.TryFindResource(key, owner.ActualThemeVariant, out var value) ? value as IBrush : null;
        _brushes[key] = brush;
        return brush;
    }

    /// <summary>The color of a classification, following its fallbacks; null: the text color.</summary>
    public IBrush? Brush(CodeClassification classification) => BrushKey(classification) is { } key ? Brush(key) : null;

    /// <summary>The theme resource a classification is drawn with, following its fallbacks; null: none in the theme.</summary>
    public string? BrushKey(CodeClassification classification)
    {
        for (CodeClassification? current = classification; current is { } c; current = c.Fallback)
        {
            if (Brush(c.BrushKey) is not null)
                return c.BrushKey;
        }
        return null;
    }

    /// <summary>The brush of a decoration: its own, else its resource, else the default of its kind.</summary>
    public IBrush? Brush(CodeDecoration decoration) =>
        decoration.Brush ?? ((decoration.BrushKey ?? CodeDecoration.DefaultBrushKey(decoration.Kind)) is { } key ? Brush(key) : null);

    /// <summary>Where each line starts in <paramref name="text"/> (lines split at <c>\n</c>).</summary>
    public static int[] LineStarts(string text)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
                starts.Add(i + 1);
        }
        return starts.ToArray();
    }

    /// <summary>The decorations of the lines and <paramref name="extra"/> (both counted from the start of the text), in order of their start.</summary>
    public static List<CodeDecoration> Decorations(IReadOnlyList<CodeLine> lines, int[] starts, IReadOnlyList<CodeDecoration>? extra, int textLength)
    {
        var result = new List<CodeDecoration>();
        for (var i = 0; i < lines.Count && i < starts.Length; i++)
        {
            foreach (var decoration in lines[i].Decorations)
                result.Add(decoration.Shift(starts[i]));
        }
        if (extra is not null)
            result.AddRange(extra);
        result.RemoveAll(d => d.Length <= 0 || d.Start >= textLength || d.End <= 0);
        result.Sort((a, b) => a.Start.CompareTo(b.Start));
        return result;
    }

    /// <summary>
    /// The pieces of the text with a look of their own: the colored pieces of the lines split where decorations start
    /// or end, and the decorated pieces in between. Plain pieces are left out.
    /// </summary>
    public static List<CodeSegment> Segments(IReadOnlyList<CodeLine> lines, int[] starts, IReadOnlyList<CodeDecoration> decorations, int textLength)
    {
        var spans = new List<CodeSpan>();
        for (var i = 0; i < lines.Count && i < starts.Length; i++)
        {
            foreach (var span in lines[i].Spans)
                spans.Add(span with { Start = span.Start + starts[i] });
        }

        var bounds = new SortedSet<int>();
        foreach (var span in spans)
        {
            bounds.Add(span.Start);
            bounds.Add(span.End);
        }
        foreach (var decoration in decorations)
        {
            bounds.Add(Math.Max(0, decoration.Start));
            bounds.Add(decoration.End);
        }

        var result = new List<CodeSegment>();
        var spanIndex = 0;
        var decorationIndex = 0;
        var active = new List<CodeDecoration>();
        int? previous = null;
        foreach (var bound in bounds)
        {
            if (previous is { } start && bound > start && start < textLength)
            {
                var end = Math.Min(bound, textLength);
                while (spanIndex < spans.Count && spans[spanIndex].End <= start)
                    spanIndex++;
                CodeClassification? classification = spanIndex < spans.Count && spans[spanIndex].Start <= start
                    ? spans[spanIndex].Classification
                    : null;
                while (decorationIndex < decorations.Count && decorations[decorationIndex].Start <= start)
                    active.Add(decorations[decorationIndex++]);
                active.RemoveAll(d => d.End <= start);
                if (classification is not null || active.Count > 0)
                    result.Add(new CodeSegment(start, end - start, classification, active.Count == 0 ? [] : active.ToArray()));
            }
            previous = bound;
        }
        return result;
    }

    /// <summary>The run properties of the segments, for a <see cref="TextLayout"/> of the text.</summary>
    public List<ValueSpan<TextRunProperties>> RunProperties(IReadOnlyList<CodeSegment> segments, FontFamily family, FontWeight weight,
        double fontSize, IBrush? foreground, FontFeatureCollection? features)
    {
        var typeface = new Typeface(family, FontStyle.Normal, weight);
        var italic = new Typeface(family, FontStyle.Italic, weight);
        var result = new List<ValueSpan<TextRunProperties>>(segments.Count);
        foreach (var segment in segments)
        {
            var brush = segment.Classification is { } c ? Brush(c) ?? foreground : foreground;
            var faded = segment.IsFaded;
            if (!faded && ReferenceEquals(brush, foreground) && segment.Classification is not { IsItalic: true })
                continue;
            if (faded)
                brush = Faded(brush);
            var face = segment.Classification is { IsItalic: true } ? italic : typeface;
            result.Add(new ValueSpan<TextRunProperties>(segment.Start, segment.Length,
                new GenericTextRunProperties(face, fontSize, null, brush, null, BaselineAlignment.Baseline, null, features)));
        }
        return result;
    }

    private static IBrush? Faded(IBrush? brush) => brush switch
    {
        ISolidColorBrush solid => new ImmutableSolidColorBrush(solid.Color, solid.Opacity * FadedOpacity),
        _ => brush,
    };

    /// <summary>Draws the background decorations of a layout drawn at <paramref name="origin"/> (before the text).</summary>
    public void DrawBackgrounds(DrawingContext context, TextLayout layout, Point origin, IReadOnlyList<CodeDecoration> decorations, int textLength)
    {
        foreach (var decoration in decorations)
        {
            if (decoration.Kind != CodeDecorationKind.Background || Brush(decoration) is not { } brush)
                continue;
            foreach (var rect in Rects(layout, decoration, textLength))
                context.FillRectangle(brush, rect.Translate(origin), 2);
        }
    }

    /// <summary>Draws the lines of the decorations (underlines, squiggles, strike throughs) of a layout drawn at <paramref name="origin"/> (after the text).</summary>
    public void DrawLines(DrawingContext context, TextLayout layout, Point origin, IReadOnlyList<CodeDecoration> decorations, int textLength)
    {
        List<(double Top, double Height, double Baseline)>? lines = null;
        foreach (var decoration in decorations)
        {
            if (decoration.Kind is not (CodeDecorationKind.Underline or CodeDecorationKind.Squiggle or CodeDecorationKind.Strikethrough)
                || Brush(decoration) is not { } brush)
                continue;
            lines ??= LineMetrics(layout);
            var pen = new Pen(brush, 1);
            foreach (var rect in Rects(layout, decoration, textLength))
            {
                var r = rect.Translate(origin);
                var baseline = Baseline(lines, rect) + origin.Y;
                switch (decoration.Kind)
                {
                    case CodeDecorationKind.Underline:
                        context.DrawLine(pen, new Point(r.Left, baseline + 2.5), new Point(r.Right, baseline + 2.5));
                        break;
                    case CodeDecorationKind.Strikethrough:
                        var middle = Math.Round(r.Top + (baseline - r.Top) * 0.62) + 0.5;
                        context.DrawLine(pen, new Point(r.Left, middle), new Point(r.Right, middle));
                        break;
                    default:
                        context.DrawGeometry(null, pen, Squiggle(r.Left, Math.Max(r.Right, r.Left + 4), Math.Min(baseline + 3, r.Bottom - 1.5)));
                        break;
                }
            }
        }
    }

    /// <summary>The last decoration with a tool tip over the character at <paramref name="index"/>.</summary>
    public static CodeDecoration? At(IReadOnlyList<CodeDecoration> decorations, int index)
    {
        CodeDecoration? found = null;
        foreach (var decoration in decorations)
        {
            if (decoration.Start > index)
                break;
            if (decoration.ToolTip is not null && index < decoration.End)
                found = decoration;
        }
        return found;
    }

    /// <summary>The boxes of a decoration in the layout; an empty one at the end of a line still gets a small box.</summary>
    internal static IEnumerable<Rect> Rects(TextLayout layout, CodeDecoration decoration, int textLength)
    {
        var start = Math.Clamp(decoration.Start, 0, textLength);
        var length = Math.Min(decoration.End, textLength) - start;
        if (length <= 0)
            return [];
        return layout.HitTestTextRange(start, length).Where(r => r.Width > 0);
    }

    private static List<(double Top, double Height, double Baseline)> LineMetrics(TextLayout layout)
    {
        var result = new List<(double, double, double)>();
        var top = 0.0;
        foreach (var line in layout.TextLines)
        {
            result.Add((top, line.Height, line.Baseline));
            top += line.Height;
        }
        return result;
    }

    private static double Baseline(List<(double Top, double Height, double Baseline)> lines, Rect rect)
    {
        var y = rect.Center.Y;
        foreach (var (top, height, baseline) in lines)
        {
            if (y >= top && y < top + height)
                return top + baseline;
        }
        return rect.Bottom - 3;
    }

    private static StreamGeometry Squiggle(double left, double right, double y)
    {
        const double step = 2;
        const double amplitude = 1.5;
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(new Point(left, y), false);
        var up = true;
        for (var x = left + step; x <= right + 0.01; x += step)
        {
            g.LineTo(new Point(x, y + (up ? -amplitude : amplitude)));
            up = !up;
        }
        g.EndFigure(false);
        return geometry;
    }
}
