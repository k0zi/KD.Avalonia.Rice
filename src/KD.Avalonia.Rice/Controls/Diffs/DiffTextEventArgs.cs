using Avalonia.Input;
using Avalonia.Interactivity;

namespace KD.Avalonia.Rice.Controls.Diffs;

/// <summary>A place in the text of one side of a <see cref="RiceDiffView"/>.</summary>
/// <param name="Side">The text the place is in.</param>
/// <param name="Line">1 based line number of that text.</param>
/// <param name="Column">0 based character index in the line.</param>
public readonly record struct DiffTextPosition(DiffSide Side, int Line, int Column);

/// <summary>
/// The pointer is over the text of a <see cref="RiceDiffView"/> (<see cref="RiceDiffView.TextHovered"/>), or a word
/// was Ctrl+clicked (<see cref="RiceDiffView.NavigationRequested"/>).
/// </summary>
public class DiffTextEventArgs(RoutedEvent routedEvent, DiffTextPosition position, string lineText, TextRange word, KeyModifiers modifiers)
    : RoutedEventArgs(routedEvent)
{
    public DiffTextPosition Position { get; } = position;

    public DiffSide Side => Position.Side;

    /// <summary>1 based.</summary>
    public int Line => Position.Line;

    /// <summary>0 based.</summary>
    public int Column => Position.Column;

    /// <summary>The whole line the place is in.</summary>
    public string LineText { get; } = lineText;

    /// <summary>The identifier (letters, digits, <c>_</c>) at the place; empty between words.</summary>
    public TextRange WordRange { get; } = word;

    public string Word => LineText.Substring(WordRange.Start, WordRange.Length);

    public KeyModifiers KeyModifiers { get; } = modifiers;
}

/// <summary>
/// The pointer rested on the text (<see cref="RiceDiffView.TextHovered"/>). Set <see cref="ToolTip"/> to show a tool
/// tip there, or <see cref="ToolTipSource"/> when it has to be looked up (e.g. from a language server): it shows when
/// the task ends, if the pointer has not moved to another word meanwhile.
/// </summary>
public sealed class DiffTextHoverEventArgs(RoutedEvent routedEvent, DiffTextPosition position, string lineText, TextRange word,
    KeyModifiers modifiers, CancellationToken cancellation)
    : DiffTextEventArgs(routedEvent, position, lineText, word, modifiers)
{
    /// <summary>The content of the tool tip (text or a control); null shows none.</summary>
    public object? ToolTip { get; set; }

    /// <summary>The content of the tool tip, when it comes later.</summary>
    public Task<object?>? ToolTipSource { get; set; }

    /// <summary>Canceled when the pointer leaves the word or the view.</summary>
    public CancellationToken CancellationToken { get; } = cancellation;
}

/// <summary>The new text was edited in the view (<see cref="RiceDiffView.IsNewTextEditable"/>).</summary>
public sealed class DiffTextEditedEventArgs(RoutedEvent routedEvent, int firstLine, int removedLines, int addedLines, string text)
    : RoutedEventArgs(routedEvent)
{
    /// <summary>1 based number of the first line replaced in the new text.</summary>
    public int FirstLine { get; } = firstLine;

    /// <summary>The number of lines replaced.</summary>
    public int RemovedLines { get; } = removedLines;

    /// <summary>The number of lines put in their place.</summary>
    public int AddedLines { get; } = addedLines;

    /// <summary>The whole new text after the edit (also in <see cref="RiceDiffView.NewText"/>).</summary>
    public string Text { get; } = text;
}
