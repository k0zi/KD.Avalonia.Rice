using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// The selectable text of a <see cref="RiceCodeView"/>: colored by the view's decorator, with the decorations drawn
/// under (backgrounds) and over (lines) the text.
/// </summary>
internal sealed class RiceCodeViewText : SelectableTextBlock
{
    private readonly CodeTextRenderer _renderer;
    private readonly CodeDecorationCache _cache = new();
    private CodeDecorator? _decorator;
    private IReadOnlyList<CodeDecoration>? _decorations;
    private List<CodeDecoration> _drawn = [];

    public RiceCodeViewText()
    {
        _renderer = new CodeTextRenderer(this);
        ResourcesChanged += (_, _) => ThemeChanged();
        ActualThemeVariantChanged += (_, _) => ThemeChanged();
    }

    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    internal CodeDecorationCache Cache => _cache;

    internal IReadOnlyList<CodeLine> DecoratedLines { get; private set; } = [];

    internal IReadOnlyList<CodeDecoration> DrawnDecorations => _drawn;

    internal CodeTextRenderer Renderer => _renderer;

    internal CodeDecorator? Decorator
    {
        get => _decorator;
        set
        {
            if (ReferenceEquals(_decorator, value))
                return;
            _decorator = value;
            _cache.Reset();
            InvalidateTextLayout();
        }
    }

    internal IReadOnlyList<CodeDecoration>? Decorations
    {
        get => _decorations;
        set
        {
            _decorations = value;
            InvalidateTextLayout();
        }
    }

    private void ThemeChanged()
    {
        _renderer.Reset();
        InvalidateTextLayout();
    }

    protected override TextLayout CreateTextLayout(string? text)
    {
        var layout = base.CreateTextLayout(text);
        _drawn = [];
        if (string.IsNullOrEmpty(text))
        {
            DecoratedLines = [];
            return layout;
        }
        var lines = DecoratedLines = _cache.Update(text, _decorator);
        var starts = CodeTextRenderer.LineStarts(text);
        _drawn = CodeTextRenderer.Decorations(lines, starts, _decorations, text.Length);
        var segments = CodeTextRenderer.Segments(lines, starts, _drawn, text.Length);
        var overrides = _renderer.RunProperties(segments, FontFamily, FontWeight, FontSize, Foreground, FontFeatures);
        if (overrides.Count == 0)
            return layout;
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var colored = new TextLayout(text, typeface, FontSize, Foreground, TextAlignment, TextWrapping, TextTrimming, null,
            FlowDirection, layout.MaxWidth, layout.MaxHeight, LineHeight, LetterSpacing, MaxLines, FontFeatures, overrides);
        layout.Dispose();
        return colored;
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        var length = Text?.Length ?? 0;
        if (_drawn.Count > 0)
            _renderer.DrawBackgrounds(context, TextLayout, origin, _drawn, length);
        base.RenderTextLayout(context, origin);
        if (_drawn.Count > 0)
            _renderer.DrawLines(context, TextLayout, origin, _drawn, length);
    }

    internal CodeDecoration? DecorationAt(int index) => CodeTextRenderer.At(_drawn, index);

    /// <summary>A point of this control in the coordinates of its text layout.</summary>
    internal Point ToLayout(Point point) => new(point.X - Padding.Left, point.Y - Padding.Top);
}
