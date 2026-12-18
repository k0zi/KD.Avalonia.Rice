using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// Read only code: syntax colors, marked ranges, line numbers, selection and copy (Ctrl+A, Ctrl+C), for previews,
/// tool tips, logs and snippets. The colors come from a <see cref="CodeDecorator"/>: <see cref="Decorator"/>, else the
/// one of <see cref="Language"/> (<see cref="CodeDecorators"/>: the registered one, else the built in
/// <see cref="RegexCodeDecorator"/>). <see cref="Decorations"/> marks ranges of the text (errors, warnings, search hits)
/// with a background, an underline, a squiggle, a strike through or faded text; their <c>ToolTip</c> shows under the pointer.
/// </summary>
[TemplatePart("PART_Text", typeof(SelectableTextBlock))]
[TemplatePart("PART_Gutter", typeof(RiceCodeGutter))]
[TemplatePart("PART_ScrollViewer", typeof(ScrollViewer))]
public class RiceCodeView : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty =
        TextBlock.TextProperty.AddOwner<RiceCodeView>();

    public static readonly StyledProperty<string?> LanguageProperty =
        AvaloniaProperty.Register<RiceCodeView, string?>(nameof(Language));

    public static readonly StyledProperty<CodeDecorator?> DecoratorProperty =
        AvaloniaProperty.Register<RiceCodeView, CodeDecorator?>(nameof(Decorator));

    public static readonly StyledProperty<IReadOnlyList<CodeDecoration>?> DecorationsProperty =
        AvaloniaProperty.Register<RiceCodeView, IReadOnlyList<CodeDecoration>?>(nameof(Decorations));

    public static readonly StyledProperty<bool> ShowLineNumbersProperty =
        AvaloniaProperty.Register<RiceCodeView, bool>(nameof(ShowLineNumbers), true);

    public static readonly StyledProperty<int> FirstLineNumberProperty =
        AvaloniaProperty.Register<RiceCodeView, int>(nameof(FirstLineNumber), 1, coerce: (_, value) => Math.Max(0, value));

    public static readonly StyledProperty<TextWrapping> TextWrappingProperty =
        TextBlock.TextWrappingProperty.AddOwner<RiceCodeView>();

    public static readonly StyledProperty<IBrush?> SelectionBrushProperty =
        SelectableTextBlock.SelectionBrushProperty.AddOwner<RiceCodeView>();

    private RiceCodeViewText? _text;
    private RiceCodeGutter? _gutter;
    private ScrollViewer? _scrollViewer;

    static RiceCodeView()
    {
        FocusableProperty.OverrideDefaultValue<RiceCodeView>(false);
    }

    /// <summary>The code.</summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>The language of the code, as in a Markdown info string (<c>cs</c>, <c>json</c>, …); null or unknown: plain text.</summary>
    public string? Language
    {
        get => GetValue(LanguageProperty);
        set => SetValue(LanguageProperty, value);
    }

    /// <summary>Colors the code instead of the decorator of <see cref="Language"/>.</summary>
    public CodeDecorator? Decorator
    {
        get => GetValue(DecoratorProperty);
        set => SetValue(DecoratorProperty, value);
    }

    /// <summary>Ranges to mark, counted from the start of the text.</summary>
    public IReadOnlyList<CodeDecoration>? Decorations
    {
        get => GetValue(DecorationsProperty);
        set => SetValue(DecorationsProperty, value);
    }

    /// <summary>Line numbers on the left. Default true.</summary>
    public bool ShowLineNumbers
    {
        get => GetValue(ShowLineNumbersProperty);
        set => SetValue(ShowLineNumbersProperty, value);
    }

    /// <summary>The number of the first line, for a part of a file. Default 1.</summary>
    public int FirstLineNumber
    {
        get => GetValue(FirstLineNumberProperty);
        set => SetValue(FirstLineNumberProperty, value);
    }

    /// <summary>Long lines wrap (<c>Wrap</c>) or scroll (<c>NoWrap</c>, the default).</summary>
    public TextWrapping TextWrapping
    {
        get => GetValue(TextWrappingProperty);
        set => SetValue(TextWrappingProperty, value);
    }

    public IBrush? SelectionBrush
    {
        get => GetValue(SelectionBrushProperty);
        set => SetValue(SelectionBrushProperty, value);
    }

    /// <summary>The selected text; empty when nothing is selected.</summary>
    public string SelectedText => _text?.SelectedText ?? "";

    /// <summary>The decorator in use: <see cref="Decorator"/>, else the one of <see cref="Language"/>; null: plain text.</summary>
    public CodeDecorator? ActualDecorator { get; private set; }

    internal RiceCodeViewText? TextPart => _text;

    /// <summary>Selects all the code.</summary>
    public void SelectAll() => _text?.SelectAll();

    /// <summary>Copies the selected code to the clipboard.</summary>
    public void Copy() => _text?.Copy();

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _scrollViewer?.ScrollChanged -= OnScrollChanged;
        _gutter?.Presenter = null;
        _text = e.NameScope.Find<RiceCodeViewText>("PART_Text");
        _gutter = e.NameScope.Find<RiceCodeGutter>("PART_Gutter");
        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
        _scrollViewer?.ScrollChanged += OnScrollChanged;
        _gutter?.Presenter = _text;
        _gutter?.FirstNumber = FirstLineNumber;
        UpdateDecorator();
        _text?.Decorations = Decorations;
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e) => _gutter?.InvalidateVisual();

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

    private void OnDecoratorsChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(UpdateDecorator);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LanguageProperty || change.Property == DecoratorProperty)
            UpdateDecorator();
        else if (change.Property == DecorationsProperty)
            _text?.Decorations = Decorations;
        else if (change.Property == FirstLineNumberProperty)
            _gutter?.FirstNumber = FirstLineNumber;
    }

    private void UpdateDecorator()
    {
        ActualDecorator = Decorator ?? CodeDecorators.For(Language);
        _text?.Decorator = ActualDecorator;
    }

    public RiceCodeView()
    {
        // The text handles the pointer (selection); the tool tips look at it anyway.
        AddHandler(PointerMovedEvent, OnTextPointerMoved, handledEventsToo: true);
    }

    private void OnTextPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_text is { } text)
            CodeToolTips.Update(this, text.TextLayout, text.ToLayout(e.GetPosition(text)), text.DecorationAt);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        CodeToolTips.Clear(this);
    }
}
