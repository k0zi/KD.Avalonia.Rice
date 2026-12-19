using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls.Pivot;

/// <summary>What the parts of the grid share: where its columns are, and how a cell is drawn.</summary>
internal abstract class PivotPart : Control
{
    public const double Padding = 10;

    protected PivotPart(RicePivotGrid grid)
    {
        Grid = grid;
        ClipToBounds = true;
    }

    protected RicePivotGrid Grid { get; }

    protected FormattedText Format(string text, IBrush? brush, FontWeight weight = FontWeight.Normal, double width = double.PositiveInfinity)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(Grid.FontFamily, weight: weight), Grid.FontSize, brush) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        if (double.IsFinite(width))
            formatted.MaxTextWidth = Math.Max(1, width);
        return formatted;
    }

    /// <summary>Numbers stand at the right, names at the left.</summary>
    protected void DrawText(DrawingContext context, string text, Rect cell, IBrush? brush, FontWeight weight = FontWeight.Normal, bool right = false, double indent = 0)
    {
        if (text.Length == 0)
            return;
        var formatted = Format(text, brush, weight, cell.Width - 2 * Padding - indent);
        var x = right ? cell.Right - Padding - formatted.Width : cell.X + Padding + indent;
        context.DrawText(formatted, new Point(x, cell.Center.Y - formatted.Height / 2));
    }

    /// <summary>The numbers of a row in sight, clipped at the fixed columns.</summary>
    protected void DrawNumbers(DrawingContext context, PivotGroup row, FontWeight weight, Action<int, Rect>? before = null)
    {
        var model = Grid.Model;
        using var clip = context.PushClip(new Rect(Grid.FixedWidth, 0, Math.Max(0, Bounds.Width - Grid.FixedWidth), Bounds.Height));
        var (first, last) = Grid.ColumnsInSight;
        for (var c = first; c <= last; c++)
        {
            var cell = new Rect(Grid.ColumnX(c), 0, Grid.ColumnWidth, Bounds.Height);
            before?.Invoke(c, cell);
            var isTotal = c == model.LeafColumns.Count;
            DrawText(context, model.Format(model.Get(row, Grid.ColumnOf(c))), cell, Grid.Foreground, isTotal ? FontWeight.SemiBold : weight, right: true);
        }
    }

    protected void DrawFixedEdge(DrawingContext context)
    {
        var x = Math.Round(Grid.FixedWidth) - 0.5;
        context.DrawLine(new Pen(Grid.Brush("RiceBorderBrush")), new Point(x, 0), new Point(x, Bounds.Height));
    }
}

/// <summary>The headers: a row per column field, the names of the row fields in the last one, with the arrow of the order.</summary>
internal sealed class PivotHeader(RicePivotGrid grid) : PivotPart(grid)
{
    private int Lines => Math.Max(1, Grid.ColumnFields.Count);

    protected override Size MeasureOverride(Size availableSize) => new(0, Lines * Grid.RowHeight);

    /// <summary>The column at a point: below 0 are the fixed ones (-1 is the first); null outside, or on a group of columns.</summary>
    public int? ColumnAt(Point point)
    {
        if (point.Y < (Lines - 1) * Grid.RowHeight)
            return null;
        if (point.X < Grid.FixedWidth)
        {
            for (int i = 0, x = 0; i < Grid.FieldWidths.Count; i++)
                if (point.X < (x += (int)Grid.FieldWidths[i]))
                    return -1 - i;
            return null;
        }
        var column = (int)((point.X - Grid.ColumnX(0)) / Grid.ColumnWidth);
        return column >= 0 && column < Grid.ColumnCount ? column : null;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Grid.Brush("RiceTrackBrush") ?? Brushes.Transparent, new Rect(Bounds.Size));
        var height = Grid.RowHeight;
        var line = new Pen(Grid.Brush("RiceBorderBrush"));
        var muted = Grid.Brush("RiceForegroundMutedBrush");
        var model = Grid.Model;
        var total = model.LeafColumns.Count;
        var bottom = (Lines - 1) * height;

        using (context.PushClip(new Rect(Grid.FixedWidth, 0, Math.Max(0, Bounds.Width - Grid.FixedWidth), Bounds.Height)))
        {
            foreach (var group in PivotModel.Descendants(model.Columns))
            {
                var isLeaf = group.Level == Lines - 1;
                var cell = new Rect(Grid.ColumnX(group.Index), group.Level * height, group.Span * Grid.ColumnWidth, height);
                if (cell.Right < Grid.FixedWidth || cell.X > Bounds.Width)
                    continue;
                if (isLeaf)
                    DrawColumnName(context, group.Text, cell, group.Index);
                else
                {
                    // The name of a wide group stays in sight.
                    var x = Math.Max(cell.X, Grid.FixedWidth);
                    DrawText(context, group.Text, new Rect(x, cell.Y, Math.Max(0, Math.Min(cell.Right, Bounds.Width) - x), height), Grid.Foreground, FontWeight.SemiBold);
                    context.DrawLine(line, new Point(cell.X, cell.Bottom - 0.5), new Point(cell.Right, cell.Bottom - 0.5));
                }
                context.DrawLine(line, new Point(Math.Round(cell.Right) - 0.5, cell.Y), new Point(Math.Round(cell.Right) - 0.5, cell.Bottom));
            }
            if (Grid.ColumnFields.Count == 0)
                DrawColumnName(context, model.ColumnName(model.Columns), new Rect(Grid.ColumnX(0), bottom, Grid.ColumnWidth, height), 0);
            else if (Grid.ColumnCount > total)
                DrawColumnName(context, RiceStrings.PivotTotal, new Rect(Grid.ColumnX(total), bottom, Grid.ColumnWidth, height), total);
        }

        double left = 0;
        // Fields just added have no width before the next refresh.
        for (var i = 0; i < Math.Min(Grid.RowFields.Count, Grid.FieldWidths.Count); i++)
        {
            var cell = new Rect(left, bottom, Grid.FieldWidths[i], height);
            var arrow = Grid.SortColumn is null && i == 0 && Grid.SortDescending ? "  ▼" : "";
            DrawText(context, Grid.RowFields[i].Header + arrow, cell, Grid.Foreground, FontWeight.SemiBold);
            // The names of the column fields, over the fixed columns.
            left = cell.Right;
        }
        for (var i = 0; i < Grid.ColumnFields.Count - 1; i++)
            DrawText(context, Grid.ColumnFields[i].Header, new Rect(0, i * height, Grid.FixedWidth, height), muted);
        DrawFixedEdge(context);
        context.DrawLine(line, new Point(0, Bounds.Height - 0.5), new Point(Bounds.Width, Bounds.Height - 0.5));
    }

    private void DrawColumnName(DrawingContext context, string name, Rect cell, int column)
    {
        var arrow = Grid.SortColumn == column ? Grid.SortDescending ? "▼ " : "▲ " : "";
        DrawText(context, arrow + name, cell, Grid.Foreground, FontWeight.SemiBold, right: true);
    }
}

/// <summary>The totals of the columns, always in sight below the rows.</summary>
internal sealed class PivotTotals(RicePivotGrid grid) : PivotPart(grid)
{
    protected override Size MeasureOverride(Size availableSize) => new(0, Grid.ShowsTotalRow ? Grid.RowHeight : 0);

    public override void Render(DrawingContext context)
    {
        if (!Grid.ShowsTotalRow)
            return;
        context.FillRectangle(Grid.Brush("RiceTrackBrush") ?? Brushes.Transparent, new Rect(Bounds.Size));
        DrawNumbers(context, Grid.Model.Rows, FontWeight.SemiBold);
        DrawText(context, RiceStrings.PivotTotal, new Rect(0, 0, Math.Max(80, Grid.FixedWidth), Bounds.Height), Grid.Foreground, FontWeight.SemiBold);
        DrawFixedEdge(context);
        context.DrawLine(new Pen(Grid.Brush("RiceBorderBrush")), new Point(0, 0.5), new Point(Bounds.Width, 0.5));
    }
}

/// <summary>A row in sight, drawn by itself: the colors, the selection, the numbers and the names in the fixed columns.</summary>
internal sealed class PivotRowView(RicePivotGrid grid) : PivotPart(grid)
{
    public const double ExpanderWidth = 18;

    public PivotGroup? Row { get; private set; }

    public int Index { get; private set; }

    public void Update(PivotGroup row, int index)
    {
        (Row, Index) = (row, index);
        InvalidateVisual();
    }

    /// <summary>The arrow in front of the name of a group with rows below it.</summary>
    public bool IsExpander(Point point)
    {
        if (Row is not { Children.Count: > 0 } row)
            return false;
        var x = Grid.FieldX(row.Level);
        return point.X >= x && point.X < x + ExpanderWidth + Padding;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RowPeer(this);

    public override void Render(DrawingContext context)
    {
        if (Row is not { } row)
            return;
        var isGroup = row.Children.Count > 0;
        // The whole row takes the pointer, not only its texts.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (isGroup && Grid.Brush("RiceTimelineRowAltBrush") is { } shade)
            context.FillRectangle(shade, new Rect(Bounds.Size));
        var selection = Grid.Brush("RiceSelectedRowBrush");
        var accent = Grid.Brush("RiceAccentBrush");
        DrawNumbers(context, row, isGroup ? FontWeight.SemiBold : FontWeight.Normal, (c, cell) =>
        {
            if (Grid.HeatOf(row, c) is { } heat && Grid.Brush("RiceChartHeatHighBrush") is { } high)
                using (context.PushOpacity(0.05 + 0.4 * heat))
                    context.FillRectangle(high, cell.Deflate(new Thickness(0.5, 0.5)));
            if (selection is not null && Grid.IsSelected(Index, c))
                context.FillRectangle(selection, cell);
            if (Grid.Active == (Index, c))
                context.DrawRectangle(new Pen(accent, Grid.IsKeyboardFocusWithin ? 2 : 1), cell.Deflate(1));
        });

        var names = new Rect(0, 0, Grid.FixedWidth, Bounds.Height);
        if (Grid.IsRowActive(Index) && selection is not null)
            context.FillRectangle(selection, names);
        if (row.Level < Grid.FieldWidths.Count)
        {
            var cell = new Rect(Grid.FieldX(row.Level), 0, Math.Max(0, Grid.FixedWidth - Grid.FieldX(row.Level)), Bounds.Height);
            // Names line up with those of the rows that have an arrow.
            var indent = row.Level < Grid.RowFields.Count - 1 ? ExpanderWidth : 0;
            if (isGroup)
                DrawArrow(context, new Point(cell.X + Padding + 5, cell.Center.Y), row.IsExpanded);
            DrawText(context, row.Text, cell, Grid.Foreground, isGroup ? FontWeight.SemiBold : FontWeight.Normal, indent: indent);
        }
        DrawFixedEdge(context);
        context.DrawLine(new Pen(Grid.Brush("RiceSchedulerGridBrush")), new Point(0, Bounds.Height - 0.5), new Point(Bounds.Width, Bounds.Height - 0.5));
    }

    private void DrawArrow(DrawingContext context, Point center, bool expanded)
    {
        var pen = new Pen(Grid.Brush("RiceForegroundMutedBrush"), 1.6, lineCap: PenLineCap.Round);
        var (a, b, c) = expanded
            ? (new Point(-4, -2), new Point(0, 2), new Point(4, -2))
            : (new Point(-2, -4), new Point(2, 0), new Point(-2, 4));
        context.DrawLine(pen, center + a, center + b);
        context.DrawLine(pen, center + b, center + c);
    }

    // The name of the row and its numbers with their columns, since the cells are no controls of their own.
    private sealed class RowPeer(PivotRowView owner) : ControlAutomationPeer(owner), IExpandCollapseProvider
    {
        private PivotRowView View => (PivotRowView)Owner;

        public ExpandCollapseState ExpandCollapseState => View.Row switch
        {
            { Children.Count: > 0, IsExpanded: true } => ExpandCollapseState.Expanded,
            { Children.Count: > 0 } => ExpandCollapseState.Collapsed,
            _ => ExpandCollapseState.LeafNode,
        };

        public bool ShowsMenu => false;

        public void Expand() => Set(true);

        public void Collapse() => Set(false);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.DataItem;

        protected override string? GetNameCore()
        {
            if (View.Row is not { } row)
                return null;
            var model = View.Grid.Model;
            var numbers = Enumerable.Range(0, View.Grid.ColumnCount)
                .Select(View.Grid.ColumnOf)
                .Where(c => model.Get(row, c) is not null)
                .Select(c => $"{(c.Parent is null && View.Grid.ColumnFields.Count > 0 ? RiceStrings.PivotTotal : model.ColumnName(c))} {model.Format(model.Get(row, c))}");
            return $"{row.Text}: {string.Join(", ", numbers)}";
        }

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;

        private void Set(bool expanded)
        {
            if (View.Row is { } row && row.IsExpanded != expanded)
                View.Grid.Toggle(row);
        }
    }
}

/// <summary>The rows in sight, inside the scroll viewer.</summary>
internal sealed class PivotCanvas : Panel
{
    private readonly RicePivotGrid _grid;

    public PivotCanvas(RicePivotGrid grid)
    {
        _grid = grid;
        Background = Brushes.Transparent;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            child.Measure(availableSize);
        return _grid.ContentSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
            if (child is PivotRowView { IsVisible: true } row)
                row.Arrange(new Rect(_grid.ScrollOffset.X, row.Index * _grid.RowHeight, _grid.SightSize.Width, _grid.RowHeight));
        return finalSize;
    }
}
