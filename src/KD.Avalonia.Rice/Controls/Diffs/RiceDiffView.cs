using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls.Code;

namespace KD.Avalonia.Rice.Controls.Diffs;

/// <summary>
/// Shows the difference of two texts, like the diff of a code review: side by side (<see cref="DiffViewMode.SideBySide"/>)
/// or in one column (<see cref="DiffViewMode.Inline"/>), with the changed words marked inside the changed lines, syntax
/// colors (<see cref="Language"/>), unchanged runs folded down to <see cref="ContextLines"/> lines (click to unfold), an
/// overview of the changes along the right edge and F7 / Shift+F7 to jump between them. With
/// <see cref="AllowLineClick"/> a click on a line number raises <see cref="LineClicked"/> (Shift+click: a range).
/// The line between the halves can be dragged (<see cref="SplitRatio"/>); <see cref="TextHovered"/> gives tool tips
/// for the words under the pointer, <see cref="NavigationRequested"/> follows a Ctrl+clicked word
/// (<see cref="AllowNavigation"/>), and with <see cref="IsNewTextEditable"/> the new text is edited in place (double
/// click a line) and a change is reverted with its » button. The rows are virtualized, so long files scroll smoothly.
/// </summary>
public class RiceDiffView : TemplatedControl
{
    public static readonly StyledProperty<string?> OldTextProperty =
        AvaloniaProperty.Register<RiceDiffView, string?>(nameof(OldText));

    public static readonly StyledProperty<string?> NewTextProperty =
        AvaloniaProperty.Register<RiceDiffView, string?>(nameof(NewText));

    /// <summary>Title of the old side, e.g. a file name and revision; null: <see cref="RiceStrings.DiffOriginal"/>.</summary>
    public static readonly StyledProperty<string?> OldHeaderProperty =
        AvaloniaProperty.Register<RiceDiffView, string?>(nameof(OldHeader));

    public static readonly StyledProperty<string?> NewHeaderProperty =
        AvaloniaProperty.Register<RiceDiffView, string?>(nameof(NewHeader));

    public static readonly StyledProperty<string?> LanguageProperty =
        AvaloniaProperty.Register<RiceDiffView, string?>(nameof(Language));

    /// <summary>Colors both sides instead of the decorator of <see cref="Language"/>.</summary>
    public static readonly StyledProperty<CodeDecorator?> DecoratorProperty =
        AvaloniaProperty.Register<RiceDiffView, CodeDecorator?>(nameof(Decorator));

    public static readonly StyledProperty<DiffViewMode> ViewModeProperty =
        AvaloniaProperty.Register<RiceDiffView, DiffViewMode>(nameof(ViewMode));

    public static readonly StyledProperty<bool> IgnoreWhitespaceProperty =
        AvaloniaProperty.Register<RiceDiffView, bool>(nameof(IgnoreWhitespace));

    public static readonly StyledProperty<int> ContextLinesProperty =
        AvaloniaProperty.Register<RiceDiffView, int>(nameof(ContextLines), 3, coerce: (_, value) => Math.Max(value, -1));

    public static readonly StyledProperty<bool> WrapLinesProperty =
        AvaloniaProperty.Register<RiceDiffView, bool>(nameof(WrapLines), true);

    public static readonly StyledProperty<FontFamily> CodeFontFamilyProperty =
        AvaloniaProperty.Register<RiceDiffView, FontFamily>(nameof(CodeFontFamily),
            new FontFamily("Cascadia Mono, Consolas, JetBrains Mono, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, monospace"));

    public static readonly StyledProperty<double> CodeFontSizeProperty =
        AvaloniaProperty.Register<RiceDiffView, double>(nameof(CodeFontSize), 13);

    /// <summary>Line numbers are clickable: a click raises <see cref="LineClicked"/>. Default false.</summary>
    public static readonly StyledProperty<bool> AllowLineClickProperty =
        AvaloniaProperty.Register<RiceDiffView, bool>(nameof(AllowLineClick));

    public static readonly RoutedEvent<DiffLineClickedEventArgs> LineClickedEvent =
        RoutedEvent.Register<RiceDiffView, DiffLineClickedEventArgs>(nameof(LineClicked), RoutingStrategies.Bubble);

    /// <summary>The share of the width the old side takes, side by side; dragging the line between them changes it.</summary>
    public static readonly StyledProperty<double> SplitRatioProperty =
        AvaloniaProperty.Register<RiceDiffView, double>(nameof(SplitRatio), 0.5, defaultBindingMode: BindingMode.TwoWay,
            coerce: (_, value) => double.IsNaN(value) ? 0.5 : Math.Clamp(value, MinSplitRatio, 1 - MinSplitRatio));

    /// <summary>The height of a line of code, times the font's (1–3).</summary>
    public static readonly StyledProperty<double> LineSpacingProperty =
        AvaloniaProperty.Register<RiceDiffView, double>(nameof(LineSpacing), 1, coerce: (_, value) => double.IsNaN(value) ? 1 : Math.Clamp(value, 1, 3));

    /// <summary>Ctrl+mouse wheel, Ctrl+plus / minus / 0 change <see cref="CodeFontSize"/>. Default false.</summary>
    public static readonly StyledProperty<bool> AllowZoomProperty =
        AvaloniaProperty.Register<RiceDiffView, bool>(nameof(AllowZoom));

    /// <summary>Words are links while Ctrl is held; a Ctrl+click raises <see cref="NavigationRequested"/>. Default false.</summary>
    public static readonly StyledProperty<bool> AllowNavigationProperty =
        AvaloniaProperty.Register<RiceDiffView, bool>(nameof(AllowNavigation));

    /// <summary>The new text can be edited in the view: double click a line, or revert a change. Default false.</summary>
    public static readonly StyledProperty<bool> IsNewTextEditableProperty =
        AvaloniaProperty.Register<RiceDiffView, bool>(nameof(IsNewTextEditable));

    public static readonly RoutedEvent<DiffTextHoverEventArgs> TextHoveredEvent =
        RoutedEvent.Register<RiceDiffView, DiffTextHoverEventArgs>(nameof(TextHovered), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<DiffTextEventArgs> NavigationRequestedEvent =
        RoutedEvent.Register<RiceDiffView, DiffTextEventArgs>(nameof(NavigationRequested), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<DiffTextEditedEventArgs> NewTextEditedEvent =
        RoutedEvent.Register<RiceDiffView, DiffTextEditedEventArgs>(nameof(NewTextEdited), RoutingStrategies.Bubble);

    /// <summary>The smallest share of the width a side keeps (and the largest is one minus it).</summary>
    public const double MinSplitRatio = 0.15;

    public static readonly DirectProperty<RiceDiffView, DiffDocument?> DocumentProperty =
        AvaloniaProperty.RegisterDirect<RiceDiffView, DiffDocument?>(nameof(Document), o => o.Document);

    public static readonly DirectProperty<RiceDiffView, string> StatisticsProperty =
        AvaloniaProperty.RegisterDirect<RiceDiffView, string>(nameof(Statistics), o => o.Statistics);

    public static readonly DirectProperty<RiceDiffView, int> CurrentChangeProperty =
        AvaloniaProperty.RegisterDirect<RiceDiffView, int>(nameof(CurrentChange), o => o.CurrentChange);

    private readonly HashSet<int> _expanded = [];
    private readonly CodeTextRenderer _renderer;
    private DiffDocument? _document;
    private IReadOnlyList<DiffRow> _rows = [];
    private string _statistics = "";
    private int _currentChange = -1;
    private (DiffSide Side, int Anchor, int First, int Last)? _lineSelection;
    private bool _updatePosted;
    private ItemsControl? _rowsHost;
    private RiceDiffOverview? _overview;
    private Button? _previousButton;
    private Button? _nextButton;
    private TextBlock? _oldHeader;
    private TextBlock? _newHeader;
    private IReadOnlyList<CodeLine> _oldLines = [];
    private IReadOnlyList<CodeLine> _newLines = [];
    private readonly HashSet<DiffRow> _firstRowsOfChanges = [];
    private CancellationTokenSource? _hoverDelay;
    private (DiffTextPosition Position, TextRange Word)? _hovered;
    private KeyModifiers _hoverModifiers;
    private CancellationTokenSource? _hoverCancel;
    private bool _toolTipShown;
    private Grid? _headerGrid;
    private Canvas? _editorLayer;
    private TextBox? _editor;
    private int _editedLine;
    private double? _unzoomedFontSize;

    static RiceDiffView()
    {
        FocusableProperty.OverrideDefaultValue<RiceDiffView>(true);
    }

    public RiceDiffView()
    {
        _renderer = new CodeTextRenderer(this);
        ActualThemeVariantChanged += (_, _) => RefreshRows();
        ResourcesChanged += (_, _) => RefreshRows();
    }

    public string? OldText
    {
        get => GetValue(OldTextProperty);
        set => SetValue(OldTextProperty, value);
    }

    public string? NewText
    {
        get => GetValue(NewTextProperty);
        set => SetValue(NewTextProperty, value);
    }

    public string? OldHeader
    {
        get => GetValue(OldHeaderProperty);
        set => SetValue(OldHeaderProperty, value);
    }

    public string? NewHeader
    {
        get => GetValue(NewHeaderProperty);
        set => SetValue(NewHeaderProperty, value);
    }

    /// <summary>Language of the syntax colors, as in a Markdown info string (<c>cs</c>, <c>json</c>, …); null: plain text.</summary>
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

    public DiffViewMode ViewMode
    {
        get => GetValue(ViewModeProperty);
        set => SetValue(ViewModeProperty, value);
    }

    /// <summary>Lines that differ only in their whitespace count as equal.</summary>
    public bool IgnoreWhitespace
    {
        get => GetValue(IgnoreWhitespaceProperty);
        set => SetValue(IgnoreWhitespaceProperty, value);
    }

    /// <summary>Unchanged lines kept around a change; longer unchanged runs are folded. -1: nothing is folded. Default 3.</summary>
    public int ContextLines
    {
        get => GetValue(ContextLinesProperty);
        set => SetValue(ContextLinesProperty, value);
    }

    /// <summary>Wraps long lines; false: they are cut at the edge. Default true.</summary>
    public bool WrapLines
    {
        get => GetValue(WrapLinesProperty);
        set => SetValue(WrapLinesProperty, value);
    }

    public bool AllowLineClick
    {
        get => GetValue(AllowLineClickProperty);
        set => SetValue(AllowLineClickProperty, value);
    }

    /// <summary>
    /// A line number was clicked (<see cref="AllowLineClick"/>); Shift+click extends the range from the line clicked
    /// before on the same side. The lines stay marked until the next click or a new text.
    /// </summary>
    public event EventHandler<DiffLineClickedEventArgs>? LineClicked
    {
        add => AddHandler(LineClickedEvent, value);
        remove => RemoveHandler(LineClickedEvent, value);
    }

    /// <summary>Side by side: the share of the width the old text takes (0.15–0.85, default 0.5). Two-way bindable.</summary>
    public double SplitRatio
    {
        get => GetValue(SplitRatioProperty);
        set => SetValue(SplitRatioProperty, value);
    }

    /// <summary>Line height as a multiple of the font's (1–3, default 1), like an editor's line spacing.</summary>
    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    public bool AllowZoom
    {
        get => GetValue(AllowZoomProperty);
        set => SetValue(AllowZoomProperty, value);
    }

    public bool AllowNavigation
    {
        get => GetValue(AllowNavigationProperty);
        set => SetValue(AllowNavigationProperty, value);
    }

    public bool IsNewTextEditable
    {
        get => GetValue(IsNewTextEditableProperty);
        set => SetValue(IsNewTextEditableProperty, value);
    }

    /// <summary>
    /// The pointer rested on the text of a side (for <c>ToolTip.ShowDelay</c>, without moving to another word). Set
    /// <see cref="DiffTextHoverEventArgs.ToolTip"/> (or <see cref="DiffTextHoverEventArgs.ToolTipSource"/>) to show a tool
    /// tip, e.g. the documentation of the symbol from a language server.
    /// </summary>
    public event EventHandler<DiffTextHoverEventArgs>? TextHovered
    {
        add => AddHandler(TextHoveredEvent, value);
        remove => RemoveHandler(TextHoveredEvent, value);
    }

    /// <summary>A word was Ctrl+clicked (<see cref="AllowNavigation"/>): go to its declaration.</summary>
    public event EventHandler<DiffTextEventArgs>? NavigationRequested
    {
        add => AddHandler(NavigationRequestedEvent, value);
        remove => RemoveHandler(NavigationRequestedEvent, value);
    }

    /// <summary>The new text was edited in the view (<see cref="IsNewTextEditable"/>); <see cref="NewText"/> has the result.</summary>
    public event EventHandler<DiffTextEditedEventArgs>? NewTextEdited
    {
        add => AddHandler(NewTextEditedEvent, value);
        remove => RemoveHandler(NewTextEditedEvent, value);
    }

    /// <summary>The line of the new text being edited in place; null when none is.</summary>
    public int? EditedLine => _editor is null ? null : _editedLine;

    /// <summary>The lines marked by the last click on a line number; null when none is.</summary>
    public (DiffSide Side, int FirstLine, int LastLine)? SelectedLines =>
        _lineSelection is { } s ? (s.Side, s.First, s.Last) : null;

    public FontFamily CodeFontFamily
    {
        get => GetValue(CodeFontFamilyProperty);
        set => SetValue(CodeFontFamilyProperty, value);
    }

    public double CodeFontSize
    {
        get => GetValue(CodeFontSizeProperty);
        set => SetValue(CodeFontSizeProperty, value);
    }

    /// <summary>The computed difference; null before the first layout.</summary>
    public DiffDocument? Document
    {
        get => _document;
        private set => SetAndRaise(DocumentProperty, ref _document, value);
    }

    /// <summary>"+12 −3": added and removed lines.</summary>
    public string Statistics
    {
        get => _statistics;
        private set => SetAndRaise(StatisticsProperty, ref _statistics, value);
    }

    /// <summary>The change last jumped to (0 based), -1 before the first jump.</summary>
    public int CurrentChange
    {
        get => _currentChange;
        private set => SetAndRaise(CurrentChangeProperty, ref _currentChange, value);
    }

    /// <summary>The rows shown now.</summary>
    public IReadOnlyList<DiffRow> Rows => _rows;

    protected override Type StyleKeyOverride => typeof(RiceDiffView);

    /// <summary>Jumps to the next change (F7). False when there is none after the current one.</summary>
    public bool NextChange() => GoToChange(CurrentChange + 1);

    /// <summary>Jumps to the previous change (Shift+F7).</summary>
    public bool PreviousChange() => GoToChange(CurrentChange < 0 ? -1 : CurrentChange - 1);

    public bool GoToChange(int change)
    {
        if (_document is null || change < 0 || change >= _document.ChangeCount)
            return false;
        CurrentChange = change;
        var index = _rows.Select((r, i) => (r, i)).FirstOrDefault(x => x.r.ChangeIndex == change, (null!, -1)).i;
        if (index >= 0 && _rowsHost is not null)
        {
            // A little context above the change, when there is.
            _rowsHost.ScrollIntoView(Math.Min(_rows.Count - 1, index + 6));
            _rowsHost.ScrollIntoView(Math.Max(0, index - 2));
        }
        InvalidateRowVisuals();
        UpdateButtons();
        return true;
    }

    /// <summary>Shows the unchanged lines hidden by a fold row.</summary>
    public void ExpandFold(DiffRow fold)
    {
        if (fold.Kind != DiffRowKind.Fold || !_expanded.Add(fold.Block))
            return;
        BuildRows();
    }

    /// <summary>Folds the unchanged runs again.</summary>
    public void CollapseFolds()
    {
        _expanded.Clear();
        BuildRows();
    }

    /// <summary>
    /// Clicks line <paramref name="number"/> of one side, as a click on its number does: marks it (with
    /// <paramref name="extend"/>, the range from the line clicked before on the same side) and raises
    /// <see cref="LineClicked"/>. Null when the line is not in the text.
    /// </summary>
    public DiffLineClickedEventArgs? ClickLine(DiffSide side, int number, bool extend = false)
    {
        var document = Document ?? DiffDocument.Compute(OldText, NewText, IgnoreWhitespace);
        var count = side == DiffSide.Old ? document.OldLines.Count : document.NewLines.Count;
        if (number < 1 || number > count)
            return null;
        var anchor = extend && _lineSelection is { } previous && previous.Side == side ? previous.Anchor : number;
        var (first, last) = (Math.Min(anchor, number), Math.Max(anchor, number));
        _lineSelection = (side, anchor, first, last);
        InvalidateRowVisuals();
        var args = new DiffLineClickedEventArgs(LineClickedEvent, side, first, last, document.LinesText(side, first, last));
        RaiseEvent(args);
        return args;
    }

    /// <summary>Unmarks the lines of the last click.</summary>
    public void ClearLineSelection()
    {
        _lineSelection = null;
        InvalidateRowVisuals();
    }

    /// <summary>The place in the text at <paramref name="point"/> (in this view's coordinates); null outside the text.</summary>
    public DiffTextPosition? HitTest(Point point)
    {
        foreach (var row in RealizedRows())
        {
            if (this.TranslatePoint(point, row) is { } local && new Rect(row.Bounds.Size).Contains(local))
                return row.HitText(local);
        }
        return null;
    }

    /// <summary>One point larger code (<see cref="AllowZoom"/> or not).</summary>
    public void ZoomIn() => Zoom(CodeFontSize + 1);

    public void ZoomOut() => Zoom(CodeFontSize - 1);

    /// <summary>Back to the size before the first zoom.</summary>
    public void ResetZoom()
    {
        if (_unzoomedFontSize is { } size)
            SetCurrentValue(CodeFontSizeProperty, size);
        _unzoomedFontSize = null;
    }

    private void Zoom(double size)
    {
        _unzoomedFontSize ??= CodeFontSize;
        SetCurrentValue(CodeFontSizeProperty, Math.Clamp(Math.Round(size), 6, 72));
    }

    /// <summary>
    /// Puts the old lines of change <paramref name="change"/> (0 based) back into the new text, as its » button does.
    /// False when there is no such change. Works whether or not <see cref="IsNewTextEditable"/> is set.
    /// </summary>
    public bool RevertChange(int change)
    {
        var document = Document ?? DiffDocument.Compute(OldText, NewText, IgnoreWhitespace);
        var block = document.Blocks.Where(b => b.IsChange).ElementAtOrDefault(change);
        if (change < 0 || block is null)
            return false;
        var lines = document.OldLines.Skip(block.OldStart).Take(block.OldCount).ToList();
        ReplaceNewLines(block.NewStart, block.NewCount, lines);
        return true;
    }

    /// <summary>
    /// Opens the editor on line <paramref name="line"/> (1 based) of the new text, as a double click on it does
    /// (<see cref="IsNewTextEditable"/>). Enter keeps the edit, Shift+Enter breaks the line, Escape cancels.
    /// </summary>
    public bool EditLine(int line)
    {
        if (!IsNewTextEditable || _editorLayer is null || Document is not { } document || line < 1 || line > Math.Max(1, document.NewLines.Count))
            return false;
        CommitEdit();
        var index = _rows.Select((r, i) => (r, i)).FirstOrDefault(x => x.r.NewNumber == line && x.r.Kind != DiffRowKind.Fold, (null!, -1)).i;
        if (index < 0)
        {
            // Inside a fold: unfold it first.
            var fold = _rows.FirstOrDefault(r => r.Kind == DiffRowKind.Fold && document.Blocks[r.Block] is var b
                && line > b.NewStart && line <= b.NewStart + b.NewCount);
            if (fold is null)
                return false;
            ExpandFold(fold);
            index = _rows.Select((r, i) => (r, i)).FirstOrDefault(x => x.r.NewNumber == line && x.r.Kind != DiffRowKind.Fold, (null!, -1)).i;
            if (index < 0)
                return false;
        }
        _rowsHost?.ScrollIntoView(index);
        UpdateLayout();
        var view = RealizedRows().FirstOrDefault(r => r.DataContext is DiffRow row && row.NewNumber == line && row.Kind != DiffRowKind.Fold);
        if (view?.TextPlace(DiffSide.New, line) is not { } place || view.TranslatePoint(place.Origin, _editorLayer) is not { } origin)
            return false;

        _editedLine = line;
        var text = line <= document.NewLines.Count ? document.NewLines[line - 1] : "";
        _editor = new TextBox
        {
            Text = text,
            AcceptsReturn = true,
            TextWrapping = WrapLines ? TextWrapping.Wrap : TextWrapping.NoWrap,
            FontFamily = CodeFontFamily,
            FontSize = CodeFontSize,
            Padding = new Thickness(0),
            // As tall as the line with its spacing, so the marks under it do not show.
            MinHeight = place.Layout.Height + 2,
            VerticalContentAlignment = VerticalAlignment.Center,
            MinWidth = 0,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(0),
            Width = Math.Max(40, view.Bounds.Width - place.Origin.X - 4),
        };
        _editor.Classes.Add("rice-diff-editor");
        // The text box keeps its own background while focused: an opaque frame hides the marked words under it.
        var frame = new Border { Background = Brush("RiceSurfaceBrush"), Child = _editor };
        Canvas.SetLeft(frame, origin.X - 1);
        Canvas.SetTop(frame, origin.Y - 1);
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
        _editor.LostFocus += OnEditorLostFocus;
        _editorLayer.Children.Add(frame);
        _editor.Focus();
        _editor.CaretIndex = text.Length;
        if (RowsScrollViewer is { } scroller)
            scroller.ScrollChanged += OnScrollWhileEditing;
        return true;
    }

    /// <summary>Keeps the edit of the open line editor; false when none is open.</summary>
    public bool CommitEdit() => CloseEditor(keep: true);

    /// <summary>Closes the line editor without keeping the edit.</summary>
    public bool CancelEdit() => CloseEditor(keep: false);

    private bool CloseEditor(bool keep)
    {
        if (_editor is not { } editor)
            return false;
        _editor = null;
        editor.RemoveHandler(KeyDownEvent, OnEditorKeyDown);
        editor.LostFocus -= OnEditorLostFocus;
        if (RowsScrollViewer is { } scroller)
            scroller.ScrollChanged -= OnScrollWhileEditing;
        if (editor.Parent is Border frame)
            _editorLayer?.Children.Remove(frame);
        var lines = DiffDocument.SplitLines((editor.Text ?? "").Replace("\r\n", "\n") + "\n");
        var current = Document is { } document && _editedLine <= document.NewLines.Count ? document.NewLines[_editedLine - 1] : null;
        if (keep && (lines.Count != 1 || lines[0] != current))
            ReplaceNewLines(_editedLine - 1, current is null ? 0 : 1, lines.Count == 0 ? [""] : lines);
        Focus();
        return true;
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter when !e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                CommitEdit();
                e.Handled = true;
                break;
            case Key.Escape:
                CancelEdit();
                e.Handled = true;
                break;
        }
    }

    private void OnEditorLostFocus(object? sender, RoutedEventArgs e) => Dispatcher.UIThread.Post(() => CommitEdit());

    private void OnScrollWhileEditing(object? sender, ScrollChangedEventArgs e)
    {
        if (Math.Abs(e.OffsetDelta.Y) > 0.5)
            CommitEdit();
    }

    private void ReplaceNewLines(int start, int count, IReadOnlyList<string> lines)
    {
        var text = DiffDocument.ReplaceLines(NewText, start, count, lines);
        SetCurrentValue(NewTextProperty, text);
        RaiseEvent(new DiffTextEditedEventArgs(NewTextEditedEvent, start + 1, count, lines.Count, text));
    }

    internal bool CanRevert(DiffRow row) => IsNewTextEditable && _firstRowsOfChanges.Contains(row);

    /// <summary>The word shown as a link while Ctrl is held over it (<see cref="AllowNavigation"/>).</summary>
    internal (DiffSide Side, int Line, TextRange Range)? LinkWord { get; private set; }

    /// <summary>
    /// The pointer is over <paramref name="position"/> of a row (null: over no text). Starts the hover delay of a new
    /// word and returns whether the word is a link now (Ctrl held, <see cref="AllowNavigation"/>).
    /// </summary>
    internal bool PointerOverText(DiffTextPosition? position, KeyModifiers modifiers)
    {
        (DiffTextPosition Position, TextRange Word)? hovered = null;
        if (position is { } p && LineText(p.Side, p.Line) is { } line)
        {
            var word = DiffDocument.WordAt(line, p.Column);
            hovered = (p, word);
        }
        _hoverModifiers = modifiers;
        if (!SameWord(hovered, _hovered))
        {
            _hovered = hovered;
            CloseHover();
            if (hovered is not null)
                _ = DelayHoverAsync((_hoverDelay = new CancellationTokenSource()).Token);
        }
        else if (hovered is not null)
            _hovered = hovered;
        UpdateLink();
        return LinkWord is not null;
    }

    private static bool SameWord((DiffTextPosition Position, TextRange Word)? a, (DiffTextPosition Position, TextRange Word)? b) =>
        (a, b) switch
        {
            (null, null) => true,
            ({ } x, { } y) => x.Position.Side == y.Position.Side && x.Position.Line == y.Position.Line
                && (x.Word.Length > 0 ? x.Word == y.Word : y.Word.Length == 0 && x.Position.Column == y.Position.Column),
            _ => false,
        };

    private void UpdateLink()
    {
        var link = AllowNavigation && _hoverModifiers.HasFlag(KeyModifiers.Control) && _hovered is { Word.Length: > 0 } h
            ? (h.Position.Side, h.Position.Line, h.Word)
            : ((DiffSide, int, TextRange)?)null;
        if (link == LinkWord)
            return;
        LinkWord = link;
        InvalidateRowVisuals();
    }

    private string? LineText(DiffSide side, int line)
    {
        var lines = side == DiffSide.Old ? Document?.OldLines : Document?.NewLines;
        return lines is not null && line >= 1 && line <= lines.Count ? lines[line - 1] : null;
    }

    private async Task DelayHoverAsync(CancellationToken cancel)
    {
        try
        {
            await Task.Delay(Math.Max(1, ToolTip.GetShowDelay(this)), cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        Dispatcher.UIThread.Post(() =>
        {
            if (!cancel.IsCancellationRequested)
                RaiseHover();
        });
    }

    private void RaiseHover()
    {
        if (_hovered is not { } hovered || LineText(hovered.Position.Side, hovered.Position.Line) is not { } line)
            return;
        _hoverCancel?.Cancel();
        var cancel = _hoverCancel = new CancellationTokenSource();
        var args = new DiffTextHoverEventArgs(TextHoveredEvent, hovered.Position, line, hovered.Word, _hoverModifiers, cancel.Token);
        RaiseEvent(args);
        if (args.ToolTip is { } tip)
            ShowToolTip(tip);
        else if (args.ToolTipSource is { } source)
            _ = ShowLaterAsync(source, cancel);
    }

    private async Task ShowLaterAsync(Task<object?> source, CancellationTokenSource cancel)
    {
        object? tip;
        try
        {
            tip = await source;
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            return;
        }
        if (!cancel.IsCancellationRequested && tip is not null)
            ShowToolTip(tip);
    }

    private void ShowToolTip(object tip)
    {
        ToolTip.SetTip(this, tip);
        ToolTip.SetIsOpen(this, true);
        _toolTipShown = true;
    }

    private void CloseHover()
    {
        _hoverDelay?.Cancel();
        _hoverDelay = null;
        _hoverCancel?.Cancel();
        _hoverCancel = null;
        if (!_toolTipShown)
            return;
        _toolTipShown = false;
        ToolTip.SetIsOpen(this, false);
        ToolTip.SetTip(this, null);
    }

    /// <summary>A press on the text of a row: Ctrl+click follows a link, a double click edits a new line. True when handled.</summary>
    internal bool TextPressed(DiffTextPosition position, KeyModifiers modifiers, int clickCount)
    {
        if (AllowNavigation && modifiers.HasFlag(KeyModifiers.Control) && LineText(position.Side, position.Line) is { } line
            && DiffDocument.WordAt(line, position.Column) is { Length: > 0 } word)
        {
            CloseHover();
            RaiseEvent(new DiffTextEventArgs(NavigationRequestedEvent, position, line, word, modifiers));
            return true;
        }
        if (clickCount == 2 && IsNewTextEditable && position.Side == DiffSide.New)
        {
            // After the press: the click itself would move the focus away from the editor.
            Dispatcher.UIThread.Post(() => EditLine(position.Line), DispatcherPriority.Background);
            return true;
        }
        return false;
    }

    private IEnumerable<RiceDiffRowView> RealizedRows() =>
        _rowsHost is null ? [] : _rowsHost.GetRealizedContainers().SelectMany(c => c.GetSelfAndVisualDescendants()).OfType<RiceDiffRowView>();

    internal bool IsLineSelected(DiffSide side, int? number) =>
        number is { } n && _lineSelection is { } s && s.Side == side && n >= s.First && n <= s.Last;

    /// <summary>The difference as a unified diff (<c>git diff</c> format).</summary>
    public string ToUnifiedDiff() =>
        (Document ?? DiffDocument.Compute(OldText, NewText, IgnoreWhitespace))
        .ToUnifiedDiff(OldHeader ?? "a", NewHeader ?? "b", ContextLines < 0 ? 3 : ContextLines);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _previousButton?.Click -= OnPreviousClick;
        _nextButton?.Click -= OnNextClick;
        _rowsHost = e.NameScope.Find<ItemsControl>("PART_Rows");
        _overview = e.NameScope.Find<RiceDiffOverview>("PART_Overview");
        _previousButton = e.NameScope.Find<Button>("PART_PreviousButton");
        _nextButton = e.NameScope.Find<Button>("PART_NextButton");
        _oldHeader = e.NameScope.Find<TextBlock>("PART_OldHeader");
        _newHeader = e.NameScope.Find<TextBlock>("PART_NewHeader");
        _headerGrid = e.NameScope.Find<Grid>("PART_HeaderGrid");
        CancelEdit();
        _editorLayer = e.NameScope.Find<Canvas>("PART_EditorLayer");
        _previousButton?.Click += OnPreviousClick;
        _nextButton?.Click += OnNextClick;
        if (_previousButton is not null)
            ToolTip.SetTip(_previousButton, RiceStrings.DiffPreviousChange);
        if (_nextButton is not null)
            ToolTip.SetTip(_nextButton, RiceStrings.DiffNextChange);
        if (e.NameScope.Find<TextBlock>("PART_IdenticalText") is { } identical)
            identical.Text = RiceStrings.DiffIdentical;
        if (_rowsHost is not null)
            _rowsHost.ItemTemplate = new FuncDataTemplate<DiffRow>((_, _) => new RiceDiffRowView(this), supportsRecycling: true);
        _overview?.Owner = this;
        UpdateHeaders();
        UpdateHeaderSplit();
        PostUpdate();
    }

    private void OnPreviousClick(object? sender, RoutedEventArgs e) => PreviousChange();

    private void OnNextClick(object? sender, RoutedEventArgs e) => NextChange();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var property = change.Property;
        if (property == OldTextProperty || property == NewTextProperty || property == IgnoreWhitespaceProperty)
        {
            CancelEdit();
            CloseHover();
            _hovered = null;
            LinkWord = null;
            _expanded.Clear();
            _lineSelection = null;
            Document = null;
            PostUpdate();
        }
        else if (property == LanguageProperty || property == DecoratorProperty)
            Redecorate();
        else if (property == ViewModeProperty || property == ContextLinesProperty)
        {
            PseudoClasses.Set(":inline", ViewMode == DiffViewMode.Inline);
            UpdateHeaders();
            PostUpdate();
        }
        else if (property == WrapLinesProperty || property == CodeFontFamilyProperty || property == CodeFontSizeProperty
                 || property == LineSpacingProperty)
        {
            CommitEdit();
            RefreshRows();
        }
        else if (property == SplitRatioProperty)
        {
            CommitEdit();
            UpdateHeaderSplit();
            RefreshRows();
        }
        else if (property == IsNewTextEditableProperty)
        {
            if (!IsNewTextEditable)
                CommitEdit();
            InvalidateRowVisuals();
        }
        else if (property == AllowNavigationProperty)
            UpdateLink();
        else if (property == OldHeaderProperty || property == NewHeaderProperty)
            UpdateHeaders();
        else if (property == AllowLineClickProperty && !AllowLineClick)
            ClearLineSelection();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;
        if (e.Key is Key.LeftCtrl or Key.RightCtrl)
        {
            _hoverModifiers |= KeyModifiers.Control;
            UpdateLink();
        }
        e.Handled = (e.Key, e.KeyModifiers) switch
        {
            (Key.F7, KeyModifiers.None) or (Key.Down, KeyModifiers.Alt) => NextChange() || true,
            (Key.F7, KeyModifiers.Shift) or (Key.Up, KeyModifiers.Alt) => PreviousChange() || true,
            (Key.OemPlus or Key.Add, KeyModifiers.Control) when AllowZoom => Do(ZoomIn),
            (Key.OemMinus or Key.Subtract, KeyModifiers.Control) when AllowZoom => Do(ZoomOut),
            (Key.D0 or Key.NumPad0, KeyModifiers.Control) when AllowZoom => Do(ResetZoom),
            _ => false,
        };
    }

    private static bool Do(Action action)
    {
        action();
        return true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key is Key.LeftCtrl or Key.RightCtrl)
        {
            _hoverModifiers &= ~KeyModifiers.Control;
            UpdateLink();
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (AllowZoom && e.KeyModifiers == KeyModifiers.Control && e.Delta.Y != 0)
        {
            if (e.Delta.Y > 0)
                ZoomIn();
            else
                ZoomOut();
            e.Handled = true;
            return;
        }
        base.OnPointerWheelChanged(e);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hovered = null;
        CloseHover();
        UpdateLink();
    }

    // Several properties often change together (both texts, the language): the diff is computed once after them.
    private void PostUpdate()
    {
        if (_updatePosted)
            return;
        _updatePosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _updatePosted = false;
            Update();
        }, DispatcherPriority.Loaded);
    }

    private void Update()
    {
        if (Document is null)
        {
            var document = DiffDocument.Compute(OldText, NewText, IgnoreWhitespace);
            Decorate();
            Document = document;
            Statistics = $"+{document.AddedLines} −{document.RemovedLines}";
            PseudoClasses.Set(":identical", document.IsIdentical);
            CurrentChange = -1;
        }
        BuildRows();
    }

    private void BuildRows()
    {
        if (Document is null)
            return;
        _rows = Document.BuildRows(ViewMode, ContextLines, _expanded);
        _firstRowsOfChanges.Clear();
        var seen = new HashSet<int>();
        foreach (var row in _rows)
            if (row.ChangeIndex >= 0 && seen.Add(row.ChangeIndex))
                _firstRowsOfChanges.Add(row);
        NumberWidth = Math.Max(2, Math.Max(Document.OldLines.Count, Document.NewLines.Count).ToString().Length);
        _rowsHost?.ItemsSource = _rows;
        _overview?.InvalidateVisual();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var count = Document?.ChangeCount ?? 0;
        _previousButton?.IsEnabled = CurrentChange > 0;
        _nextButton?.IsEnabled = CurrentChange < count - 1;
    }

    private void UpdateHeaders()
    {
        var oldHeader = OldHeader ?? RiceStrings.DiffOriginal;
        var newHeader = NewHeader ?? RiceStrings.DiffModified;
        // Inline: "old \u2192 new", or the name once when both are the same file (e.g. an edit).
        _oldHeader?.Text = ViewMode != DiffViewMode.Inline ? oldHeader
            : oldHeader == newHeader ? oldHeader : $"{oldHeader} \u2192 {newHeader}";
        _newHeader?.Text = newHeader;
    }

    // The titles stand over their halves.
    private void UpdateHeaderSplit()
    {
        if (_headerGrid is not { ColumnDefinitions.Count: >= 2 } grid)
            return;
        grid.ColumnDefinitions[0].Width = new GridLength(SplitRatio, GridUnitType.Star);
        grid.ColumnDefinitions[1].Width = new GridLength(1 - SplitRatio, GridUnitType.Star);
    }

    // The rows keep their text layouts; after a font or theme change they are laid out and painted again.
    private void RefreshRows()
    {
        _renderer.Reset();
        if (_rowsHost is null)
            return;
        foreach (var row in RealizedRows())
            row.Reset();
        _overview?.InvalidateVisual();
    }

    private void InvalidateRowVisuals()
    {
        if (_rowsHost is null)
            return;
        foreach (var row in RealizedRows())
            row.InvalidateVisual();
        _overview?.InvalidateVisual();
    }

    internal int NumberWidth { get; private set; } = 2;

    internal ScrollViewer? RowsScrollViewer => _rowsHost?.GetTemplateDescendants().OfType<ScrollViewer>().FirstOrDefault();

    internal void ScrollToFraction(double fraction)
    {
        if (RowsScrollViewer is not { } scroller)
            return;
        var y = fraction * scroller.Extent.Height - scroller.Viewport.Height / 2;
        scroller.Offset = new Vector(scroller.Offset.X, Math.Clamp(y, 0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height)));
    }

    internal IBrush? Brush(string key) => _renderer.Brush(key);

    internal CodeTextRenderer Renderer => _renderer;

    /// <summary>The decorator in use: <see cref="Decorator"/>, else the one of <see cref="Language"/>; null: plain text.</summary>
    public CodeDecorator? ActualDecorator => Decorator ?? CodeDecorators.For(Language);

    /// <summary>The decorated line <paramref name="number"/> (1 based) of a side; empty without one.</summary>
    internal CodeLine LineOf(bool oldSide, int? number)
    {
        var lines = oldSide ? _oldLines : _newLines;
        return number is { } n && n >= 1 && n - 1 < lines.Count ? lines[n - 1] : CodeLine.Empty;
    }

    private void Decorate()
    {
        var decorator = ActualDecorator;
        _oldLines = decorator is null || string.IsNullOrEmpty(OldText) ? [] : decorator.Decorate(OldText);
        _newLines = decorator is null || string.IsNullOrEmpty(NewText) ? [] : decorator.Decorate(NewText);
    }

    // Other colors for the same diff: the rows are laid out again, the diff and its unfolded parts are kept.
    private void Redecorate()
    {
        if (Document is null)
        {
            PostUpdate();
            return;
        }
        Decorate();
        RefreshRows();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        CodeDecorators.Changed += OnDecoratorsChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        CodeDecorators.Changed -= OnDecoratorsChanged;
        CommitEdit();
        CloseHover();
    }

    private void OnDecoratorsChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Redecorate);
}
