using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using KD.Avalonia.Rice.Controls.Code;

namespace KD.Avalonia.Rice.Controls.Diffs;

/// <summary>
/// One row of a <see cref="RiceDiffView"/> (its <c>DataContext</c> is a <see cref="DiffRow"/>), drawn directly:
/// line numbers, the +/− sign, the line with syntax colors and the changed words marked, wrapped to the width.
/// </summary>
internal sealed class RiceDiffRowView : Control
{
    private const double TextPadding = 8;
    private const double SignWidth = 16;
    private const double VerticalPadding = 1;

    private const double RevertWidth = 18;
    private const double DividerGrip = 4;

    internal static readonly Cursor HandCursor = new(StandardCursorType.Hand);
    internal static readonly Cursor SplitCursor = new(StandardCursorType.SizeWestEast);
    private static readonly Cursor TextCursor = new(StandardCursorType.Ibeam);

    private readonly RiceDiffView _owner;
    private TextLayout? _oldLayout;
    private TextLayout? _newLayout;
    private IReadOnlyList<CodeDecoration> _oldDecorations = [];
    private IReadOnlyList<CodeDecoration> _newDecorations = [];
    private double _lineHeight;
    private double _numberWidth;
    private double _layoutWidth = -1;
    private bool _dragging;

    public RiceDiffRowView(RiceDiffView owner)
    {
        _owner = owner;
        ClipToBounds = true;
    }

    private DiffRow? Row => DataContext as DiffRow;

    private bool SideBySide => _owner.ViewMode == DiffViewMode.SideBySide;

    private Typeface Typeface => new(_owner.CodeFontFamily);

    /// <summary>Where the right half starts, side by side.</summary>
    private static double Half(double width, double ratio) => Math.Floor(width * ratio);

    /// <summary>The height of one line of text (the font's, times <see cref="RiceDiffView.LineSpacing"/>).</summary>
    private double LineBox => _lineHeight * _owner.LineSpacing;

    /// <summary>The top of the numbers and signs, so they sit on the first line of text.</summary>
    private double NumberTop => VerticalPadding + (LineBox - _lineHeight) / 2;

    internal void Reset()
    {
        _oldLayout?.Dispose();
        _newLayout?.Dispose();
        _oldLayout = _newLayout = null;
        _oldDecorations = _newDecorations = [];
        _layoutWidth = -1;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Cursor = Row?.Kind == DiffRowKind.Fold ? HandCursor : null;
        Reset();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 1000 : availableSize.Width;
        EnsureLayouts(width);
        if (Row is not { } row)
            return default;
        if (row.Kind == DiffRowKind.Fold)
            return new Size(0, _lineHeight + 10);
        var height = Math.Max(LineBox, Math.Max(_oldLayout?.Height ?? 0, _newLayout?.Height ?? 0));
        return new Size(0, height + 2 * VerticalPadding);
    }

    private void EnsureLayouts(double width)
    {
        if (Math.Abs(width - _layoutWidth) < 0.5 && (_oldLayout is not null || _newLayout is not null || Row?.Kind == DiffRowKind.Fold))
            return;
        _oldLayout?.Dispose();
        _newLayout?.Dispose();
        _oldLayout = _newLayout = null;
        _oldDecorations = _newDecorations = [];
        _layoutWidth = width;
        using (var sample = new TextLayout("0", Typeface, _owner.CodeFontSize, null))
        {
            _lineHeight = sample.Height;
            _numberWidth = sample.WidthIncludingTrailingWhitespace * _owner.NumberWidth + 2 * TextPadding;
        }
        if (Row is not { } row || row.Kind == DiffRowKind.Fold)
            return;
        if (SideBySide)
        {
            var half = Half(width, _owner.SplitRatio);
            var oldWidth = Math.Max(20, half - _numberWidth - SignWidth - TextPadding);
            var newWidth = Math.Max(20, width - half - 1 - _numberWidth - SignWidth - TextPadding);
            if (row.OldText is not null)
                _oldLayout = Layout(row.OldText, _owner.LineOf(true, row.OldNumber), oldWidth, out _oldDecorations);
            if (row.NewText is not null)
                _newLayout = Layout(row.NewText, _owner.LineOf(false, row.NewNumber), newWidth, out _newDecorations);
        }
        else
        {
            var textWidth = Math.Max(20, width - 2 * _numberWidth - SignWidth - TextPadding);
            var oldSide = row.Kind == DiffRowKind.Removed;
            var text = oldSide ? row.OldText : row.NewText ?? row.OldText;
            if (text is not null)
                _newLayout = Layout(text, _owner.LineOf(oldSide || row.NewText is null, oldSide ? row.OldNumber : row.NewNumber ?? row.OldNumber), textWidth,
                    out _newDecorations);
        }
    }

    private TextLayout Layout(string text, CodeLine line, double width, out IReadOnlyList<CodeDecoration> decorations)
    {
        int[] starts = [0];
        var drawn = CodeTextRenderer.Decorations([line], starts, null, text.Length);
        decorations = drawn;
        var segments = CodeTextRenderer.Segments([line], starts, drawn, text.Length);
        var foreground = _owner.Brush("RiceForegroundBrush");
        var overrides = _owner.Renderer.RunProperties(segments, _owner.CodeFontFamily, FontWeight.Normal, _owner.CodeFontSize, foreground, null);
        return new TextLayout(text, Typeface, _owner.CodeFontSize, foreground, TextAlignment.Left,
            _owner.WrapLines ? TextWrapping.Wrap : TextWrapping.NoWrap, null, null, FlowDirection.LeftToRight,
            _owner.WrapLines ? width : double.PositiveInfinity, double.PositiveInfinity,
            _owner.LineSpacing > 1.001 ? LineBox : double.NaN, 0, 0, null, overrides);
    }

    public override void Render(DrawingContext context)
    {
        if (Row is not { } row)
            return;
        EnsureLayouts(Bounds.Width);
        var size = Bounds.Size;
        if (row.Kind == DiffRowKind.Fold)
        {
            RenderFold(context, row, size);
            return;
        }

        if (SideBySide)
        {
            var half = Half(size.Width, _owner.SplitRatio);
            var oldKind = row.Kind switch
            {
                DiffRowKind.Removed or DiffRowKind.Changed => SideKind.Removed,
                DiffRowKind.Added => SideKind.Empty,
                _ => SideKind.Context,
            };
            var newKind = row.Kind switch
            {
                DiffRowKind.Added or DiffRowKind.Changed => SideKind.Added,
                DiffRowKind.Removed => SideKind.Empty,
                _ => SideKind.Context,
            };
            RenderSide(context, new Rect(0, 0, half, size.Height), oldKind, row.OldNumber, null, _oldLayout, _oldDecorations, row.OldChanges,
                numberSelected: _owner.IsLineSelected(DiffSide.Old, row.OldNumber));
            RenderSide(context, new Rect(half + 1, 0, size.Width - half - 1, size.Height), newKind, row.NewNumber, null, _newLayout, _newDecorations,
                row.NewChanges, numberSelected: _owner.IsLineSelected(DiffSide.New, row.NewNumber));
            if (_owner.Brush("RiceBorderBrush") is { } divider)
                context.FillRectangle(divider, new Rect(half, 0, 1, size.Height));
            if (_owner.CanRevert(row))
                DrawRevert(context, new Rect(half - RevertWidth, 0, RevertWidth, Math.Min(size.Height, LineBox + 2 * VerticalPadding)), "»");
        }
        else
        {
            var changes = row.Kind == DiffRowKind.Removed ? row.OldChanges : row.NewChanges;
            var kind = row.Kind switch
            {
                DiffRowKind.Removed => SideKind.Removed,
                DiffRowKind.Added => SideKind.Added,
                _ => SideKind.Context,
            };
            RenderSide(context, new Rect(size), kind, row.OldNumber, row.NewNumber, _newLayout, _newDecorations, changes, inline: true,
                numberSelected: _owner.IsLineSelected(DiffSide.Old, row.OldNumber),
                secondNumberSelected: _owner.IsLineSelected(DiffSide.New, row.NewNumber));
            if (_owner.CanRevert(row))
                DrawRevert(context, new Rect(size.Width - RevertWidth - 2, 0, RevertWidth, Math.Min(size.Height, LineBox + 2 * VerticalPadding)), "↶");
        }

        // Ctrl over a word that can be followed (AllowNavigation): underlined like a link.
        if (_owner.LinkWord is { } link && TextPlace(link.Side, link.Line) is { } place)
        {
            var (layout, origin) = place;
            if (_owner.Brush("RiceAccentBrush") is { } linkBrush)
                foreach (var rect in layout.HitTestTextRange(link.Range.Start, link.Range.Length))
                    context.FillRectangle(linkBrush, new Rect(origin.X + rect.X, origin.Y + rect.Bottom - 1, rect.Width, 1));
        }

        // The change last jumped to carries an accent bar.
        if (row.ChangeIndex >= 0 && row.ChangeIndex == _owner.CurrentChange && _owner.Brush("RiceAccentBrush") is { } accent)
            context.FillRectangle(accent, new Rect(0, 0, 3, size.Height));
    }

    // What one side of a row shows; Empty is the side without a line of a one sided row.
    private enum SideKind
    {
        Context,
        Removed,
        Added,
        Empty,
    }

    private void RenderSide(DrawingContext context, Rect cell, SideKind kind, int? number, int? secondNumber, TextLayout? layout,
        IReadOnlyList<CodeDecoration> decorations, IReadOnlyList<TextRange> changes, bool inline = false, bool numberSelected = false, bool secondNumberSelected = false)
    {
        var (background, word, mark, sign) = kind switch
        {
            SideKind.Removed => ("RiceDiffRemovedBrush", "RiceDiffRemovedWordBrush", "RiceDiffRemovedMarkBrush", "−"),
            SideKind.Added => ("RiceDiffAddedBrush", "RiceDiffAddedWordBrush", "RiceDiffAddedMarkBrush", "+"),
            SideKind.Empty => ("RiceDiffEmptyBrush", null, null, null),
            _ => ((string?)null, (string?)null, (string?)null, (string?)null),
        };
        if (background is not null && _owner.Brush(background) is { } fill)
            context.FillRectangle(fill, cell);

        // The numbers of the lines marked by a click (AllowLineClick).
        if ((numberSelected || secondNumberSelected) && _owner.Brush("RiceSelectedRowBrush") is { } selected)
        {
            if (numberSelected)
                context.FillRectangle(selected, new Rect(cell.X, 0, _numberWidth, cell.Height));
            if (secondNumberSelected && inline)
                context.FillRectangle(selected, new Rect(cell.X + _numberWidth, 0, _numberWidth, cell.Height));
        }

        var muted = _owner.Brush("RiceForegroundMutedBrush");
        var x = cell.X;
        DrawNumber(context, number, x, muted);
        x += _numberWidth;
        if (inline)
        {
            DrawNumber(context, secondNumber, x, muted);
            x += _numberWidth;
        }
        if (sign is not null)
        {
            var signText = Text(sign, mark is null ? muted : _owner.Brush(mark));
            context.DrawText(signText, new Point(x + (SignWidth - signText.Width) / 2, NumberTop));
        }
        x += SignWidth;
        if (layout is null)
            return;

        var origin = new Point(x, VerticalPadding);
        using (context.PushClip(new Rect(x, 0, Math.Max(0, cell.Right - x), cell.Height)))
        {
            if (word is not null && _owner.Brush(word) is { } wordBrush)
            {
                foreach (var range in changes)
                {
                    foreach (var rect in layout.HitTestTextRange(range.Start, range.Length))
                        context.FillRectangle(wordBrush, rect.Translate(origin), 2);
                }
            }
            var length = layout.TextLines.Sum(l => l.Length);
            _owner.Renderer.DrawBackgrounds(context, layout, origin, decorations, length);
            layout.Draw(context, origin);
            _owner.Renderer.DrawLines(context, layout, origin, decorations, length);
        }
    }

    private void DrawNumber(DrawingContext context, int? number, double x, IBrush? brush)
    {
        if (number is not { } n)
            return;
        var text = Text(n.ToString(CultureInfo.InvariantCulture), brush);
        context.DrawText(text, new Point(x + _numberWidth - TextPadding - text.Width, NumberTop));
    }

    private void DrawRevert(DrawingContext context, Rect rect, string glyph)
    {
        var text = Text(glyph, _owner.Brush("RiceAccentBrush"));
        context.DrawText(text, new Point(rect.X + (rect.Width - text.Width) / 2, NumberTop));
    }

    /// <summary>The revert button of the first row of a change (<see cref="RiceDiffView.IsNewTextEditable"/>), in row coordinates.</summary>
    internal Rect? RevertRect()
    {
        if (Row is not { } row || !_owner.CanRevert(row))
            return null;
        var height = Math.Min(Bounds.Height, LineBox + 2 * VerticalPadding);
        return SideBySide
            ? new Rect(Half(Bounds.Width, _owner.SplitRatio) - RevertWidth, 0, RevertWidth, height)
            : new Rect(Bounds.Width - RevertWidth - 2, 0, RevertWidth, height);
    }

    /// <summary>The layout of a line of this row and where its text starts; null when the row does not show it.</summary>
    internal (TextLayout Layout, Point Origin)? TextPlace(DiffSide side, int line)
    {
        if (Row is not { } row || row.Kind == DiffRowKind.Fold)
            return null;
        EnsureLayouts(Bounds.Width);
        if (SideBySide)
        {
            if (side == DiffSide.Old && row.OldNumber == line && _oldLayout is not null)
                return (_oldLayout, new Point(_numberWidth + SignWidth, VerticalPadding));
            if (side == DiffSide.New && row.NewNumber == line && _newLayout is not null)
                return (_newLayout, new Point(Half(Bounds.Width, _owner.SplitRatio) + 1 + _numberWidth + SignWidth, VerticalPadding));
            return null;
        }
        return InlinePosition(row) is { } shown && shown.Side == side && shown.Line == line && _newLayout is not null
            ? (_newLayout, new Point(2 * _numberWidth + SignWidth, VerticalPadding))
            : null;
    }

    /// <summary>The line an inline row shows: the old one of a removed row, else the new one.</summary>
    private static (DiffSide Side, int Line)? InlinePosition(DiffRow row) =>
        row.Kind == DiffRowKind.Removed || row.NewNumber is null
            ? row.OldNumber is { } old ? (DiffSide.Old, old) : null
            : (DiffSide.New, row.NewNumber.Value);

    /// <summary>The place in the text at <paramref name="point"/> (row coordinates); null outside the text.</summary>
    internal DiffTextPosition? HitText(Point point)
    {
        if (Row is not { } row || row.Kind == DiffRowKind.Fold)
            return null;
        EnsureLayouts(Bounds.Width);
        (DiffSide Side, int Line)? shown;
        if (SideBySide)
        {
            var half = Half(Bounds.Width, _owner.SplitRatio);
            shown = point.X < half
                ? row.OldNumber is { } old ? (DiffSide.Old, old) : null
                : row.NewNumber is { } added ? (DiffSide.New, added) : null;
        }
        else
            shown = InlinePosition(row);
        if (shown is not { } s || TextPlace(s.Side, s.Line) is not { } place)
            return null;
        var local = point - place.Origin;
        if (local.X < 0 || local.Y < 0 || local.Y > place.Layout.Height || local.X > place.Layout.WidthIncludingTrailingWhitespace)
            return null;
        var hit = place.Layout.HitTestPoint(new Point(local.X, local.Y));
        if (!hit.IsInside)
            return null;
        return new DiffTextPosition(s.Side, s.Line, hit.CharacterHit.FirstCharacterIndex);
    }

    /// <summary>Whether <paramref name="x"/> is on the line between the halves (side by side), where it can be dragged.</summary>
    private bool OnDivider(double x) =>
        SideBySide && Math.Abs(x - Half(Bounds.Width, _owner.SplitRatio) - 0.5) <= DividerGrip;

    private void RenderFold(DrawingContext context, DiffRow row, Size size)
    {
        if (_owner.Brush(IsPointerOver ? "RiceHoverBrush" : "RiceDiffEmptyBrush") is { } fill)
            context.FillRectangle(fill, new Rect(size));
        var text = Text("⋯  " + string.Format(CultureInfo.CurrentCulture, RiceStrings.DiffHiddenLines, row.HiddenCount),
            _owner.Brush("RiceForegroundMutedBrush"));
        context.DrawText(text, new Point(_numberWidth + SignWidth, (size.Height - text.Height) / 2));
    }

    private FormattedText Text(string text, IBrush? brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface, _owner.CodeFontSize, brush);

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        if (Row?.Kind == DiffRowKind.Fold)
            InvalidateVisual();
    }


    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        if (_dragging)
        {
            if (Bounds.Width > 0)
                _owner.SplitRatio = point.X / Bounds.Width;
            e.Handled = true;
            return;
        }
        if (Row is not { } row || row.Kind == DiffRowKind.Fold)
            return;
        var text = HitText(point);
        var link = _owner.PointerOverText(text, e.KeyModifiers);
        var onRevert = RevertRect() is { } revert && revert.Contains(point);
        if (onRevert != ToolTip.GetTip(this) is not null)
        {
            ToolTip.SetTip(this, onRevert ? RiceStrings.DiffRevertChange : null);
            ToolTip.SetIsOpen(this, onRevert);
        }
        Cursor = OnDivider(point.X) ? SplitCursor
            : onRevert ? HandCursor
            : _owner.AllowLineClick && HitNumber(row, SideBySide, Bounds.Width, _numberWidth, point.X, _owner.SplitRatio) is not null ? HandCursor
            : text is null ? null
            : link ? HandCursor : TextCursor;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (Row?.Kind == DiffRowKind.Fold)
            InvalidateVisual();
        _owner.PointerOverText(null, e.KeyModifiers);
        if (ToolTip.GetTip(this) is not null)
        {
            ToolTip.SetIsOpen(this, false);
            ToolTip.SetTip(this, null);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (Row is not { } row || !point.Properties.IsLeftButtonPressed)
            return;
        var position = point.Position;
        if (row.Kind == DiffRowKind.Fold)
        {
            _owner.ExpandFold(row);
            e.Handled = true;
        }
        else if (OnDivider(position.X))
        {
            if (e.ClickCount == 2)
                _owner.SplitRatio = 0.5;
            else
            {
                _dragging = true;
                e.Pointer.Capture(this);
            }
            e.Handled = true;
        }
        else if (RevertRect() is { } revert && revert.Contains(position))
        {
            _owner.RevertChange(row.ChangeIndex);
            e.Handled = true;
        }
        else if (_owner.AllowLineClick
                 && HitNumber(row, SideBySide, Bounds.Width, _numberWidth, position.X, _owner.SplitRatio) is { } hit)
        {
            _owner.ClickLine(hit.Side, hit.Number, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }
        else if (HitText(position) is { } text)
            e.Handled = _owner.TextPressed(text, e.KeyModifiers, e.ClickCount);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_dragging)
            return;
        _dragging = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
    }

    /// <summary>
    /// The line whose number (or +/− sign) is at <paramref name="x"/>; null elsewhere. Side by side the left half is
    /// the old text; inline the first column is the old number, the second the new one, and a row without a number in
    /// the clicked column gives the other.
    /// </summary>
    internal static (DiffSide Side, int Number)? HitNumber(DiffRow row, bool sideBySide, double width, double numberWidth, double x,
        double ratio = 0.5)
    {
        if (row.Kind == DiffRowKind.Fold || x < 0)
            return null;
        if (sideBySide)
        {
            var half = Half(width, ratio);
            if (x < half)
                return x < numberWidth + SignWidth && row.OldNumber is { } old ? (DiffSide.Old, old) : null;
            var local = x - half - 1;
            return local >= 0 && local < numberWidth + SignWidth && row.NewNumber is { } added ? (DiffSide.New, added) : null;
        }
        if (x >= 2 * numberWidth + SignWidth)
            return null;
        var oldColumn = x < numberWidth;
        return (oldColumn ? row.OldNumber : row.NewNumber) is { } own
            ? (oldColumn ? DiffSide.Old : DiffSide.New, own)
            : (oldColumn ? row.NewNumber : row.OldNumber) is { } other
                ? (oldColumn ? DiffSide.New : DiffSide.Old, other)
                : null;
    }
}
