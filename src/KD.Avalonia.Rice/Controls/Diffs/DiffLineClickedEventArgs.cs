using Avalonia.Interactivity;

namespace KD.Avalonia.Rice.Controls.Diffs;

/// <summary>
/// A line number of a <see cref="RiceDiffView"/> was clicked (<see cref="RiceDiffView.LineClicked"/>): the lines
/// <see cref="FirstLine"/>..<see cref="LastLine"/> of one side, e.g. to comment on them in a review.
/// </summary>
public sealed class DiffLineClickedEventArgs(RoutedEvent routedEvent, DiffSide side, int firstLine, int lastLine, string text)
    : RoutedEventArgs(routedEvent)
{
    /// <summary>The side the numbers belong to: <see cref="DiffSide.Old"/> for a removed line, otherwise the new text.</summary>
    public DiffSide Side { get; } = side;

    /// <summary>1 based, never above <see cref="LastLine"/>.</summary>
    public int FirstLine { get; } = firstLine;

    public int LastLine { get; } = lastLine;

    /// <summary>The text of the lines, joined with <c>\n</c>.</summary>
    public string Text { get; } = text;

    /// <summary>"12" or "12-15", as in a <c>path:lines</c> reference.</summary>
    public string Lines => FirstLine == LastLine ? $"{FirstLine}" : $"{FirstLine}-{LastLine}";
}
