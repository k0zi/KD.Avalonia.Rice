using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls.Pivot;

/// <summary>
/// Sums up items in a table: groups of rows by <see cref="RowFields"/>, columns by <see cref="ColumnFields"/> and a number in
/// each cell (<see cref="Value"/>), with subtotals in the rows of the groups. Groups open and close, a click on a header orders
/// the rows by that column, <see cref="CellActivated"/> has the items behind a cell.
/// <para>
/// The fields are delegates, set from code, so nothing is looked up by name. The grid follows the collection, but not the
/// properties of its items: call <see cref="Refresh"/> when they change. Only the rows in sight exist.
/// </para>
/// </summary>
[TemplatePart(PartScroller, typeof(ScrollViewer))]
[TemplatePart(PartHeaderHost, typeof(Decorator))]
[TemplatePart(PartTotalsHost, typeof(Decorator))]
[PseudoClasses(":empty")]
public class RicePivotGrid : TemplatedControl
{
    public const string PartScroller = "PART_Scroller";
    public const string PartHeaderHost = "PART_HeaderHost";
    public const string PartTotalsHost = "PART_TotalsHost";

    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<RicePivotGrid, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<PivotValue?> ValueProperty =
        AvaloniaProperty.Register<RicePivotGrid, PivotValue?>(nameof(Value));

    public static readonly StyledProperty<bool> ShowRowTotalsProperty =
        AvaloniaProperty.Register<RicePivotGrid, bool>(nameof(ShowRowTotals), true);

    public static readonly StyledProperty<bool> ShowColumnTotalsProperty =
        AvaloniaProperty.Register<RicePivotGrid, bool>(nameof(ShowColumnTotals), true);

    public static readonly StyledProperty<bool> ShowHeatProperty =
        AvaloniaProperty.Register<RicePivotGrid, bool>(nameof(ShowHeat));

    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<RicePivotGrid, double>(nameof(RowHeight), 32, validate: h => double.IsFinite(h) && h > 0);

    public static readonly RoutedEvent<PivotCellEventArgs> CellActivatedEvent =
        RoutedEvent.Register<RicePivotGrid, PivotCellEventArgs>(nameof(CellActivated), RoutingStrategies.Bubble);

    private readonly PivotHeader _header;
    private readonly PivotTotals _totals;
    private readonly PivotCanvas _canvas;
    private readonly Dictionary<int, PivotRowView> _views = [];
    private readonly Stack<PivotRowView> _pool = new();
    private readonly HashSet<PivotPath> _closed = [];
    private readonly Dictionary<string, IBrush?> _brushes = [];
    private readonly AvaloniaList<PivotField> _rowFields = [];
    private readonly AvaloniaList<PivotField> _columnFields = [];

    private ScrollViewer? _scroller;
    private INotifyCollectionChanged? _watched;
    private bool _isRefreshPosted;
    private List<PivotGroup> _rows = [];
    private (double Min, double Max)[] _ranges = [];
    private (int Row, int Column) _anchor = (-1, 0);
    private IReadOnlyList<object?>? _sortPath;
    private bool _isSelecting;

    static RicePivotGrid()
    {
        FocusableProperty.OverrideDefaultValue<RicePivotGrid>(true);
        AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<RicePivotGrid>(AutomationControlType.DataGrid);
    }

    public RicePivotGrid()
    {
        _header = new PivotHeader(this);
        _totals = new PivotTotals(this);
        _canvas = new PivotCanvas(this);
        _rowFields.CollectionChanged += (_, _) => FieldsChanged();
        _columnFields.CollectionChanged += (_, _) => FieldsChanged();
        AddHandler(DoubleTappedEvent, OnDoubleTapped);
        GotFocus += (_, _) => Redraw();
        LostFocus += (_, _) => Redraw();
        ActualThemeVariantChanged += (_, _) => ResetBrushes();
        ResourcesChanged += (_, _) => ResetBrushes();
    }

    /// <summary>The items to sum up.</summary>
    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>The fields of the rows from the outer to the inner groups, e.g. employee, project, task; a fixed column for each.</summary>
    public IList<PivotField> RowFields => _rowFields;

    /// <summary>The fields of the columns, e.g. year, month; none: a single column.</summary>
    public IList<PivotField> ColumnFields => _columnFields;

    /// <summary>What the cells show; null: the number of items.</summary>
    public PivotValue? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>A column at the right with the total of each row.</summary>
    public bool ShowRowTotals
    {
        get => GetValue(ShowRowTotalsProperty);
        set => SetValue(ShowRowTotalsProperty, value);
    }

    /// <summary>A row at the bottom with the total of each column.</summary>
    public bool ShowColumnTotals
    {
        get => GetValue(ShowColumnTotalsProperty);
        set => SetValue(ShowColumnTotalsProperty, value);
    }

    /// <summary>Colors the cells by their numbers, each level of rows on its own scale; totals stay plain.</summary>
    public bool ShowHeat
    {
        get => GetValue(ShowHeatProperty);
        set => SetValue(ShowHeatProperty, value);
    }

    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    /// <summary>Double click on a cell, or Enter on the current one: the items behind it, for the details.</summary>
    public event EventHandler<PivotCellEventArgs>? CellActivated
    {
        add => AddHandler(CellActivatedEvent, value);
        remove => RemoveHandler(CellActivatedEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(RicePivotGrid);

    internal PivotModel Model { get; private set; } = new([], [], [], null);

    internal IReadOnlyList<PivotGroup> VisibleRows => _rows;

    internal IEnumerable<PivotRowView> RowViews => _views.Values;

    /// <summary>The cell the keyboard is on; the row is -1 when there is none.</summary>
    internal (int Row, int Column) Active { get; private set; } = (-1, 0);

    internal int? SortColumn { get; private set; }

    internal bool SortDescending { get; private set; }

    internal List<double> FieldWidths { get; } = [];

    internal double FixedWidth { get; private set; }

    internal double ColumnWidth { get; private set; } = 80;

    /// <summary>The columns with numbers, with the one of the totals.</summary>
    internal int ColumnCount => Model.LeafColumns.Count + (ShowRowTotals && _columnFields.Count > 0 && !Model.IsEmpty ? 1 : 0);

    internal bool ShowsTotalRow => ShowColumnTotals && !Model.IsEmpty;

    internal Size ContentSize => new(FixedWidth + ColumnCount * ColumnWidth, _rows.Count * RowHeight);

    internal Vector ScrollOffset => _scroller?.Offset ?? default;

    internal Size SightSize => _scroller?.Viewport ?? default;

    internal (int First, int Last) ColumnsInSight
    {
        get
        {
            var first = (int)(ScrollOffset.X / ColumnWidth);
            return (Math.Max(0, first), Math.Min(ColumnCount - 1, first + (int)Math.Ceiling(Math.Max(0, SightSize.Width - FixedWidth) / ColumnWidth)));
        }
    }

    /// <summary>Counts and sums the items again, e.g. after one of them changed.</summary>
    public void Refresh()
    {
        _isRefreshPosted = false;
        Model = new PivotModel(ItemsSource?.OfType<object>().ToList() ?? [], _rowFields.ToList(), _columnFields.ToList(), Value);
        foreach (var group in PivotModel.Descendants(Model.Rows))
            group.IsExpanded = !_closed.Contains(new PivotPath(group.Path));
        PseudoClasses.Set(":empty", Model.IsEmpty);
        _ranges = Model.Ranges();
        // The column the rows were ordered by may be somewhere else, or gone.
        if (_sortPath is { } path)
        {
            var column = path.Count == 0 ? Model.LeafColumns.Count : Model.LeafColumns.FindIndex(c => c.Path.SequenceEqual(path));
            SortColumn = column >= 0 && column < ColumnCount ? column : null;
        }
        ApplySort();
        MeasureColumns();
        ShowRows();
    }

    /// <summary>Opens all groups.</summary>
    public void ExpandAll()
    {
        EnsureFresh();
        _closed.Clear();
        foreach (var group in PivotModel.Descendants(Model.Rows))
            group.IsExpanded = true;
        ShowRows();
    }

    /// <summary>Closes all groups, so only those of the first field are shown.</summary>
    public void CollapseAll()
    {
        EnsureFresh();
        foreach (var group in PivotModel.Descendants(Model.Rows).Where(g => g.Children.Count > 0))
        {
            group.IsExpanded = false;
            _closed.Add(new PivotPath(group.Path));
        }
        ShowRows();
    }

    /// <summary>
    /// The table as text: every row of the last field with all its fields filled in, without subtotals, with the totals that
    /// are shown. Texts with the separator, quotes or line breaks are quoted; numbers are in the current culture.
    /// </summary>
    public string ToCsv(char separator = ';')
    {
        EnsureFresh();
        return Model.ToCsv(separator, ShowRowTotals, ShowColumnTotals);
    }

    internal double FieldX(int field) => FieldWidths.Take(field).Sum();

    internal double ColumnX(int column) => FixedWidth + column * ColumnWidth - ScrollOffset.X;

    internal PivotGroup ColumnOf(int column) => column < Model.LeafColumns.Count ? Model.LeafColumns[column] : Model.Columns;

    internal double? HeatOf(PivotGroup row, int column)
    {
        if (!ShowHeat || column >= Model.LeafColumns.Count || Model.Get(row, Model.LeafColumns[column]) is not { } value)
            return null;
        var (min, max) = _ranges[row.Level];
        return max > min ? (value - min) / (max - min) : 1;
    }

    internal bool IsSelected(int row, int column) => Active.Row >= 0
        && row >= Math.Min(_anchor.Row, Active.Row) && row <= Math.Max(_anchor.Row, Active.Row)
        && column >= Math.Min(_anchor.Column, Active.Column) && column <= Math.Max(_anchor.Column, Active.Column);

    internal bool IsRowActive(int row) => Active.Row == row;

    internal void Toggle(PivotGroup group)
    {
        if (group.Children.Count == 0)
            return;
        group.IsExpanded = !group.IsExpanded;
        var path = new PivotPath(group.Path);
        if (group.IsExpanded)
            _closed.Remove(path);
        else
            _closed.Add(path);
        var active = Active.Row >= 0 ? _rows[Active.Row] : null;
        ShowRows(active);
    }

    /// <summary>Orders by a column: the greatest first, then the least, then by the names again. Below 0: by the names.</summary>
    internal void SortBy(int column)
    {
        if (column < 0)
            (SortColumn, SortDescending) = (null, SortColumn is null && !SortDescending);
        else if (SortColumn != column)
            (SortColumn, SortDescending) = (column, true);
        else
            (SortColumn, SortDescending) = (SortDescending ? column : null, false);
        _sortPath = SortColumn is { } sorted ? ColumnOf(sorted).Path : null;
        var active = Active.Row >= 0 ? _rows[Active.Row] : null;
        ApplySort();
        ShowRows(active);
    }

    /// <summary>The selected cells, tabs between the columns: what a spreadsheet takes.</summary>
    internal string SelectedText()
    {
        if (Active.Row < 0)
            return "";
        var text = new StringBuilder();
        var (left, right) = (Math.Min(_anchor.Column, Active.Column), Math.Max(_anchor.Column, Active.Column));
        for (var r = Math.Min(_anchor.Row, Active.Row); r <= Math.Max(_anchor.Row, Active.Row); r++)
        {
            if (text.Length > 0 || r > Math.Min(_anchor.Row, Active.Row))
                text.Append("\r\n");
            text.AppendJoin('\t', Enumerable.Range(left, right - left + 1).Select(c => PivotModel.Plain(Model.Get(_rows[r], ColumnOf(c)))));
        }
        return text.ToString();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _scroller?.ScrollChanged -= OnScrollChanged;
        _scroller?.SizeChanged -= OnScrollerSizeChanged;
        _scroller?.Content = null;
        _scroller = e.NameScope.Find<ScrollViewer>(PartScroller);
        _scroller?.Content = _canvas;
        _scroller?.ScrollChanged += OnScrollChanged;
        _scroller?.SizeChanged += OnScrollerSizeChanged;
        Put(PartHeaderHost, _header);
        Put(PartTotalsHost, _totals);
        e.NameScope.Find<TextBlock>("PART_NoData")?.Text = RiceStrings.PivotNoData;
        PostRefresh();

        void Put(string part, Control child)
        {
            if (child.Parent is Decorator old)
                old.Child = null;
            e.NameScope.Find<Decorator>(part)?.Child = child;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(ItemsSource);
        PostRefresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var property = change.Property;
        if (property == ItemsSourceProperty)
        {
            if (this.IsAttachedToVisualTree())
                Watch(ItemsSource);
            PostRefresh();
        }
        else if (property == ValueProperty || property == RowHeightProperty || property == ShowRowTotalsProperty
                 || property == ShowColumnTotalsProperty || property == FontSizeProperty || property == FontFamilyProperty)
            PostRefresh();
        else if (property == ShowHeatProperty || property == ForegroundProperty)
            Redraw();
    }

    private void Watch(IEnumerable? source)
    {
        _watched?.CollectionChanged -= OnCollectionChanged;
        _watched = source as INotifyCollectionChanged;
        _watched?.CollectionChanged += OnCollectionChanged;
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => PostRefresh();

    private void FieldsChanged()
    {
        // Paths of other fields mean nothing to the new ones.
        _closed.Clear();
        (_sortPath, SortColumn, SortDescending) = (null, null, false);
        PostRefresh();
    }

    private void PostRefresh()
    {
        if (_isRefreshPosted)
            return;
        _isRefreshPosted = true;
        Dispatcher.UIThread.Post(EnsureFresh, DispatcherPriority.Loaded);
    }

    private void EnsureFresh()
    {
        if (_isRefreshPosted)
            Refresh();
    }

    private void ApplySort() => Model.SortRows(SortColumn is { } column ? ColumnOf(column) : null, SortDescending);

    // All columns with numbers are as wide as the widest number; the fixed ones as their longest name, within limits.
    private void MeasureColumns()
    {
        double Width(string text, FontWeight weight = FontWeight.Normal) => new FormattedText(text, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface(FontFamily, weight: weight), FontSize, null).WidthIncludingTrailingWhitespace;

        const int sample = 300;
        var columns = Enumerable.Range(0, ColumnCount).Select(ColumnOf).ToList();
        var texts = columns.Select(c => "▼ " + (c.Level >= 0 ? c.Text : Model.ColumnName(c)))
            .Concat(columns.Select(c => Model.Format(Model.Get(Model.Rows, c))))
            .Concat(PivotModel.Descendants(Model.Rows).Take(sample).SelectMany(r => columns.Take(40).Select(c => Model.Format(Model.Get(r, c)))));
        // The longest texts stand for all: measuring thousands would take longer than summing them up.
        ColumnWidth = Math.Ceiling(Math.Clamp(texts.Distinct().OrderByDescending(t => t.Length).Take(12).Select(t => Width(t, FontWeight.SemiBold)).DefaultIfEmpty(0).Max()
                                              + 2 * PivotPart.Padding, 56, 200));
        FieldWidths.Clear();
        for (var i = 0; i < _rowFields.Count; i++)
        {
            var level = i;
            var names = PivotModel.Descendants(Model.Rows).Where(g => g.Level == level).Select(g => g.Text).Distinct()
                .OrderByDescending(t => t.Length).Take(12).Append(_rowFields[i].Header + "  ▼");
            FieldWidths.Add(Math.Ceiling(Math.Clamp(names.Max(n => Width(n, FontWeight.SemiBold)) + 2 * PivotPart.Padding
                                                    + (i < _rowFields.Count - 1 ? PivotRowView.ExpanderWidth : 0), 80, 280)));
        }
        FixedWidth = _rowFields.Count == 0 ? (ShowsTotalRow ? 80 : 0) : FieldWidths.Sum();
    }

    // ---- The rows in sight --------------------------------------------------------------------------------------------

    private void ShowRows(PivotGroup? active = null)
    {
        _rows = Model.VisibleRows();
        // The current cell stays on its row, or goes to the group that was closed over it.
        var row = -1;
        for (var group = active; group is not null && row < 0; group = group.Parent)
            row = _rows.IndexOf(group);
        if (active is null && Active.Row < _rows.Count)
            row = Active.Row;
        Active = (row, Math.Clamp(Active.Column, 0, Math.Max(0, ColumnCount - 1)));
        _anchor = Active;
        _header.InvalidateMeasure();
        _totals.InvalidateMeasure();
        UpdateViews();
        Redraw();
    }

    private void OnScrollerSizeChanged(object? sender, SizeChangedEventArgs e) => OnScrolled();

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e) => OnScrolled();

    private void OnScrolled()
    {
        UpdateViews();
        Redraw();
    }

    private void UpdateViews()
    {
        var first = Math.Max(0, (int)(ScrollOffset.Y / RowHeight));
        var last = Math.Min(_rows.Count - 1, (int)((ScrollOffset.Y + SightSize.Height) / RowHeight));
        foreach (var index in _views.Keys.Where(i => i < first || i > last).ToList())
        {
            _views.Remove(index, out var view);
            view!.IsVisible = false;
            _pool.Push(view);
        }
        for (var i = first; i <= last; i++)
        {
            if (!_views.TryGetValue(i, out var view))
            {
                if (!_pool.TryPop(out view))
                    _canvas.Children.Add(view = new PivotRowView(this));
                view.IsVisible = true;
                _views[i] = view;
            }
            view.Update(_rows[i], i);
        }
        _canvas.InvalidateMeasure();
        _canvas.InvalidateArrange();
    }

    private void Redraw()
    {
        _header.InvalidateVisual();
        _totals.InvalidateVisual();
        foreach (var view in _views.Values)
            view.InvalidateVisual();
    }

    // ---- Pointer ------------------------------------------------------------------------------------------------------

    private (int Row, int Column)? CellAt(Point inCanvas)
    {
        var row = (int)Math.Floor(inCanvas.Y / RowHeight);
        var column = (int)Math.Floor((inCanvas.X - FixedWidth) / ColumnWidth);
        return row >= 0 && row < _rows.Count && column >= 0 && column < ColumnCount && inCanvas.X - ScrollOffset.X >= FixedWidth
            ? (row, column)
            : null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Source is not Visual source)
            return;
        if (source == _header)
        {
            Focus(NavigationMethod.Pointer);
            if (_header.ColumnAt(e.GetPosition(_header)) is { } column)
                SortBy(column);
            e.Handled = true;
        }
        else if (source.FindAncestorOfType<PivotRowView>(includeSelf: true) is { Row: { } row } view)
        {
            Focus(NavigationMethod.Pointer);
            if (view.IsExpander(e.GetPosition(view)))
                Toggle(row);
            else if (CellAt(e.GetPosition(_canvas)) is { } cell)
            {
                Select(cell, extend: e.KeyModifiers.HasFlag(KeyModifiers.Shift), scroll: false);
                // A finger scrolls.
                _isSelecting = e.Pointer.Type != PointerType.Touch;
            }
            else
                Select((view.Index, Active.Column), extend: false, scroll: false);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_isSelecting || CellAt(e.GetPosition(_canvas)) is not { } cell || cell == Active)
            return;
        Select(cell, extend: true, scroll: true);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _isSelecting = false;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _isSelecting = false;
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual source || source.FindAncestorOfType<PivotRowView>(includeSelf: true) is not { Row: { } row } view)
            return;
        if (CellAt(e.GetPosition(_canvas)) is { } cell)
            Activate(cell);
        else if (!view.IsExpander(e.GetPosition(view)))
            Toggle(row);
        e.Handled = true;
    }

    private void Activate((int Row, int Column) cell)
    {
        var (row, column) = (_rows[cell.Row], ColumnOf(cell.Column));
        RaiseEvent(new PivotCellEventArgs(CellActivatedEvent, row.Path, column.Path, Model.Get(row, column), Model.ItemsOf(row, column)));
    }

    // ---- Keyboard -----------------------------------------------------------------------------------------------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _rows.Count == 0)
            return;
        var isCommand = e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta;
        var page = Math.Max(1, (int)(SightSize.Height / RowHeight) - 1);
        var (row, column) = Active;
        switch (e.Key)
        {
            case Key.C when isCommand && row >= 0:
                _ = TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(SelectedText());
                break;
            case Key.A when isCommand && ColumnCount > 0:
                _anchor = (0, 0);
                Active = (_rows.Count - 1, ColumnCount - 1);
                Redraw();
                break;
            case Key.Enter when isCommand && row >= 0:
                SortBy(column);
                break;
            case Key.Enter when row >= 0 && ColumnCount > 0:
                Activate(Active);
                break;
            case Key.Add or Key.OemPlus when row >= 0 && !_rows[row].IsExpanded:
            case Key.Subtract or Key.OemMinus when row >= 0 && _rows[row] is { IsExpanded: true, Children.Count: > 0 }:
            case Key.Space when row >= 0 && _rows[row].Children.Count > 0:
                Toggle(_rows[row]);
                break;
            case Key.Up or Key.Down or Key.Left or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown:
                var next = e.Key switch
                {
                    Key.Up or Key.Down or Key.Left or Key.Right when row < 0 => (0, column),
                    Key.Up => (row - 1, column),
                    Key.Down => (row + 1, column),
                    Key.Left => (row, column - 1),
                    Key.Right => (row, column + 1),
                    Key.PageUp => (row - page, column),
                    Key.PageDown => (row + page, column),
                    Key.Home => isCommand ? (0, 0) : (row, 0),
                    _ => isCommand ? (_rows.Count - 1, ColumnCount - 1) : (row, ColumnCount - 1),
                };
                Select(next, extend: e.KeyModifiers.HasFlag(KeyModifiers.Shift), scroll: true);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void Select((int Row, int Column) cell, bool extend, bool scroll)
    {
        Active = (Math.Clamp(cell.Row, 0, _rows.Count - 1), Math.Clamp(cell.Column, 0, Math.Max(0, ColumnCount - 1)));
        if (!extend || _anchor.Row < 0)
            _anchor = Active;
        if (scroll && _scroller is not null)
        {
            static double Into(double offset, double length, double from, double to) =>
                from < offset ? from : to > offset + length ? to - length : offset;
            _scroller.Offset = new Vector(
                Into(ScrollOffset.X, Math.Max(ColumnWidth, SightSize.Width - FixedWidth), Active.Column * ColumnWidth, (Active.Column + 1) * ColumnWidth),
                Into(ScrollOffset.Y, SightSize.Height, Active.Row * RowHeight, (Active.Row + 1) * RowHeight));
        }
        Redraw();
    }

    // ---- Theme --------------------------------------------------------------------------------------------------------

    private void ResetBrushes()
    {
        _brushes.Clear();
        Redraw();
    }

    internal IBrush? Brush(string key)
    {
        if (_brushes.TryGetValue(key, out var brush))
            return brush;
        return _brushes[key] = this.TryFindResource(key, ActualThemeVariant, out var value) ? value as IBrush : null;
    }
}

/// <summary>A cell of a <see cref="RicePivotGrid"/> and the items in it.</summary>
public class PivotCellEventArgs(RoutedEvent routedEvent, IReadOnlyList<object?> rowPath, IReadOnlyList<object?> columnPath, double? value, IReadOnlyList<object> items)
    : RoutedEventArgs(routedEvent)
{
    /// <summary>The groups of the row from the outer to the inner one; shorter in the row of a group.</summary>
    public IReadOnlyList<object?> RowPath { get; } = rowPath;

    /// <summary>The groups of the column; empty in the column of the totals.</summary>
    public IReadOnlyList<object?> ColumnPath { get; } = columnPath;

    /// <summary>The number of the cell; null when it is empty.</summary>
    public double? Value { get; } = value;

    public IReadOnlyList<object> Items { get; } = items;
}
