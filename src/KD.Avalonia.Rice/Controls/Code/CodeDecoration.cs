using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>How a <see cref="CodeDecoration"/> marks its text.</summary>
public enum CodeDecorationKind
{
    /// <summary>A rounded box behind the text (a search hit, a changed word). Default brush: <c>RiceCodeMatchBrush</c>.</summary>
    Background,

    /// <summary>A straight line under the text. Default brush: <c>RiceCodeInfoBrush</c>.</summary>
    Underline,

    /// <summary>A wavy line under the text (an error, a warning). Default brush: <c>RiceCodeErrorBrush</c>.</summary>
    Squiggle,

    /// <summary>A line through the text (something obsolete). Default brush: the text color.</summary>
    Strikethrough,

    /// <summary>The text at half strength (unused or left out code). Takes no brush.</summary>
    Faded,
}

/// <summary>
/// A marked range of code: <see cref="Length"/> characters from <see cref="Start"/>, counted from the start of the line
/// when a <see cref="CodeDecorator"/> gives it, from the start of the text in a control's <c>Decorations</c>.
/// The color is <see cref="Brush"/>, else the theme resource <see cref="BrushKey"/>, else the default of the kind
/// (<c>RiceCodeErrorBrush</c>, <c>RiceCodeWarningBrush</c>, <c>RiceCodeInfoBrush</c> and <c>RiceCodeMatchBrush</c> are
/// in every Rice theme). <see cref="ToolTip"/> shows when the pointer rests on it (in <see cref="RiceCodeView"/>).
/// </summary>
public sealed record CodeDecoration(int Start, int Length, CodeDecorationKind Kind, string? BrushKey = null)
{
    /// <summary>A brush of its own; wins over <see cref="BrushKey"/>.</summary>
    public IBrush? Brush { get; init; }

    /// <summary>Shown over the range, e.g. the message of an error.</summary>
    public object? ToolTip { get; init; }

    public int End => Start + Length;

    /// <summary>The theme resource used when neither <see cref="Brush"/> nor <see cref="BrushKey"/> is given.</summary>
    public static string? DefaultBrushKey(CodeDecorationKind kind) => kind switch
    {
        CodeDecorationKind.Background => "RiceCodeMatchBrush",
        CodeDecorationKind.Underline => "RiceCodeInfoBrush",
        CodeDecorationKind.Squiggle => "RiceCodeErrorBrush",
        CodeDecorationKind.Strikethrough => "RiceForegroundBrush",
        _ => null,
    };

    /// <summary>The same decoration moved by <paramref name="offset"/> characters.</summary>
    public CodeDecoration Shift(int offset) => offset == 0 ? this : this with { Start = Start + offset };
}
