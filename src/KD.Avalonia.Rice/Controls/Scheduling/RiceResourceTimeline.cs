using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Metadata;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>
/// A row per person, machine or room (<see cref="ResourcesSource"/>) and the time from left to right: who is away, and when
/// more than one is. The bars are <see cref="RiceTimelineBar"/>s in <see cref="ItemsSource"/>; bars that overlap in a row
/// are below each other. With <see cref="OverlapThreshold"/> the bars of each day are counted below the header and the days
/// with too many marked.
/// <para>
/// Without <see cref="IsReadOnly"/> bars are dragged to other days and rows and resized at their ends. Dragging over empty
/// days selects them (<see cref="RangeSelected"/>). Only the rows in sight exist, so a thousand of them scroll smoothly.
/// </para>
/// </summary>
[TemplatePart(PartScroller, typeof(ScrollViewer))]
[TemplatePart(PartHeaderHost, typeof(Decorator))]
[TemplatePart(PartResourcesHost, typeof(Decorator))]
[TemplatePart(PartColumnResizer, typeof(Thumb))]
[TemplatePart(PartScaleSwitch, typeof(RiceSegmentedControl))]
public class RiceResourceTimeline : TemplatedControl
{
    public const string PartScroller = "PART_Scroller";
    public const string PartHeaderHost = "PART_HeaderHost";
    public const string PartResourcesHost = "PART_ResourcesHost";
    public const string PartColumnResizer = "PART_ColumnResizer";
    public const string PartScaleSwitch = "PART_ScaleSwitch";

    public static readonly StyledProperty<IEnumerable?> ResourcesSourceProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, IEnumerable?>(nameof(ResourcesSource));

    public static readonly StyledProperty<IDataTemplate?> ResourceTemplateProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, IDataTemplate?>(nameof(ResourceTemplate));

    public static readonly StyledProperty<object?> ResourceHeaderProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, object?>(nameof(ResourceHeader));

    public static readonly StyledProperty<double> ResourceColumnWidthProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, double>(nameof(ResourceColumnWidth), 200, defaultBindingMode: BindingMode.TwoWay,
            coerce: (_, value) => double.IsFinite(value) ? Math.Max(MinResourceColumnWidth, value) : 200);

    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<TimelineScale> ScaleProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, TimelineScale>(nameof(Scale), TimelineScale.Month, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<DateTime> DisplayDateProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, DateTime>(nameof(DisplayDate), DateTime.Today, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<DayOfWeek> FirstDayOfWeekProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, DayOfWeek>(nameof(FirstDayOfWeek), CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);

    public static readonly StyledProperty<RiceTimelineBar?> SelectedItemProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, RiceTimelineBar?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, bool>(nameof(IsReadOnly), true);

    public static readonly StyledProperty<bool> CanSelectRangeProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, bool>(nameof(CanSelectRange), true);

    public static readonly StyledProperty<int> OverlapThresholdProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, int>(nameof(OverlapThreshold));

    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, double>(nameof(RowHeight), 40);

    public static readonly StyledProperty<bool> ShowToolbarProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, bool>(nameof(ShowToolbar), true);

    public static readonly StyledProperty<Func<DateTime, SchedulerDayKind>?> DayKindSelectorProperty =
        AvaloniaProperty.Register<RiceResourceTimeline, Func<DateTime, SchedulerDayKind>?>(nameof(DayKindSelector));

    public static readonly DirectProperty<RiceResourceTimeline, string> TitleProperty =
        AvaloniaProperty.RegisterDirect<RiceResourceTimeline, string>(nameof(Title), o => o.Title);

    public static readonly RoutedEvent<TimelineBarChangingEventArgs> ItemChangingEvent =
        RoutedEvent.Register<RiceResourceTimeline, TimelineBarChangingEventArgs>(nameof(ItemChanging), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<TimelineBarEventArgs> ItemChangedEvent =
        RoutedEvent.Register<RiceResourceTimeline, TimelineBarEventArgs>(nameof(ItemChanged), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<TimelineBarEventArgs> ItemActivatedEvent =
        RoutedEvent.Register<RiceResourceTimeline, TimelineBarEventArgs>(nameof(ItemActivated), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<TimelineRangeEventArgs> RangeSelectedEvent =
        RoutedEvent.Register<RiceResourceTimeline, TimelineRangeEventArgs>(nameof(RangeSelected), RoutingStrategies.Bubble);

    private const double MinResourceColumnWidth = 60;
    private const double DragThreshold = 4;
    private const double ResizeGrip = 6;
    private const double AutoScrollEdge = 24;

    private static readonly Cursor ResizeCursor = new(StandardCursorType.SizeWestEast);

    private readonly TimelineHeader _header;
    private readonly TimelineCanvas _canvas;
    private readonly TimelineResourcePanel _resources;
    private readonly Dictionary<RiceTimelineBar, RiceTimelineBarView> _bars = new(ReferenceEqualityComparer.Instance);
    private readonly Stack<RiceTimelineBarView> _barPool = new();
    private readonly Dictionary<object, TimelineRow> _rowsByResource = [];
    private readonly Dictionary<TimelineRow, TimelineResourceCell> _cells = [];
    private readonly Stack<TimelineResourceCell> _cellPool = new();
    private readonly List<INotifyCollectionChanged> _watchedSources = [];
    private readonly HashSet<INotifyPropertyChanged> _watchedBars = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, IBrush?> _brushes = [];
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMinutes(1) };

    private ScrollViewer? _scroller;
    private RiceSegmentedControl? _scaleSwitch;
    private double _height;
    private bool _isRefreshPosted;
    private bool _isStale = true;
    private bool _showsDisplayDate = true;
    private BarDrag? _barDrag;
    private DayDrag? _dayDrag;
    private (object Resource, DateTime Anchor, DateTime Active)? _range;

    private enum DragMode
    {
        Move,
        Start,
        End,
    }

    private sealed class BarDrag(RiceTimelineBar bar, DragMode mode, Point start, double day)
    {
        public RiceTimelineBar Bar { get; } = bar;
        public DragMode Mode { get; } = mode;
        public Point Origin { get; } = start;
        public double Day { get; } = day;
        public bool IsMoving { get; set; }
        public object Resource { get; set; } = bar.Resource!;
        public DateTime Start { get; set; } = bar.Start;
        public DateTime End { get; set; } = bar.ShownEnd;
    }

    private sealed class DayDrag(object resource, DateTime day, Point start)
    {
        public object Resource { get; } = resource;
        public DateTime Anchor { get; } = day;
        public DateTime Active { get; set; } = day;
        public Point Origin { get; } = start;
        public bool IsMoving { get; set; }
    }

    static RiceResourceTimeline()
    {
        FocusableProperty.OverrideDefaultValue<RiceResourceTimeline>(true);
        AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<RiceResourceTimeline>(AutomationControlType.List);
    }

    public RiceResourceTimeline()
    {
        _header = new TimelineHeader(this);
        _canvas = new TimelineCanvas(this);
        _resources = new TimelineResourcePanel(this);
        _clock.Tick += (_, _) => _canvas.Overlay.InvalidateVisual();
        _resources.PointerWheelChanged += (_, e) =>
        {
            if (e.Handled || _scroller is null)
                return;
            _scroller.Offset -= new Vector(0, e.Delta.Y * 50);
            e.Handled = true;
        };
        AddHandler(TappedEvent, OnTapped);
        AddHandler(DoubleTappedEvent, OnDoubleTapped);
        ActualThemeVariantChanged += (_, _) => ResetBrushes();
        ResourcesChanged += (_, _) => ResetBrushes();
        UpdateTitle();
    }

    /// <summary>The rows, from the top down.</summary>
    public IEnumerable? ResourcesSource
    {
        get => GetValue(ResourcesSourceProperty);
        set => SetValue(ResourcesSourceProperty, value);
    }

    /// <summary>What the fixed column at the left shows of a resource.</summary>
    [InheritDataTypeFromItems(nameof(ResourcesSource))]
    public IDataTemplate? ResourceTemplate
    {
        get => GetValue(ResourceTemplateProperty);
        set => SetValue(ResourceTemplateProperty, value);
    }

    /// <summary>The corner over the fixed column, e.g. "Colleagues".</summary>
    public object? ResourceHeader
    {
        get => GetValue(ResourceHeaderProperty);
        set => SetValue(ResourceHeaderProperty, value);
    }

    /// <summary>Width of the fixed column; the user changes it at its right edge. Default 200.</summary>
    public double ResourceColumnWidth
    {
        get => GetValue(ResourceColumnWidthProperty);
        set => SetValue(ResourceColumnWidthProperty, value);
    }

    /// <summary>The <see cref="RiceTimelineBar"/>s.</summary>
    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>How much time is shown. Default a month.</summary>
    public TimelineScale Scale
    {
        get => GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    /// <summary>A day of the week, month, quarter or year shown.</summary>
    public DateTime DisplayDate
    {
        get => GetValue(DisplayDateProperty);
        set => SetValue(DisplayDateProperty, value);
    }

    public DayOfWeek FirstDayOfWeek
    {
        get => GetValue(FirstDayOfWeekProperty);
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    public RiceTimelineBar? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    /// <summary>The bars cannot be dragged. Default true.</summary>
    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>Dragging over empty days (or Shift + arrow keys) selects them. Default true.</summary>
    public bool CanSelectRange
    {
        get => GetValue(CanSelectRangeProperty);
        set => SetValue(CanSelectRangeProperty, value);
    }

    /// <summary>Counts the bars of each day and marks the days with at least this many; 0 (default): off.</summary>
    public int OverlapThreshold
    {
        get => GetValue(OverlapThresholdProperty);
        set => SetValue(OverlapThresholdProperty, value);
    }

    /// <summary>Least height of a row; one with bars below each other is higher. Default 40.</summary>
    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    /// <summary>The title with the buttons and the switch of the scale over the timeline. Default true.</summary>
    public bool ShowToolbar
    {
        get => GetValue(ShowToolbarProperty);
        set => SetValue(ShowToolbarProperty, value);
    }

    /// <summary>
    /// Tells working days, days off and holidays apart; null: Saturday and Sunday are off. Set it to a new delegate when
    /// the holidays change.
    /// </summary>
    public Func<DateTime, SchedulerDayKind>? DayKindSelector
    {
        get => GetValue(DayKindSelectorProperty);
        set => SetValue(DayKindSelectorProperty, value);
    }

    /// <summary>"Oct 26 – Nov 1, 2026", "October 2026", "Q4 2026" or "2026".</summary>
    public string Title
    {
        get => field;
        private set => SetAndRaise(TitleProperty, ref field, value);
    } = "";

    /// <summary>A bar is about to get another resource or time; set <see cref="TimelineBarChangingEventArgs.Cancel"/> to keep it.</summary>
    public event EventHandler<TimelineBarChangingEventArgs>? ItemChanging
    {
        add => AddHandler(ItemChangingEvent, value);
        remove => RemoveHandler(ItemChangingEvent, value);
    }

    /// <summary>The user moved or resized a bar; it has its new values already.</summary>
    public event EventHandler<TimelineBarEventArgs>? ItemChanged
    {
        add => AddHandler(ItemChangedEvent, value);
        remove => RemoveHandler(ItemChangedEvent, value);
    }

    /// <summary>Double click on a bar, or Enter on the selected one.</summary>
    public event EventHandler<TimelineBarEventArgs>? ItemActivated
    {
        add => AddHandler(ItemActivatedEvent, value);
        remove => RemoveHandler(ItemActivatedEvent, value);
    }

    /// <summary>Days of a resource were selected: the mouse button was released, or Enter pressed on days selected with the keyboard.</summary>
    public event EventHandler<TimelineRangeEventArgs>? RangeSelected
    {
        add => AddHandler(RangeSelectedEvent, value);
        remove => RemoveHandler(RangeSelectedEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceResourceTimeline);

    internal (DateTime Start, int Days) VisibleRange => TimelineLayout.VisibleRange(Scale, DisplayDate, FirstDayOfWeek);

    internal List<TimelineRow> Rows { get; private set; } = [];

    internal int[] Counts { get; private set; } = [];

    internal double DayWidth { get; private set; }

    internal Size ContentSize => new(DayWidth * VisibleRange.Days, _height);

    internal Vector ScrollOffset => _scroller?.Offset ?? default;

    internal Size SightSize => _scroller?.Viewport ?? default;

    internal IEnumerable<RiceTimelineBarView> BarViews => _bars.Values;

    internal IEnumerable<TimelineResourceCell> ResourceCells => _cells.Values;

    /// <summary>The selected days, or where a dragged bar would go.</summary>
    internal (TimelineRow Row, DateTime From, DateTime To, string? Label)? Marked
    {
        get
        {
            if (_barDrag is { IsMoving: true } bar)
                return RowOf(bar.Resource) is { } target ? (target, bar.Start, bar.End, RiceTimelineBarView.Describe(bar.Start, bar.End)) : null;
            if (_range is not var (resource, anchor, active) || RowOf(resource) is not { } row)
                return null;
            var days = SchedulerLayout.DayRange(anchor, active);
            return (row, days.Start, days.End, _dayDrag is { IsMoving: true } ? RiceTimelineBarView.Describe(days.Start, days.End) : null);
        }
    }

    internal static string QuarterName(DateTime date) => string.Format(RiceStrings.TimelineQuarterName, (date.Month - 1) / 3 + 1, date.Year);

    internal SchedulerDayKind KindOf(DateTime day) => DayKindSelector?.Invoke(day)
        ?? (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? SchedulerDayKind.DayOff : SchedulerDayKind.Normal);

    internal Rect PlaceOf(TimelinePlacement placement)
    {
        var row = RowOf(placement.Bar.Resource);
        var lanes = row is null ? 0 : row.Lanes * (TimelineLayout.LaneHeight + TimelineLayout.LaneGap) - TimelineLayout.LaneGap;
        // In the middle of a row that is higher than its lanes.
        var top = (row?.Top ?? 0) + ((row?.Height ?? 0) - lanes) / 2 + placement.Lane * (TimelineLayout.LaneHeight + TimelineLayout.LaneGap);
        var (from, to) = (placement.From * DayWidth, placement.To * DayWidth);
        // A pixel of air between bars that follow each other, and never too narrow to see.
        return new Rect(from + 1, top, Math.Max(3, to - from - 2), TimelineLayout.LaneHeight);
    }

    /// <summary>Shows the next week, month, quarter or year.</summary>
    public void Next() => DisplayDate = TimelineLayout.Step(Scale, DisplayDate, 1);

    /// <summary>Shows the previous week, month, quarter or year.</summary>
    public void Previous() => DisplayDate = TimelineLayout.Step(Scale, DisplayDate, -1);

    public void GoToToday()
    {
        DisplayDate = DateTime.Today;
        _showsDisplayDate = true;
        PostRefresh();
    }

    internal void Activate(RiceTimelineBar bar) => RaiseEvent(new TimelineBarEventArgs(ItemActivatedEvent, bar));

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _scroller?.ScrollChanged -= OnScrollChanged;
        _scroller?.SizeChanged -= OnScrollerSizeChanged;
        _scroller?.Content = null;
        _scaleSwitch?.SelectionChanged -= OnScaleSwitchChanged;

        _scroller = e.NameScope.Find<ScrollViewer>(PartScroller);
        _scroller?.Content = _canvas;
        _scroller?.ScrollChanged += OnScrollChanged;
        _scroller?.SizeChanged += OnScrollerSizeChanged;
        Put(PartHeaderHost, _header);
        Put(PartResourcesHost, _resources);
        _scaleSwitch = e.NameScope.Find<RiceSegmentedControl>(PartScaleSwitch);
        if (_scaleSwitch is not null)
        {
            _scaleSwitch.ItemsSource = new[] { RiceStrings.SchedulerWeek, RiceStrings.SchedulerMonth, RiceStrings.TimelineQuarter, RiceStrings.SchedulerYear };
            _scaleSwitch.SelectedIndex = (int)Scale;
            _scaleSwitch.SelectionChanged += OnScaleSwitchChanged;
        }
        Wire("PART_PreviousButton", Previous, RiceStrings.SchedulerPrevious);
        Wire("PART_NextButton", Next, RiceStrings.SchedulerNext);
        Wire("PART_TodayButton", GoToToday, RiceStrings.SchedulerToday, isText: true);
        if (e.NameScope.Find<Thumb>(PartColumnResizer) is { } resizer)
        {
            resizer.DragDelta += (_, d) => ResizeColumn(d.Vector.X);
            resizer.KeyDown += (_, k) =>
            {
                if (k.Key is not (Key.Left or Key.Right))
                    return;
                ResizeColumn(k.Key == Key.Left ? -10 : 10);
                k.Handled = true;
            };
        }
        _isStale = true;
        PostRefresh();

        void Put(string part, Control child)
        {
            if (child.Parent is Decorator old)
                old.Child = null;
            e.NameScope.Find<Decorator>(part)?.Child = child;
        }

        void Wire(string part, Action action, string text, bool isText = false)
        {
            if (e.NameScope.Find<Button>(part) is not { } button)
                return;
            button.Click += (_, _) => action();
            if (isText)
                button.Content = text;
            else
            {
                ToolTip.SetTip(button, text);
                AutomationProperties.SetName(button, text);
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _clock.Start();
        _isStale = true;
        PostRefresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _clock.Stop();
        Unwatch();
        EndDrag();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var property = change.Property;
        if (property == ResourcesSourceProperty || property == ItemsSourceProperty)
        {
            _isStale = true;
            PostRefresh();
        }
        else if (property == ScaleProperty || property == DisplayDateProperty || property == FirstDayOfWeekProperty)
        {
            _scaleSwitch?.SelectedIndex = (int)Scale;
            _showsDisplayDate |= property != FirstDayOfWeekProperty;
            UpdateTitle();
            PostRefresh();
        }
        else if (property == RowHeightProperty)
            PostRefresh();
        else if (property == OverlapThresholdProperty || property == DayKindSelectorProperty)
        {
            _header.InvalidateMeasure();
            Redraw();
        }
        else if (property == SelectedItemProperty)
            UpdateViews();
        else if (property == ResourceTemplateProperty)
            foreach (var cell in _cells.Values.Concat(_cellPool))
                cell.ContentTemplate = ResourceTemplate;
        else if (property == ForegroundProperty || property == FontFamilyProperty)
            Redraw();
    }

    private void ResizeColumn(double by) =>
        SetCurrentValue(ResourceColumnWidthProperty, Math.Min(ResourceColumnWidth + by, Math.Max(MinResourceColumnWidth, Bounds.Width - 120)));

    private void OnScaleSwitchChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_scaleSwitch is { SelectedIndex: >= 0 and <= (int)TimelineScale.Year and var index })
            SetCurrentValue(ScaleProperty, (TimelineScale)index);
    }

    private void UpdateTitle()
    {
        var (start, days) = VisibleRange;
        Title = Scale switch
        {
            TimelineScale.Week => RiceScheduler.TitleFor(SchedulerViewMode.Week, DisplayDate, start, days),
            TimelineScale.Month => RiceScheduler.TitleFor(SchedulerViewMode.Month, DisplayDate, start, days),
            TimelineScale.Quarter => QuarterName(start),
            _ => start.Year.ToString(CultureInfo.CurrentCulture),
        };
    }

    // ---- Data ---------------------------------------------------------------------------------------------------------

    private void Unwatch()
    {
        foreach (var source in _watchedSources)
            source.CollectionChanged -= OnSourceChanged;
        _watchedSources.Clear();
        foreach (var bar in _watchedBars)
            bar.PropertyChanged -= OnBarChanged;
        _watchedBars.Clear();
    }

    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _isStale = true;
        PostRefresh();
    }

    private void OnBarChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Another place needs the rows again, another title or color only the bar.
        if (e.PropertyName is nameof(RiceTimelineBar.Resource) or nameof(RiceTimelineBar.Start) or nameof(RiceTimelineBar.End) or null or "")
        {
            _isStale = true;
            PostRefresh();
        }
        else
            UpdateViews();
    }

    private void PostRefresh()
    {
        if (_isRefreshPosted)
            return;
        _isRefreshPosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _isRefreshPosted = false;
            Refresh();
        }, DispatcherPriority.Loaded);
    }

    private void Refresh()
    {
        if (TopLevel.GetTopLevel(this) is null || _scroller is null)
            return;
        if (_isStale)
        {
            _isStale = false;
            Unwatch();
            foreach (var source in new object?[] { ResourcesSource, ItemsSource }.OfType<INotifyCollectionChanged>())
            {
                _watchedSources.Add(source);
                source.CollectionChanged += OnSourceChanged;
            }
            var bars = ItemsSource?.OfType<RiceTimelineBar>().ToList() ?? [];
            foreach (var bar in bars)
                if (_watchedBars.Add(bar))
                    bar.PropertyChanged += OnBarChanged;
            Rows = TimelineLayout.Rows(ResourcesSource?.OfType<object>() ?? [], bars);
            _rowsByResource.Clear();
            foreach (var row in Rows)
                _rowsByResource.TryAdd(row.Resource, row);
            if (_barDrag is { } drag && !_watchedBars.Contains(drag.Bar))
                EndDrag();
        }
        var (start, days) = VisibleRange;
        _height = TimelineLayout.Place(Rows, start, days, RowHeight);
        Counts = TimelineLayout.Counts(Rows, days);
        UpdateDayWidth();
        if (_showsDisplayDate)
        {
            _showsDisplayDate = false;
            _canvas.UpdateLayout();
            // A day near the left edge, with some of what was before it.
            _scroller.Offset = _scroller.Offset.WithX(Math.Max(0, (DisplayDate.Date - start).Days * DayWidth - _scroller.Viewport.Width / 3));
        }
        UpdateViews();
        Redraw();
    }

    private void UpdateDayWidth()
    {
        var width = Math.Max(TimelineLayout.MinDayWidth(Scale), (_scroller?.Viewport.Width ?? 0) / VisibleRange.Days);
        DayWidth = width;
        _canvas.InvalidateMeasure();
    }

    private TimelineRow? RowOf(object? resource) => resource is null ? null : _rowsByResource.GetValueOrDefault(resource);

    // ---- The rows in sight --------------------------------------------------------------------------------------------

    private void OnScrollerSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateDayWidth();
        UpdateViews();
        Redraw();
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.ViewportDelta.X != 0)
            UpdateDayWidth();
        UpdateViews();
        Redraw();
    }

    private void Redraw()
    {
        _header.InvalidateVisual();
        _canvas.Backdrop.InvalidateVisual();
        _canvas.Overlay.InvalidateVisual();
    }

    private void UpdateViews()
    {
        if (_scroller is null || DayWidth <= 0)
            return;
        var sight = new Rect((Point)ScrollOffset, SightSize);
        var (first, last) = TimelineLayout.RowsBetween(Rows, sight.Top, sight.Bottom);

        var oldBars = new HashSet<RiceTimelineBar>(_bars.Keys, ReferenceEqualityComparer.Instance);
        var oldCells = new HashSet<TimelineRow>(_cells.Keys);
        for (var i = first; i <= last; i++)
        {
            var row = Rows[i];
            oldCells.Remove(row);
            if (!_cells.TryGetValue(row, out var cell))
            {
                if (!_cellPool.TryPop(out cell))
                    _resources.Children.Add(cell = new TimelineResourceCell { ContentTemplate = ResourceTemplate });
                cell.IsVisible = true;
                _cells[row] = cell;
            }
            cell.Update(row, i % 2 == 1);
            foreach (var placement in row.Placements)
            {
                if (placement.To * DayWidth < sight.Left || placement.From * DayWidth > sight.Right)
                    continue;
                oldBars.Remove(placement.Bar);
                if (!_bars.TryGetValue(placement.Bar, out var view))
                {
                    if (!_barPool.TryPop(out view))
                        _canvas.Children.Add(view = new RiceTimelineBarView { Timeline = this });
                    view.IsVisible = true;
                    _bars[placement.Bar] = view;
                }
                view.Update(placement, placement.Bar == SelectedItem, _barDrag is { IsMoving: true } drag && drag.Bar == placement.Bar);
            }
        }
        foreach (var bar in oldBars)
        {
            _bars.Remove(bar, out var view);
            view!.IsVisible = false;
            _barPool.Push(view);
        }
        foreach (var row in oldCells)
        {
            _cells.Remove(row, out var cell);
            cell!.IsVisible = false;
            _cellPool.Push(cell);
        }
        _canvas.InvalidateMeasure();
        _canvas.InvalidateArrange();
        _resources.InvalidateMeasure();
        _resources.InvalidateArrange();
    }

    // ---- Pointer ------------------------------------------------------------------------------------------------------

    private (TimelineRow Row, double Day)? HitTest(Point inCanvas)
    {
        var row = TimelineLayout.RowAt(Rows, inCanvas.Y);
        var day = inCanvas.X / DayWidth;
        return row < 0 || day < 0 || day >= VisibleRange.Days ? null : (Rows[row], day);
    }

    private DragMode ModeAt(RiceTimelineBarView view, double x)
    {
        var grip = Math.Min(ResizeGrip, view.Bounds.Width / 4);
        return x < grip && view.Placement is { ContinuesBefore: false } ? DragMode.Start
            : x > view.Bounds.Width - grip && view.Placement is { ContinuesAfter: false } ? DragMode.End
            : DragMode.Move;
    }

    private bool CanChange(RiceTimelineBar bar) => !IsReadOnly && !bar.IsReadOnly;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_scroller is null || e.Source is not Visual source || !_canvas.IsVisualAncestorOf(source) && source != _canvas
            || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        Focus(NavigationMethod.Pointer);
        var at = e.GetPosition(_canvas);
        if (source.FindAncestorOfType<RiceTimelineBarView>(includeSelf: true) is { Bar: { } bar } view)
        {
            ClearRange();
            SelectedItem = bar;
            // A finger scrolls.
            if (CanChange(bar) && e.Pointer.Type != PointerType.Touch)
                _barDrag = new BarDrag(bar, ModeAt(view, e.GetPosition(view).X), at, at.X / DayWidth);
            e.Handled = true;
            return;
        }
        SelectedItem = null;
        ClearRange();
        if (!CanSelectRange || e.Pointer.Type == PointerType.Touch || HitTest(at) is not var (row, day))
            return;
        var date = VisibleRange.Start.AddDays((int)day);
        _dayDrag = new DayDrag(row.Resource, date, at);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var at = e.GetPosition(_canvas);
        if (_barDrag is { } bar)
        {
            if (!bar.IsMoving && Math.Abs(at.X - bar.Origin.X) < DragThreshold && Math.Abs(at.Y - bar.Origin.Y) < DragThreshold)
                return;
            // Captured only now: a captured pointer makes no double click.
            if (!bar.IsMoving)
                e.Pointer.Capture(this);
            bar.IsMoving = true;
            DragBar(bar, at);
            AutoScroll(e);
            UpdateViews();
            _canvas.Overlay.InvalidateVisual();
            e.Handled = true;
        }
        else if (_dayDrag is { } days)
        {
            if (!days.IsMoving && Math.Abs(at.X - days.Origin.X) < DragThreshold)
                return;
            if (!days.IsMoving)
                e.Pointer.Capture(this);
            days.IsMoving = true;
            days.Active = VisibleRange.Start.AddDays(Math.Clamp((int)Math.Floor(at.X / DayWidth), 0, VisibleRange.Days - 1));
            _range = (days.Resource, days.Anchor, days.Active);
            AutoScroll(e);
            _canvas.Overlay.InvalidateVisual();
            e.Handled = true;
        }
        else if (e.Source is Visual source && source.FindAncestorOfType<RiceTimelineBarView>(includeSelf: true) is { Bar: { } over } view)
            view.Cursor = CanChange(over) && ModeAt(view, e.GetPosition(view).X) != DragMode.Move ? ResizeCursor : null;
    }

    // Whole days: a bar keeps its times.
    private void DragBar(BarDrag drag, Point at)
    {
        var bar = drag.Bar;
        var by = (int)Math.Round(at.X / DayWidth - drag.Day);
        if (drag.Mode == DragMode.Move)
        {
            (drag.Start, drag.End) = (bar.Start.AddDays(by), bar.ShownEnd.AddDays(by));
            if (TimelineLayout.RowAt(Rows, at.Y) is >= 0 and var row)
                drag.Resource = Rows[row].Resource;
        }
        else if (drag.Mode == DragMode.Start)
            drag.Start = WithStart(bar, by);
        else
            drag.End = WithEnd(bar, by);
    }

    private static DateTime WithStart(RiceTimelineBar bar, int by)
    {
        var start = bar.Start.AddDays(by);
        return start < bar.ShownEnd ? start : bar.Start.AddDays(Math.Ceiling((bar.ShownEnd - bar.Start).TotalDays) - 1);
    }

    private static DateTime WithEnd(RiceTimelineBar bar, int by)
    {
        var end = bar.ShownEnd.AddDays(by);
        return end > bar.Start ? end : bar.ShownEnd.AddDays(1 - Math.Ceiling((bar.ShownEnd - bar.Start).TotalDays));
    }

    private void AutoScroll(PointerEventArgs e)
    {
        if (_scroller is null)
            return;
        var at = e.GetPosition(_scroller);
        static double By(double at, double length) => at < AutoScrollEdge ? -16 : at > length - AutoScrollEdge ? 16 : 0;
        _scroller.Offset += new Vector(By(at.X, _scroller.Bounds.Width), _barDrag is null ? 0 : By(at.Y, _scroller.Bounds.Height));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var (bar, days) = (_barDrag, _dayDrag);
        if (bar is null && days is null)
            return;
        (_barDrag, _dayDrag) = (null, null);
        if (bar?.IsMoving == true || days?.IsMoving == true)
            e.Pointer.Capture(null);
        if (bar is { IsMoving: true })
            Change(bar.Bar, bar.Resource, bar.Start, bar.End);
        else if (days is not null)
            SelectRange(days.Resource, days.Anchor, days.Active, raise: true);
        UpdateViews();
        Redraw();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag();
    }

    private void EndDrag()
    {
        if (_barDrag is null && _dayDrag is null)
            return;
        if (_dayDrag is not null)
            _range = null;
        (_barDrag, _dayDrag) = (null, null);
        UpdateViews();
        Redraw();
    }

    private void Change(RiceTimelineBar bar, object? resource, DateTime start, DateTime end)
    {
        if (resource is null || Equals(resource, bar.Resource) && start == bar.Start && end == bar.ShownEnd)
            return;
        var changing = new TimelineBarChangingEventArgs(ItemChangingEvent, bar, resource, start, end);
        RaiseEvent(changing);
        if (changing.Cancel)
            return;
        (bar.Resource, bar.Start, bar.End) = (resource, start, end);
        RaiseEvent(new TimelineBarEventArgs(ItemChangedEvent, bar));
    }

    private void ClearRange()
    {
        _range = null;
        _canvas.Overlay.InvalidateVisual();
    }

    private void SelectRange(object resource, DateTime anchor, DateTime active, bool raise)
    {
        _range = (resource, anchor, active);
        _canvas.Overlay.InvalidateVisual();
        if (!raise)
            return;
        var days = SchedulerLayout.DayRange(anchor, active);
        RaiseEvent(new TimelineRangeEventArgs(RangeSelectedEvent, resource, days.Start, days.End));
    }

    // With a finger a day is selected by tapping it: dragging scrolls.
    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch || !CanSelectRange || e.Source is not Visual source
            || source != _canvas || HitTest(e.GetPosition(_canvas)) is not var (row, day))
            return;
        var date = VisibleRange.Start.AddDays((int)day);
        SelectRange(row.Resource, date, date, raise: true);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual source || source.FindAncestorOfType<RiceTimelineBarView>(includeSelf: true)?.Bar is not { } bar)
            return;
        Activate(bar);
        e.Handled = true;
    }

    // ---- Keyboard -----------------------------------------------------------------------------------------------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // Keys of the buttons, the switch and the column edge are theirs.
        if (e.Handled || e.Source != this)
            return;
        var isArrow = e.Key is Key.Left or Key.Right or Key.Up or Key.Down;
        switch (e.Key)
        {
            case Key.Escape when _barDrag is not null || _dayDrag is not null:
                EndDrag();
                break;
            case Key.Escape when _range is not null:
                ClearRange();
                break;
            case Key.PageDown:
                Next();
                break;
            case Key.PageUp:
                Previous();
                break;
            case Key.Home:
                GoToToday();
                break;
            case Key.Enter when SelectedItem is { } selected:
                Activate(selected);
                break;
            case Key.Enter when _range is var (resource, anchor, active):
                SelectRange(resource, anchor, active, raise: true);
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down when e.KeyModifiers.HasFlag(KeyModifiers.Control):
                if (SelectedItem is not { } bar || !CanChange(bar))
                    return;
                ChangeWithKey(bar, e.Key, resize: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down when e.KeyModifiers == KeyModifiers.Shift && CanSelectRange:
                ExtendRange(e.Key);
                break;
            default:
                if (!isArrow || e.KeyModifiers != KeyModifiers.None)
                    return;
                MoveSelection(e.Key);
                break;
        }
        e.Handled = true;
    }

    // Ctrl + arrow moves a bar by a day or to the next row, with Shift too it moves its end.
    private void ChangeWithKey(RiceTimelineBar bar, Key key, bool resize)
    {
        var by = key == Key.Right ? 1 : -1;
        if (key is Key.Up or Key.Down)
        {
            var row = RowOf(bar.Resource) is { } current ? Rows.IndexOf(current) + (key == Key.Down ? 1 : -1) : -1;
            if (!resize && row >= 0 && row < Rows.Count)
                Change(bar, Rows[row].Resource, bar.Start, bar.ShownEnd);
        }
        else if (resize)
            Change(bar, bar.Resource, bar.Start, WithEnd(bar, by));
        else
            Change(bar, bar.Resource, bar.Start.AddDays(by), bar.ShownEnd.AddDays(by));
        Refresh();
        ScrollTo(bar);
    }

    private void ExtendRange(Key key)
    {
        if (Rows.Count == 0)
            return;
        var (start, days) = VisibleRange;
        var first = SelectedItem is { } bar ? bar.Start.Date : DisplayDate.Date;
        var (resource, anchor, active) = _range ?? (SelectedItem?.Resource ?? Rows[0].Resource, first, first);
        if (_range is not null)
        {
            active = key switch { Key.Left => active.AddDays(-1), Key.Right => active.AddDays(1), _ => active };
            if (key is Key.Up or Key.Down && RowOf(resource) is { } row)
                resource = Rows[Math.Clamp(Rows.IndexOf(row) + (key == Key.Down ? 1 : -1), 0, Rows.Count - 1)].Resource;
        }
        SelectedItem = null;
        SelectRange(resource, anchor, active, raise: false);
        if (active < start || active >= start.AddDays(days))
        {
            DisplayDate = active;
            return;
        }
        if (RowOf(resource) is { } shown)
            ScrollTo(shown, (active - start).Days, (active - start).Days + 1);
    }

    // Left and right through the bars of a row, whatever their time; up and down to the one in the next row that is nearest in time.
    private void MoveSelection(Key key)
    {
        ClearRange();
        Refresh();
        if (SelectedItem is not { } bar || RowOf(bar.Resource) is not { } row)
        {
            SelectedItem = Rows.SelectMany(r => r.Placements).FirstOrDefault()?.Bar;
            if (SelectedItem is { } first)
                ScrollTo(first);
            return;
        }
        RiceTimelineBar? next = null;
        if (key is Key.Left or Key.Right)
        {
            var index = row.Bars.IndexOf(bar) + (key == Key.Right ? 1 : -1);
            if (index >= 0 && index < row.Bars.Count)
                next = row.Bars[index];
        }
        else
        {
            var step = key == Key.Down ? 1 : -1;
            for (var i = Rows.IndexOf(row) + step; i >= 0 && i < Rows.Count && next is null; i += step)
                next = Rows[i].Placements.MinBy(p => Math.Abs((p.Bar.Start - bar.Start).TotalDays))?.Bar;
        }
        if (next is null)
            return;
        SelectedItem = next;
        var (start, days) = VisibleRange;
        if (next.Start >= start.AddDays(days) || next.ShownEnd <= start)
        {
            DisplayDate = next.Start.Date;
            Refresh();
        }
        ScrollTo(next);
    }

    private void ScrollTo(RiceTimelineBar bar)
    {
        if (RowOf(bar.Resource) is { } row && row.Placements.Find(p => p.Bar == bar) is { } placement)
            ScrollTo(row, placement.From, placement.To);
    }

    private void ScrollTo(TimelineRow row, double from, double to)
    {
        if (_scroller is null)
            return;
        _canvas.UpdateLayout();
        static double Into(double offset, double length, double from, double to) =>
            from < offset || to - from > length ? from : to > offset + length ? to - length : offset;
        _scroller.Offset = new Vector(
            Into(_scroller.Offset.X, _scroller.Viewport.Width, from * DayWidth, to * DayWidth),
            Into(_scroller.Offset.Y, _scroller.Viewport.Height, row.Top, row.Bottom));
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

public class TimelineBarEventArgs(RoutedEvent routedEvent, RiceTimelineBar item) : RoutedEventArgs(routedEvent)
{
    public RiceTimelineBar Item { get; } = item;
}

public class TimelineBarChangingEventArgs(RoutedEvent routedEvent, RiceTimelineBar item, object newResource, DateTime newStart, DateTime newEnd)
    : TimelineBarEventArgs(routedEvent, item)
{
    public object NewResource { get; } = newResource;

    public DateTime NewStart { get; } = newStart;

    public DateTime NewEnd { get; } = newEnd;

    /// <summary>Keeps the bar as it is; <see cref="RiceResourceTimeline.ItemChanged"/> is not raised.</summary>
    public bool Cancel { get; set; }
}

/// <summary>Days selected in the row of a resource.</summary>
public class TimelineRangeEventArgs(RoutedEvent routedEvent, object resource, DateTime start, DateTime end) : RoutedEventArgs(routedEvent)
{
    public object Resource { get; } = resource;

    /// <summary>Midnight of the first day.</summary>
    public DateTime Start { get; } = start;

    /// <summary>The midnight after the last day.</summary>
    public DateTime End { get; } = end;
}
