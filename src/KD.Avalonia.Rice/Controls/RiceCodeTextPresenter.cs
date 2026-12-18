using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using KD.Avalonia.Rice.Controls.Code;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// The text presenter of <see cref="RiceCodeEditor"/>: colors and marks the text with a <see cref="CodeDecorator"/>
/// (<see cref="Decorator"/>, else the one of <see cref="Language"/>) and the <c>RiceCode…Brush</c> resources of the
/// theme; the editor's decoration layers draw the <see cref="Decorations"/> under and over its text.
/// </summary>
public class RiceCodeTextPresenter : TextPresenter
{
    public static readonly StyledProperty<string?> LanguageProperty =
        AvaloniaProperty.Register<RiceCodeTextPresenter, string?>(nameof(Language));

    public static readonly StyledProperty<CodeDecorator?> DecoratorProperty =
        AvaloniaProperty.Register<RiceCodeTextPresenter, CodeDecorator?>(nameof(Decorator));

    public static readonly StyledProperty<IReadOnlyList<CodeDecoration>?> DecorationsProperty =
        AvaloniaProperty.Register<RiceCodeTextPresenter, IReadOnlyList<CodeDecoration>?>(nameof(Decorations));

    private readonly CodeTextRenderer _renderer;
    private readonly CodeDecorationCache _cache = new();
    private string? _decoratedText;
    private IReadOnlyList<CodeLine> _lines = [];
    private List<CodeDecoration> _drawn = [];

    public RiceCodeTextPresenter()
    {
        _renderer = new CodeTextRenderer(this);
        // A theme change replaces the brushes.
        ResourcesChanged += (_, _) => ThemeChanged();
        ActualThemeVariantChanged += (_, _) => ThemeChanged();
    }

    /// <summary>The language of the code as in a Markdown info string (<c>cs</c>, <c>xaml</c>, <c>json</c>, <c>bash</c>, …).</summary>
    public string? Language
    {
        get => GetValue(LanguageProperty);
        set => SetValue(LanguageProperty, value);
    }

    /// <summary>Colors the code instead of the decorator of <see cref="Language"/> (<see cref="CodeDecorators.For"/>).</summary>
    public CodeDecorator? Decorator
    {
        get => GetValue(DecoratorProperty);
        set => SetValue(DecoratorProperty, value);
    }

    /// <summary>Ranges to mark, counted from the start of the text (errors, search hits, …).</summary>
    public IReadOnlyList<CodeDecoration>? Decorations
    {
        get => GetValue(DecorationsProperty);
        set => SetValue(DecorationsProperty, value);
    }

    /// <summary>The decorator in use: <see cref="Decorator"/>, else the one registered or built in for <see cref="Language"/>.</summary>
    internal CodeDecorator? ActualDecorator { get; private set; }

    /// <summary>The decorated lines of the text (for tests and the editor).</summary>
    internal IReadOnlyList<CodeLine> DecoratedLines => _lines;

    internal CodeDecorationCache Cache => _cache;

    internal CodeTextRenderer Renderer => _renderer;

    /// <summary>The decorations of the current layout, counted from the start of the text, drawn by the decoration layers.</summary>
    internal IReadOnlyList<CodeDecoration> DrawnDecorations => _drawn;

    /// <summary>Raised when the layout was made again (with new decorations).</summary>
    internal event EventHandler? DecorationsDrawn;

    protected override Type StyleKeyOverride => typeof(TextPresenter);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        CodeDecorators.Changed += OnDecoratorsChanged;
        UpdateDecorator();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        CodeDecorators.Changed -= OnDecoratorsChanged;
    }

    private void OnDecoratorsChanged(object? sender, EventArgs e) =>
        global::Avalonia.Threading.Dispatcher.UIThread.Post(UpdateDecorator);

    private void ThemeChanged()
    {
        _renderer.Reset();
        InvalidateTextLayout();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LanguageProperty || change.Property == DecoratorProperty)
            UpdateDecorator();
        else if (change.Property == DecorationsProperty)
            InvalidateTextLayout();
    }

    private void UpdateDecorator()
    {
        var decorator = Decorator ?? CodeDecorators.For(Language);
        if (ReferenceEquals(decorator, ActualDecorator))
            return;
        ActualDecorator = decorator;
        _cache.Reset();
        _decoratedText = null;
        InvalidateTextLayout();
    }

    protected override TextLayout CreateTextLayout()
    {
        var layout = base.CreateTextLayout();
        // While an input method composes text the plain layout (with the underlined composition) is kept.
        var text = Text;
        _drawn = [];
        if (string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(PreeditText) || PasswordChar != default)
            return layout;
        var lines = Lines(text);
        var starts = CodeTextRenderer.LineStarts(text);
        _drawn = CodeTextRenderer.Decorations(lines, starts, Decorations, text.Length);
        DecorationsDrawn?.Invoke(this, EventArgs.Empty);
        var segments = CodeTextRenderer.Segments(lines, starts, _drawn, text.Length);
        if (segments.Count == 0)
            return layout;

        var overrides = _renderer.RunProperties(segments, FontFamily, FontWeight, FontSize, Foreground, FontFeatures);
        if (overrides.Count == 0)
            return layout;
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var colored = new TextLayout(text, typeface, FontSize, Foreground, TextAlignment, TextWrapping, null, null,
            FlowDirection, layout.MaxWidth, layout.MaxHeight, LineHeight, LetterSpacing, 0, FontFeatures, overrides);
        layout.Dispose();
        return colored;
    }

    // The layout is rebuilt on every caret and selection change: the lines are decorated only when the text changed.
    private IReadOnlyList<CodeLine> Lines(string text)
    {
        if (!ReferenceEquals(text, _decoratedText))
        {
            _lines = _cache.Update(text, ActualDecorator);
            _decoratedText = text;
        }
        return _lines;
    }

    /// <summary>The decoration with a tool tip under a character, if any.</summary>
    internal CodeDecoration? DecorationAt(int index) => CodeTextRenderer.At(_drawn, index);
}
