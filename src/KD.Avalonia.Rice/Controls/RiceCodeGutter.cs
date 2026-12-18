using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// Line numbers beside the text of a <see cref="RiceCodeEditor"/>, following its scrolling; the number of the caret's
/// line is drawn in <c>Foreground</c>, the others in <see cref="NumberBrush"/>. Wrapped lines get a number only on their
/// first row.
/// </summary>
public class RiceCodeGutter : Control
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<RiceCodeGutter>();

    public static readonly StyledProperty<IBrush?> NumberBrushProperty =
        AvaloniaProperty.Register<RiceCodeGutter, IBrush?>(nameof(NumberBrush));

    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        Border.BackgroundProperty.AddOwner<RiceCodeGutter>();

    public static readonly StyledProperty<Thickness> PaddingProperty =
        Decorator.PaddingProperty.AddOwner<RiceCodeGutter>();

    private Control? _presenter;
    private int _lineCount = 1;
    private int _firstNumber = 1;

    static RiceCodeGutter()
    {
        AffectsRender<RiceCodeGutter>(ForegroundProperty, NumberBrushProperty, BackgroundProperty);
        AffectsMeasure<RiceCodeGutter>(PaddingProperty, TextElement.FontFamilyProperty, TextElement.FontSizeProperty);
        ClipToBoundsProperty.OverrideDefaultValue<RiceCodeGutter>(true);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public IBrush? NumberBrush
    {
        get => GetValue(NumberBrushProperty);
        set => SetValue(NumberBrushProperty, value);
    }

    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public Thickness Padding
    {
        get => GetValue(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    /// <summary>The number of the first line (a part of a file); default 1.</summary>
    internal int FirstNumber
    {
        get => _firstNumber;
        set
        {
            if (_firstNumber == value)
                return;
            _firstNumber = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    /// <summary>The control whose lines are numbered (a text presenter or a text block); set by the editor or view.</summary>
    internal Control? Presenter
    {
        get => _presenter;
        set
        {
            _presenter?.LayoutUpdated -= OnPresenterLayoutUpdated;
            _presenter?.PropertyChanged -= OnPresenterPropertyChanged;
            _presenter = value;
            _presenter?.LayoutUpdated += OnPresenterLayoutUpdated;
            _presenter?.PropertyChanged += OnPresenterPropertyChanged;
            InvalidateMeasure();
        }
    }

    private void OnPresenterPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextPresenter.CaretIndexProperty)
            InvalidateVisual();
    }

    private void OnPresenterLayoutUpdated(object? sender, EventArgs e)
    {
        var count = LineCount(Text(_presenter));
        if (Digits(count) != Digits(_lineCount))
            InvalidateMeasure();
        _lineCount = count;
        InvalidateVisual();
    }

    private int Digits(int count) => (_firstNumber + count - 1).ToString(CultureInfo.InvariantCulture).Length;

    private static string? Text(Control? control) => control switch
    {
        TextPresenter presenter => presenter.Text,
        TextBlock block => block.Text,
        _ => null,
    };

    private static TextLayout? Layout(Control? control) => control switch
    {
        TextPresenter presenter => presenter.TextLayout,
        TextBlock block => block.TextLayout,
        _ => null,
    };

    internal static int LineCount(string? text) => string.IsNullOrEmpty(text) ? 1 : text.AsSpan().Count('\n') + 1;

    private Typeface Typeface => new(TextElement.GetFontFamily(this));

    private double NumberFontSize => TextElement.GetFontSize(this);

    protected override Size MeasureOverride(Size availableSize)
    {
        // At least two digits, so the gutter does not grow at line 10 of a short file.
        var digits = Math.Max(2, Digits(_lineCount));
        var sample = Format(new string('0', digits), Foreground);
        return new Size(sample.Width + Padding.Left + Padding.Right, 0);
    }

    private FormattedText Format(string text, IBrush? brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface, NumberFontSize, brush);

    public override void Render(DrawingContext context)
    {
        if (Background is { } background)
            context.FillRectangle(background, new Rect(Bounds.Size));
        if (_presenter is not { } presenter || TopLevel.GetTopLevel(presenter) is null || Layout(presenter) is not { } layout)
            return;
        var text = Text(presenter) ?? "";
        // A text block has no caret: every number is drawn alike.
        var caretLine = presenter is TextPresenter p ? CaretLine(text, p.CaretIndex) + _firstNumber - 1 : int.MinValue;
        var line = _firstNumber - 1;
        var top = 0.0;
        foreach (var textLine in layout.TextLines)
        {
            var start = textLine.FirstTextSourceIndex;
            var startsLine = start == 0 || start - 1 < text.Length && text[start - 1] == '\n';
            if (startsLine)
            {
                line++;
                var y = presenter.TranslatePoint(new Point(0, top), this)?.Y ?? top;
                if (y + textLine.Height >= 0 && y <= Bounds.Height)
                {
                    var number = Format(line.ToString(CultureInfo.InvariantCulture), line == caretLine ? Foreground : NumberBrush);
                    var x = Bounds.Width - Padding.Right - number.Width;
                    // On the baseline of the text, which may use another font size.
                    context.DrawText(number, new Point(x, y + textLine.Baseline - number.Baseline));
                }
            }
            top += textLine.Height;
        }
    }

    internal static int CaretLine(string text, int caret)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        return text.AsSpan(0, caret).Count('\n') + 1;
    }
}
