using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>
/// Calendar of events with a month, a week and a day view, like the calendar of a mail client, and a year view of small
/// months (<see cref="AvailableViews"/>). The events
/// (<see cref="RiceCalendarEvent"/>s in <see cref="ItemsSource"/>) are bars over the days in the month view and in the
/// all day strip, and blocks in the hours of the week and day views, where overlapping events stand side by side.
/// Events are moved by dragging (to another day, or another time in steps of <see cref="SnapMinutes"/>) and resized at
/// their bottom edge; a double click on an empty slot asks for a new event (<see cref="CreateEventRequested"/>).
/// With <see cref="CanSelectRange"/> dragging over empty days or hours selects them (<see cref="RangeSelected"/>).
/// </summary>
public class RiceScheduler : TemplatedControl
{
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<RiceScheduler, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<DateTime> DisplayDateProperty =
        AvaloniaProperty.Register<RiceScheduler, DateTime>(nameof(DisplayDate), DateTime.Today,
            defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<SchedulerViewMode> ViewModeProperty =
        AvaloniaProperty.Register<RiceScheduler, SchedulerViewMode>(nameof(ViewMode),
            defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<DayOfWeek> FirstDayOfWeekProperty =
        AvaloniaProperty.Register<RiceScheduler, DayOfWeek>(nameof(FirstDayOfWeek), CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);

    public static readonly StyledProperty<RiceCalendarEvent?> SelectedEventProperty =
        AvaloniaProperty.Register<RiceScheduler, RiceCalendarEvent?>(nameof(SelectedEvent),
            defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<double> HourHeightProperty =
        AvaloniaProperty.Register<RiceScheduler, double>(nameof(HourHeight), 48, coerce: (_, value) => Math.Clamp(value, 20, 200));

    public static readonly StyledProperty<int> SnapMinutesProperty =
        AvaloniaProperty.Register<RiceScheduler, int>(nameof(SnapMinutes), 15, coerce: (_, value) => Math.Clamp(value, 1, 60));

    public static readonly StyledProperty<int> DayStartHourProperty =
        AvaloniaProperty.Register<RiceScheduler, int>(nameof(DayStartHour), 7, coerce: (_, value) => Math.Clamp(value, 0, 23));

    public static readonly StyledProperty<int> WorkdayStartHourProperty =
        AvaloniaProperty.Register<RiceScheduler, int>(nameof(WorkdayStartHour), 8, coerce: (_, value) => Math.Clamp(value, 0, 24));

    public static readonly StyledProperty<int> WorkdayEndHourProperty =
        AvaloniaProperty.Register<RiceScheduler, int>(nameof(WorkdayEndHour), 18, coerce: (_, value) => Math.Clamp(value, 0, 24));

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<RiceScheduler, bool>(nameof(IsReadOnly));

    public static readonly StyledProperty<SchedulerViews> AvailableViewsProperty =
        AvaloniaProperty.Register<RiceScheduler, SchedulerViews>(nameof(AvailableViews),
            SchedulerViews.Month | SchedulerViews.Week | SchedulerViews.Day);

    public static readonly StyledProperty<bool> CanSelectRangeProperty =
        AvaloniaProperty.Register<RiceScheduler, bool>(nameof(CanSelectRange));

    public static readonly StyledProperty<SchedulerRange?> SelectedRangeProperty =
        AvaloniaProperty.Register<RiceScheduler, SchedulerRange?>(nameof(SelectedRange),
            defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<Func<DateTime, SchedulerDayKind>?> DayKindSelectorProperty =
        AvaloniaProperty.Register<RiceScheduler, Func<DateTime, SchedulerDayKind>?>(nameof(DayKindSelector));

    public static readonly DirectProperty<RiceScheduler, string> TitleProperty =
        AvaloniaProperty.RegisterDirect<RiceScheduler, string>(nameof(Title), o => o.Title);

    public static readonly RoutedEvent<RiceCalendarEventEventArgs> EventActivatedEvent =
        RoutedEvent.Register<RiceScheduler, RiceCalendarEventEventArgs>(nameof(EventActivated), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceCalendarEventChangingEventArgs> EventChangingEvent =
        RoutedEvent.Register<RiceScheduler, RiceCalendarEventChangingEventArgs>(nameof(EventChanging), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceCalendarEventEventArgs> EventChangedEvent =
        RoutedEvent.Register<RiceScheduler, RiceCalendarEventEventArgs>(nameof(EventChanged), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceCalendarCreateEventArgs> CreateEventRequestedEvent =
        RoutedEvent.Register<RiceScheduler, RiceCalendarCreateEventArgs>(nameof(CreateEventRequested), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<SchedulerRangeEventArgs> RangeSelectedEvent =
        RoutedEvent.Register<RiceScheduler, SchedulerRangeEventArgs>(nameof(RangeSelected), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<SchedulerDayEventArgs> DayActivatedEvent =
        RoutedEvent.Register<RiceScheduler, SchedulerDayEventArgs>(nameof(DayActivated), RoutingStrategies.Bubble);

    private const double DragThreshold = 4;
    private const double ResizeGrip = 6;
    private const double MonthHeaderHeight = 28;

    private readonly Dictionary<string, IBrush?> _brushes = [];
    private readonly List<RiceSchedulerEventChip> _chips = [];
    private readonly List<RiceSchedulerDayCell> _cells = [];
    private readonly List<SchedulerMiniMonth> _months = [];
    private ScrollViewer? _yearScroller;
    private Vector _yearScrollOffset;
    private bool _showMonth = true;
    private readonly Dictionary<(string, double, FontWeight, IBrush?, FontFamily), FormattedText> _texts = [];
    private readonly List<SchedulerViewMode> _switchModes = [];
    private readonly HashSet<RiceCalendarEvent> _watched = [];
    private INotifyCollectionChanged? _watchedCollection;
    private Decorator? _host;
    private RiceSegmentedControl? _viewSwitch;
    private SchedulerTimeGrid? _timeGrid;
    private ScrollViewer? _timeScroller;
    private double? _timeScrollOffset;
    private string _title = "";
    private bool _rebuildPosted;
    private DragState? _drag;
    private RangeDrag? _rangeDrag;
    // The ends of the selection the keyboard (and Shift + click) moves: the fixed and the moving one.
    private (DateTime Anchor, DateTime Active)? _rangeEnds;

    private enum DragMode
    {
        Days,
        Time,
        Resize,
    }

    private sealed class DragState(RiceSchedulerEventChip chip, DragMode mode, Point start)
    {
        public RiceSchedulerEventChip Chip { get; } = chip;
        public DragMode Mode { get; } = mode;
        public Point Start { get; } = start;
        public bool Moved { get; set; }
        public int OriginDay { get; init; }
        public double OriginMinute { get; init; }
        public DateTime? OriginDate { get; init; }
        public RiceSchedulerDayCell? Target { get; set; }
        public DateTime NewStart { get; set; }
        public DateTime NewEnd { get; set; }
    }

    // Selecting days or a time span: from where it began to where the pointer is.
    private sealed class RangeDrag(DateTime anchor, bool isTime)
    {
        public DateTime Anchor { get; } = anchor;
        public bool IsTime { get; } = isTime;
        public Point Start { get; init; }
        public bool Moved { get; set; }
        public DateTime Active { get; set; } = anchor;
        public SchedulerRange? Range { get; set; }
    }

    static RiceScheduler()
    {
        FocusableProperty.OverrideDefaultValue<RiceScheduler>(true);
    }

    public RiceScheduler()
    {
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Bubble);
        AddHandler(TappedEvent, OnTapped, RoutingStrategies.Bubble);
        AddHandler(DoubleTappedEvent, OnDoubleTapped, RoutingStrategies.Bubble);
        ActualThemeVariantChanged += (_, _) => ResetBrushes();
        ResourcesChanged += (_, _) => ResetBrushes();
    }

    /// <summary>The events: <see cref="RiceCalendarEvent"/>s (other items are skipped); an observable collection is followed.</summary>
    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>A day of the shown month / week, or the shown day.</summary>
    public DateTime DisplayDate
    {
        get => GetValue(DisplayDateProperty);
        set => SetValue(DisplayDateProperty, value);
    }

    public SchedulerViewMode ViewMode
    {
        get => GetValue(ViewModeProperty);
        set => SetValue(ViewModeProperty, value);
    }

    /// <summary>The first column of the weeks; defaults to the current culture's.</summary>
    public DayOfWeek FirstDayOfWeek
    {
        get => GetValue(FirstDayOfWeekProperty);
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    public RiceCalendarEvent? SelectedEvent
    {
        get => GetValue(SelectedEventProperty);
        set => SetValue(SelectedEventProperty, value);
    }

    /// <summary>Height of an hour in the week and day views (20–200). Default 48.</summary>
    public double HourHeight
    {
        get => GetValue(HourHeightProperty);
        set => SetValue(HourHeightProperty, value);
    }

    /// <summary>Dragged and resized events move in steps of this many minutes. Default 15.</summary>
    public int SnapMinutes
    {
        get => GetValue(SnapMinutesProperty);
        set => SetValue(SnapMinutesProperty, value);
    }

    /// <summary>The hour the week and day views open scrolled to. Default 7.</summary>
    public int DayStartHour
    {
        get => GetValue(DayStartHourProperty);
        set => SetValue(DayStartHourProperty, value);
    }

    /// <summary>The working day; the hours outside it are shaded. Default 8.</summary>
    public int WorkdayStartHour
    {
        get => GetValue(WorkdayStartHourProperty);
        set => SetValue(WorkdayStartHourProperty, value);
    }

    /// <summary>Default 18.</summary>
    public int WorkdayEndHour
    {
        get => GetValue(WorkdayEndHourProperty);
        set => SetValue(WorkdayEndHourProperty, value);
    }

    /// <summary>No dragging or resizing (double clicks are still raised).</summary>
    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>The views the switch in the header offers. Default month, week and day.</summary>
    public SchedulerViews AvailableViews
    {
        get => GetValue(AvailableViewsProperty);
        set => SetValue(AvailableViewsProperty, value);
    }

    /// <summary>Dragging over empty days or hours (or Shift + arrow keys) selects them. Default false.</summary>
    public bool CanSelectRange
    {
        get => GetValue(CanSelectRangeProperty);
        set => SetValue(CanSelectRangeProperty, value);
    }

    /// <summary>The selected days or time span; stays until the next selection.</summary>
    public SchedulerRange? SelectedRange
    {
        get => GetValue(SelectedRangeProperty);
        set => SetValue(SelectedRangeProperty, value);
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

    /// <summary>"2026", "October 2026", "Oct 26 – Nov 1, 2026" or the long date of the day view.</summary>
    public string Title
    {
        get => _title;
        private set => SetAndRaise(TitleProperty, ref _title, value);
    }

    /// <summary>Double click or Enter on an event, e.g. to open it.</summary>
    public event EventHandler<RiceCalendarEventEventArgs>? EventActivated
    {
        add => AddHandler(EventActivatedEvent, value);
        remove => RemoveHandler(EventActivatedEvent, value);
    }

    /// <summary>Raised before a dragged or resized event changes; set <c>Cancel</c> to keep it, or <c>Handled</c> to change it yourself.</summary>
    public event EventHandler<RiceCalendarEventChangingEventArgs>? EventChanging
    {
        add => AddHandler(EventChangingEvent, value);
        remove => RemoveHandler(EventChangingEvent, value);
    }

    public event EventHandler<RiceCalendarEventEventArgs>? EventChanged
    {
        add => AddHandler(EventChangedEvent, value);
        remove => RemoveHandler(EventChangedEvent, value);
    }

    /// <summary>A double click on an empty slot: an hour in the week and day views, a whole day in the month view and the all day strip.</summary>
    public event EventHandler<RiceCalendarCreateEventArgs>? CreateEventRequested
    {
        add => AddHandler(CreateEventRequestedEvent, value);
        remove => RemoveHandler(CreateEventRequestedEvent, value);
    }

    /// <summary>Days or a time span were selected: the mouse button was released, or Enter pressed on a selection made with the keyboard.</summary>
    public event EventHandler<SchedulerRangeEventArgs>? RangeSelected
    {
        add => AddHandler(RangeSelectedEvent, value);
        remove => RemoveHandler(RangeSelectedEvent, value);
    }

    /// <summary>A double click on a day of the year view. Opens the day view, unless it is handled or the day view is not available.</summary>
    public event EventHandler<SchedulerDayEventArgs>? DayActivated
    {
        add => AddHandler(DayActivatedEvent, value);
        remove => RemoveHandler(DayActivatedEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceScheduler);

    public void GoToToday() => DisplayDate = DateTime.Today;

    public void Next() => DisplayDate = SchedulerLayout.Step(ViewMode, DisplayDate, 1);

    public void Previous() => DisplayDate = SchedulerLayout.Step(ViewMode, DisplayDate, -1);

    /// <summary>The first day shown and the number of days.</summary>
    public (DateTime Start, int Days) VisibleRange => SchedulerLayout.VisibleRange(ViewMode, DisplayDate, FirstDayOfWeek);

    /// <summary>The selection on screen: the one being dragged, else <see cref="SelectedRange"/>.</summary>
    internal SchedulerRange? ShownRange => _rangeDrag is { } drag ? drag.Range : SelectedRange;

    /// <summary>A text of the year view, kept: the same numbers stand in all its months and are drawn again with every selection.</summary>
    internal FormattedText Text(string value, double size, IBrush? brush, FontWeight weight = FontWeight.Normal)
    {
        var key = (value, size, weight, brush, FontFamily);
        if (!_texts.TryGetValue(key, out var text))
            _texts[key] = text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(FontFamily, weight: weight), size, brush);
        return text;
    }

    internal SchedulerDayKind KindOf(DateTime day) => DayKindSelector?.Invoke(day)
        ?? (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? SchedulerDayKind.DayOff : SchedulerDayKind.Normal);

    private IEnumerable<RiceCalendarEvent> Events => ItemsSource?.OfType<RiceCalendarEvent>() ?? [];

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _host = e.NameScope.Find<Decorator>("PART_ViewHost");
        Wire(e, "PART_PreviousButton", Previous, RiceStrings.SchedulerPrevious);
        Wire(e, "PART_NextButton", Next, RiceStrings.SchedulerNext);
        Wire(e, "PART_TodayButton", GoToToday, null, RiceStrings.SchedulerToday);
        _viewSwitch?.SelectionChanged -= OnViewSwitchChanged;
        _viewSwitch = e.NameScope.Find<RiceSegmentedControl>("PART_ViewSwitch");
        if (_viewSwitch is not null)
        {
            UpdateViewSwitch();
            _viewSwitch.SelectionChanged += OnViewSwitchChanged;
        }
        PostRebuild();
    }

    private static void Wire(TemplateAppliedEventArgs e, string name, Action action, string? tip, string? content = null)
    {
        if (e.NameScope.Find<Button>(name) is not { } button)
            return;
        button.Click += (_, _) => action();
        if (tip is not null)
            ToolTip.SetTip(button, tip);
        if (content is not null)
            button.Content = content;
    }

    // The shown view is always listed: one of the segments has to be selected.
    private void UpdateViewSwitch()
    {
        if (_viewSwitch is null)
            return;
        (SchedulerViewMode Mode, SchedulerViews Flag, string Text)[] all =
        [
            (SchedulerViewMode.Year, SchedulerViews.Year, RiceStrings.SchedulerYear),
            (SchedulerViewMode.Month, SchedulerViews.Month, RiceStrings.SchedulerMonth),
            (SchedulerViewMode.Week, SchedulerViews.Week, RiceStrings.SchedulerWeek),
            (SchedulerViewMode.Day, SchedulerViews.Day, RiceStrings.SchedulerDay),
        ];
        var shown = all.Where(v => AvailableViews.HasFlag(v.Flag) || v.Mode == ViewMode).ToList();
        if (!_switchModes.SequenceEqual(shown.Select(v => v.Mode)) || _viewSwitch.ItemsSource is null)
        {
            _switchModes.Clear();
            _viewSwitch.ItemsSource = shown.Select(v => v.Text).ToArray();
            _switchModes.AddRange(shown.Select(v => v.Mode));
        }
        _viewSwitch.SelectedIndex = _switchModes.IndexOf(ViewMode);
        _viewSwitch.IsVisible = _switchModes.Count > 1;
    }

    private void OnViewSwitchChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_viewSwitch is { SelectedIndex: var index } && index >= 0 && index < _switchModes.Count)
            ViewMode = _switchModes[index];
    }

    private void OpenView(SchedulerViewMode mode, DateTime date)
    {
        DisplayDate = date;
        if (AvailableViews.HasFlag(mode == SchedulerViewMode.Month ? SchedulerViews.Month : SchedulerViews.Day))
            ViewMode = mode;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var property = change.Property;
        if (property == ItemsSourceProperty)
        {
            WatchCollection();
            PostRebuild();
        }
        else if (property == ViewModeProperty)
        {
            UpdateViewSwitch();
            _timeScrollOffset = null;
            _showMonth = true;
            PostRebuild();
        }
        else if (property == DisplayDateProperty)
        {
            _showMonth = true;
            PostRebuild();
        }
        else if (property == FirstDayOfWeekProperty || property == HourHeightProperty
                 || property == WorkdayStartHourProperty || property == WorkdayEndHourProperty
                 || property == DayKindSelectorProperty)
            PostRebuild();
        else if (property == AvailableViewsProperty)
            UpdateViewSwitch();
        else if (property == SelectedRangeProperty)
            ShowSelection();
        else if (property == SelectedEventProperty)
        {
            foreach (var chip in _chips)
                chip.IsSelected = chip.Event == SelectedEvent;
        }
    }

    private void WatchCollection()
    {
        _watchedCollection?.CollectionChanged -= OnCollectionChanged;
        _watchedCollection = ItemsSource as INotifyCollectionChanged;
        _watchedCollection?.CollectionChanged += OnCollectionChanged;
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => PostRebuild();

    private void OnEventPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // During a drag the event keeps its times until the drop; other changes redraw the view.
        if (_drag is null)
            PostRebuild();
    }

    private void PostRebuild()
    {
        if (_rebuildPosted)
            return;
        _rebuildPosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _rebuildPosted = false;
            Rebuild();
        }, DispatcherPriority.Loaded);
    }

    private void Rebuild()
    {
        if (_host is null)
            return;
        var events = Events.ToList();
        foreach (var e in _watched.Except(events).ToList())
        {
            e.PropertyChanged -= OnEventPropertyChanged;
            _watched.Remove(e);
        }
        foreach (var e in events.Where(_watched.Add))
            e.PropertyChanged += OnEventPropertyChanged;

        if (_timeScroller is not null)
            _timeScrollOffset = _timeScroller.Offset.Y;
        if (_yearScroller is not null)
            _yearScrollOffset = _yearScroller.Offset;
        _yearScroller = null;
        _chips.Clear();
        _cells.Clear();
        _months.Clear();
        _texts.Clear();
        _timeGrid = null;
        _timeScroller = null;
        var (start, days) = VisibleRange;
        Title = TitleFor(ViewMode, DisplayDate, start, days);
        _host.Child = ViewMode switch
        {
            SchedulerViewMode.Month => BuildMonth(events, start),
            SchedulerViewMode.Year => BuildYear(events, start, days),
            _ => BuildDays(events, start, days),
        };
        ShowSelection();
    }

    private void ShowSelection()
    {
        var range = ShownRange;
        foreach (var cell in _cells)
            cell.SetSelected(range?.ContainsDay(cell.Date) == true);
        foreach (var month in _months)
            month.UpdateSelection();
        _timeGrid?.Redraw();
    }

    internal static string TitleFor(SchedulerViewMode mode, DateTime date, DateTime start, int days)
    {
        var culture = CultureInfo.CurrentCulture;
        switch (mode)
        {
            case SchedulerViewMode.Year:
                return date.Year.ToString(culture);
            case SchedulerViewMode.Month:
                return date.ToString("Y", culture);
            case SchedulerViewMode.Week:
                var end = start.AddDays(days - 1);
                var monthDay = culture.DateTimeFormat.MonthDayPattern;
                return start.Year == end.Year
                    ? $"{start.ToString(monthDay, culture)} – {end.ToString(monthDay, culture)}, {end.Year}"
                    : $"{start.ToString("d", culture)} – {end.ToString("d", culture)}";
            default:
                return date.ToString("D", culture);
        }
    }

    private Control BuildMonth(List<RiceCalendarEvent> events, DateTime start)
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto," + string.Join(",", Enumerable.Repeat("*", SchedulerLayout.MonthWeeks))) };
        grid.Children.Add(WeekdayHeader(start, 7, gutter: false));
        for (var week = 0; week < SchedulerLayout.MonthWeeks; week++)
        {
            var rowStart = start.AddDays(week * 7);
            var cells = Enumerable.Range(0, 7)
                .Select(d => new RiceSchedulerDayCell(rowStart.AddDays(d), rowStart.AddDays(d).Month != DisplayDate.Month, KindOf(rowStart.AddDays(d))))
                .ToList();
            _cells.AddRange(cells);
            var chips = SchedulerLayout.PlaceSpans(events, rowStart, 7)
                .Select(p => (Chip(p.Event, p.Event.IsMultiDay ? SchedulerChipKind.Bar : SchedulerChipKind.Dot, p), p))
                .ToList();
            var row = new SchedulerWeekRow(cells, chips, MoreButton, fitToHeight: true, MonthHeaderHeight);
            Grid.SetRow(row, week + 1);
            grid.Children.Add(row);
        }
        return grid;
    }

    private Control BuildYear(List<RiceCalendarEvent> events, DateTime start, int days)
    {
        var marks = SchedulerLayout.MarksOf(events, start, days);
        var panel = new SchedulerYearPanel { Margin = new Thickness(16, 12) };
        for (var m = 0; m < 12; m++)
        {
            var first = start.AddMonths(m);
            var offset = (first - start).Days;
            _months.Add(new SchedulerMiniMonth(this, first, marks.Skip(offset).Take(DateTime.DaysInMonth(first.Year, first.Month)).ToList()));
        }
        panel.Children.AddRange(_months);
        var scroller = new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        _yearScroller = scroller;
        // Where it was, but with the month of the display date in sight when that (or the view) changed.
        var month = _showMonth ? _months[DisplayDate.Month - 1] : null;
        _showMonth = false;
        Dispatcher.UIThread.Post(() =>
        {
            scroller.Offset = _yearScrollOffset;
            month?.BringIntoView();
        }, DispatcherPriority.Loaded);
        return scroller;
    }

    private Control BuildDays(List<RiceCalendarEvent> events, DateTime start, int days)
    {
        var dates = Enumerable.Range(0, days).Select(d => start.AddDays(d)).ToList();
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        grid.Children.Add(WeekdayHeader(start, days, gutter: true));

        // All day and multi day events in a strip above the hours.
        var cells = dates.Select(d => new RiceSchedulerDayCell(d, false, KindOf(d)) { ShowDayNumber = false }).ToList();
        _cells.AddRange(cells);
        var bars = SchedulerLayout.PlaceSpans(events.Where(e => e.IsMultiDay), start, days)
            .Select(p => (Chip(p.Event, SchedulerChipKind.Bar, p), p))
            .ToList();
        var allDay = new DockPanel();
        var label = new TextBlock { Text = RiceStrings.SchedulerAllDay, Width = SchedulerTimeGrid.GutterWidth };
        label.Classes.Add("gutter");
        DockPanel.SetDock(label, Dock.Left);
        allDay.Children.Add(label);
        allDay.Children.Add(new SchedulerWeekRow(cells, bars, MoreButton, fitToHeight: false, headerHeight: 2));
        var allDayStrip = new Border { Child = allDay };
        allDayStrip.Classes.Add("all-day");
        Grid.SetRow(allDayStrip, 1);
        grid.Children.Add(allDayStrip);

        _timeGrid = new SchedulerTimeGrid(this, dates);
        for (var d = 0; d < days; d++)
        {
            var day = dates[d];
            var timed = events.Where(e => !e.IsMultiDay && e.FirstDay == day);
            foreach (var place in SchedulerLayout.PlaceTimed(timed, day))
                _timeGrid.Add(Chip(place.Event, SchedulerChipKind.Block, null), d, place);
        }
        _timeScroller = new ScrollViewer
        {
            Content = _timeGrid,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        var scroller = _timeScroller;
        // A little above the first hour, so its label is not cut off.
        var offset = _timeScrollOffset ?? Math.Max(0, DayStartHour * HourHeight - 12);
        Dispatcher.UIThread.Post(() => scroller.Offset = new Vector(0, offset), DispatcherPriority.Loaded);
        Grid.SetRow(_timeScroller, 2);
        grid.Children.Add(_timeScroller);
        return grid;
    }

    // The names of the days above the columns; in the week and day views with the date, today's in an accent circle.
    private Control WeekdayHeader(DateTime start, int days, bool gutter)
    {
        var header = new Grid();
        header.Classes.Add("weekdays");
        if (gutter)
            header.ColumnDefinitions.Add(new ColumnDefinition(SchedulerTimeGrid.GutterWidth, GridUnitType.Pixel));
        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        for (var d = 0; d < days; d++)
        {
            header.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            var date = start.AddDays(d);
            var name = new TextBlock { Text = names[(int)date.DayOfWeek] };
            name.Classes.Add("weekday");
            Control cell = name;
            if (gutter)
            {
                var number = new TextBlock { Text = date.Day.ToString(CultureInfo.CurrentCulture) };
                number.Classes.Add("date");
                var circle = new Border { Child = number };
                circle.Classes.Add("date");
                if (date == DateTime.Today)
                    circle.Classes.Add("today");
                var stack = new StackPanel { Children = { name, circle } };
                var button = new Button { Content = stack };
                button.Classes.Add("day-header");
                button.Click += (_, _) => OpenView(SchedulerViewMode.Day, date);
                cell = button;
            }
            Grid.SetColumn(cell, d + (gutter ? 1 : 0));
            header.Children.Add(cell);
        }
        return header;
    }

    private Button MoreButton(DateTime date)
    {
        var button = new Button();
        button.Classes.Add("more");
        button.Click += (_, _) => OpenView(SchedulerViewMode.Day, date);
        return button;
    }

    private RiceSchedulerEventChip Chip(RiceCalendarEvent e, SchedulerChipKind kind, SpanPlacement? place)
    {
        var chip = new RiceSchedulerEventChip(e, kind)
        {
            IsSelected = e == SelectedEvent,
            TimeText = kind switch
            {
                SchedulerChipKind.Dot => e.Start.ToString("t", CultureInfo.CurrentCulture),
                SchedulerChipKind.Block => $"{e.Start.ToString("t", CultureInfo.CurrentCulture)} – {e.End.ToString("t", CultureInfo.CurrentCulture)}",
                _ => null,
            },
        };
        if (place is { } p)
            chip.SetContinues(p.ContinuesBefore, p.ContinuesAfter);
        _chips.Add(chip);
        return chip;
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed || e.ClickCount > 1)
            return;
        Focus(NavigationMethod.Pointer);
        if (e.Source is not Visual source || source.FindAncestorOfType<RiceSchedulerEventChip>(includeSelf: true) is not { } chip)
        {
            PressEmpty(e, point.Position);
            return;
        }
        SelectedEvent = chip.Event;
        e.Handled = true;
        if (IsReadOnly || chip.Event.IsReadOnly)
            return;

        if (chip.Kind == SchedulerChipKind.Block && _timeGrid is { } timeGrid)
        {
            var onChip = e.GetPosition(chip);
            var (day, minute) = timeGrid.TimeAt(e.GetPosition(timeGrid));
            _drag = new DragState(chip, onChip.Y >= chip.Bounds.Height - ResizeGrip ? DragMode.Resize : DragMode.Time, point.Position)
            {
                OriginDay = day,
                OriginMinute = minute,
            };
        }
        else
            _drag = new DragState(chip, DragMode.Days, point.Position) { OriginDate = CellAt(e)?.Date };
        _drag.NewStart = chip.Event.Start;
        _drag.NewEnd = chip.Event.End;
        e.Pointer.Capture(this);
    }

    // Beside the events: the name of a small month opens it, days and hours begin a selection.
    private void PressEmpty(PointerPressedEventArgs e, Point position)
    {
        if (_months.FirstOrDefault(m => m.IsTitle(e.GetPosition(m))) is { } month)
        {
            OpenView(SchedulerViewMode.Month, month.Month);
            e.Handled = true;
            return;
        }
        // Touch scrolls with the same movement: it selects single days (OnTapped).
        if (!CanSelectRange || e.Pointer.Type == PointerType.Touch)
            return;
        if (DayAt(e.GetPosition) is { } day)
        {
            SelectedEvent = null;
            var extend = e.KeyModifiers.HasFlag(KeyModifiers.Shift) && SelectedRange is { IsAllDay: true };
            _rangeDrag = new RangeDrag(extend ? EndsOfSelection().Anchor : day, false) { Start = position, Active = day };
        }
        else if (TimeAt(e.GetPosition) is { } time)
        {
            SelectedEvent = null;
            _rangeDrag = new RangeDrag(time, true) { Start = position };
        }
        else
            return;
        if (!_rangeDrag.IsTime)
            _rangeDrag.Range = SchedulerLayout.DayRange(_rangeDrag.Anchor, _rangeDrag.Active);
        ShowSelection();
        e.Handled = true;
    }

    private void DragRange(RangeDrag drag, PointerEventArgs e)
    {
        var moved = e.GetPosition(this) - drag.Start;
        if (!drag.Moved && Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
            return;
        // Not before: a captured pointer makes no double click.
        if (!drag.Moved)
            e.Pointer.Capture(this);
        drag.Moved = true;
        if (drag.IsTime && _timeGrid is { } timeGrid)
        {
            // A time span stays in the day it began in.
            var (_, minute) = timeGrid.TimeAt(e.GetPosition(timeGrid));
            drag.Active = drag.Anchor.Date.AddMinutes(minute);
            drag.Range = SchedulerLayout.TimeRange(drag.Anchor, (drag.Anchor - drag.Anchor.Date).TotalMinutes, minute, SnapMinutes);
            AutoScroll(e);
        }
        else if (!drag.IsTime && DayAt(e.GetPosition) is { } day)
        {
            drag.Active = day;
            drag.Range = SchedulerLayout.DayRange(drag.Anchor, day);
        }
        ShowSelection();
    }

    // A click selects a day; in the hours it only takes the selection away.
    private void EndRange(RangeDrag drag)
    {
        _rangeDrag = null;
        _rangeEnds = drag.Range is null ? null : (drag.Anchor, drag.Active);
        SelectedRange = drag.Range;
        ShowSelection();
        if (drag.Range is { } range)
            RaiseEvent(new SchedulerRangeEventArgs(RangeSelectedEvent, range));
    }

    private void CancelRange()
    {
        _rangeDrag = null;
        ShowSelection();
    }

    // The fixed and the moving end of the selection; of one set from code its first and last day (or step).
    private (DateTime Anchor, DateTime Active) EndsOfSelection()
    {
        if (SelectedRange is not { } range)
            return (DisplayDate.Date, DisplayDate.Date);
        var last = range.IsAllDay ? range.LastDay : range.End.AddMinutes(-Math.Max(1, SnapMinutes));
        if (_rangeEnds is { } ends && RangeOf(ends, range.IsAllDay) == range)
            return ends;
        return (range.Start, last < range.Start ? range.Start : last);
    }

    private SchedulerRange RangeOf((DateTime Anchor, DateTime Active) ends, bool allDay) => allDay
        ? SchedulerLayout.DayRange(ends.Anchor, ends.Active)
        : SchedulerLayout.TimeRange(ends.Anchor, (ends.Anchor - ends.Anchor.Date).TotalMinutes,
            // The end is the start of its step: the step itself belongs to the selection.
            (ends.Active - ends.Anchor.Date).TotalMinutes + (ends.Active >= ends.Anchor ? 1 : 0), SnapMinutes);

    // Arrow keys move the selection, with Shift its moving end; days everywhere, steps of time in a selected time span.
    private void MoveSelection(Key key, bool extend)
    {
        var allDay = SelectedRange?.IsAllDay ?? true;
        var ends = EndsOfSelection();
        var active = ends.Active;
        if (SelectedRange is not null)
        {
            active = key switch
            {
                Key.Left when allDay || !extend => active.AddDays(-1),
                Key.Right when allDay || !extend => active.AddDays(1),
                Key.Up => allDay ? active.AddDays(-7) : active.AddMinutes(-SnapMinutes),
                Key.Down => allDay ? active.AddDays(7) : active.AddMinutes(SnapMinutes),
                _ => active,
            };
            if (!allDay && key is (Key.Up or Key.Down) && active.Date != ends.Active.Date)
                active = ends.Active;
        }
        else
        {
            var (start, days) = VisibleRange;
            if (DateTime.Today >= start && DateTime.Today < start.AddDays(days))
                active = DateTime.Today;
        }
        ends = (extend ? ends.Anchor : active, active);
        SelectedEvent = null;
        _rangeEnds = ends;
        SelectedRange = RangeOf(ends, allDay);
        var (first, count) = VisibleRange;
        if (active < first || active >= first.AddDays(count))
            DisplayDate = active.Date;
    }

    private DateTime? DayAt(Func<Visual, Point> position) =>
        _cells.FirstOrDefault(c => c.IsEffectivelyVisible && new Rect(c.Bounds.Size).Contains(position(c)))?.Date
        ?? _months.Select(m => m.DateAt(position(m))).FirstOrDefault(d => d is not null);

    private DateTime? TimeAt(Func<Visual, Point> position)
    {
        if (_timeGrid is not { } timeGrid || _timeScroller is not { } scroller
            || !new Rect(scroller.Viewport).Contains(position(scroller)) || position(timeGrid).X < SchedulerTimeGrid.GutterWidth)
            return null;
        var (day, minute) = timeGrid.TimeAt(position(timeGrid));
        return timeGrid.Days[day].AddMinutes(minute);
    }

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (!CanSelectRange || e.Pointer.Type != PointerType.Touch || DayAt(e.GetPosition) is not { } day
            || e.Source is not Visual source || source.FindAncestorOfType<RiceSchedulerEventChip>(includeSelf: true) is not null)
            return;
        EndRange(new RangeDrag(day, false) { Range = SchedulerLayout.DayRange(day, day) });
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_rangeDrag is { } range)
        {
            DragRange(range, e);
            e.Handled = true;
            return;
        }
        if (_drag is null)
        {
            // The resize cursor over the bottom edge of a block.
            if (e.Source is Visual source && source.FindAncestorOfType<RiceSchedulerEventChip>(includeSelf: true) is { Kind: SchedulerChipKind.Block } chip
                && !IsReadOnly && !chip.Event.IsReadOnly)
                chip.Cursor = e.GetPosition(chip).Y >= chip.Bounds.Height - ResizeGrip ? new Cursor(StandardCursorType.SizeNorthSouth) : null;
            return;
        }
        var drag = _drag;
        var position = e.GetPosition(this);
        if (!drag.Moved)
        {
            var moved = position - drag.Start;
            if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
                return;
            drag.Moved = true;
            drag.Chip.SetDragging(true);
        }

        var ev = drag.Chip.Event;
        if (drag.Mode == DragMode.Days)
        {
            var cell = CellAt(e);
            if (cell != drag.Target)
            {
                drag.Target?.SetDropTarget(false);
                drag.Target = cell;
                cell?.SetDropTarget(true);
            }
            if (cell is not null && drag.OriginDate is { } origin)
            {
                var days = (cell.Date - origin).Days;
                drag.NewStart = ev.Start.AddDays(days);
                drag.NewEnd = ev.End.AddDays(days);
            }
        }
        else if (_timeGrid is { } timeGrid)
        {
            var (day, minute) = timeGrid.TimeAt(e.GetPosition(timeGrid));
            var dayStart = timeGrid.Days[drag.Mode == DragMode.Time ? day : drag.OriginDay];
            if (drag.Mode == DragMode.Time)
            {
                var duration = ev.End - ev.Start;
                var startMinute = SchedulerLayout.Snap((ev.Start - ev.Start.Date).TotalMinutes + minute - drag.OriginMinute, SnapMinutes);
                startMinute = Math.Clamp(startMinute, 0, Math.Max(0, 24 * 60 - duration.TotalMinutes));
                drag.NewStart = dayStart.AddMinutes(startMinute);
                drag.NewEnd = drag.NewStart + duration;
            }
            else
            {
                var endMinute = Math.Clamp(SchedulerLayout.Snap(minute, SnapMinutes), (ev.Start - dayStart).TotalMinutes + SnapMinutes, 24 * 60);
                drag.NewStart = ev.Start;
                drag.NewEnd = dayStart.AddMinutes(endMinute);
            }
            var previewDay = timeGrid.Days.ToList().IndexOf(drag.NewStart.Date);
            timeGrid.SetPreview(drag.Chip, Math.Max(0, previewDay), (drag.NewStart - drag.NewStart.Date).TotalMinutes,
                (drag.NewEnd - drag.NewStart.Date).TotalMinutes);
            drag.Chip.TimeText = $"{drag.NewStart.ToString("t", CultureInfo.CurrentCulture)} – {drag.NewEnd.ToString("t", CultureInfo.CurrentCulture)}";
            AutoScroll(e);
        }
        e.Handled = true;
    }

    private void AutoScroll(PointerEventArgs e)
    {
        if (_timeScroller is not { } scroller)
            return;
        var y = e.GetPosition(scroller).Y;
        if (y < 24)
            scroller.Offset -= new Vector(0, 12);
        else if (y > scroller.Bounds.Height - 24)
            scroller.Offset += new Vector(0, 12);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_rangeDrag is { } range)
        {
            EndRange(range);
            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }
        if (_drag is not { } drag)
            return;
        EndDrag();
        e.Pointer.Capture(null);
        var ev = drag.Chip.Event;
        // A plain click changes nothing (rebuilding would replace the chip before the second click of a double click).
        if (drag.Moved && (drag.NewStart != ev.Start || drag.NewEnd != ev.End))
            ChangeEvent(ev, drag.NewStart, drag.NewEnd);
        else if (drag.Moved)
            PostRebuild();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_rangeDrag is not null)
            CancelRange();
        if (_drag is not null)
        {
            EndDrag();
            PostRebuild();
        }
    }

    private void EndDrag()
    {
        if (_drag is not { } drag)
            return;
        _drag = null;
        drag.Chip.SetDragging(false);
        drag.Target?.SetDropTarget(false);
        _timeGrid?.SetPreview(null);
    }

    /// <summary>Moves or resizes an event as a drag would: raises <see cref="EventChanging"/> and <see cref="EventChanged"/>.</summary>
    public bool ChangeEvent(RiceCalendarEvent calendarEvent, DateTime newStart, DateTime newEnd)
    {
        var args = new RiceCalendarEventChangingEventArgs(EventChangingEvent, calendarEvent, newStart, newEnd);
        RaiseEvent(args);
        if (args.Cancel)
        {
            PostRebuild();
            return false;
        }
        if (!args.Handled)
        {
            calendarEvent.Start = newStart;
            calendarEvent.End = newEnd;
        }
        RaiseEvent(new RiceCalendarEventEventArgs(EventChangedEvent, calendarEvent));
        PostRebuild();
        return true;
    }

    private RiceSchedulerDayCell? CellAt(PointerEventArgs e) =>
        _cells.FirstOrDefault(c => c.IsEffectivelyVisible && new Rect(c.Bounds.Size).Contains(e.GetPosition(c)));

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual source)
            return;
        if (source.FindAncestorOfType<RiceSchedulerEventChip>(includeSelf: true) is { } chip)
        {
            RaiseEvent(new RiceCalendarEventEventArgs(EventActivatedEvent, chip.Event));
            e.Handled = true;
            return;
        }
        if (source.FindAncestorOfType<Button>(includeSelf: true) is not null)
            return;
        if (_months.Count > 0)
        {
            if (DayAt(e.GetPosition) is not { } day)
                return;
            var args = new SchedulerDayEventArgs(DayActivatedEvent, day);
            RaiseEvent(args);
            if (!args.Handled)
                OpenView(SchedulerViewMode.Day, day);
            e.Handled = true;
            return;
        }
        if (_timeGrid is { } timeGrid && (source == timeGrid || source.FindAncestorOfType<SchedulerTimeGrid>() == timeGrid))
        {
            var point = e.GetPosition(timeGrid);
            if (point.X < SchedulerTimeGrid.GutterWidth)
                return;
            var (day, minute) = timeGrid.TimeAt(point);
            var start = timeGrid.Days[day].AddMinutes(Math.Floor(minute / 30) * 30);
            RaiseEvent(new RiceCalendarCreateEventArgs(CreateEventRequestedEvent, start, start.AddHours(1), false));
            e.Handled = true;
        }
        else if (source.FindAncestorOfType<RiceSchedulerDayCell>(includeSelf: true) is { } cell)
        {
            RaiseEvent(new RiceCalendarCreateEventArgs(CreateEventRequestedEvent, cell.Date, cell.Date.AddDays(1), true));
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;
        switch (e.Key)
        {
            case Key.Escape when _drag is not null:
                EndDrag();
                PostRebuild();
                break;
            case Key.Escape when _rangeDrag is not null:
                CancelRange();
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down when CanSelectRange && _rangeDrag is null && _drag is null
                                                                  && (e.KeyModifiers & ~KeyModifiers.Shift) == 0:
                MoveSelection(e.Key, e.KeyModifiers == KeyModifiers.Shift);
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
            case Key.Enter when SelectedEvent is { } selected:
                RaiseEvent(new RiceCalendarEventEventArgs(EventActivatedEvent, selected));
                break;
            case Key.Enter when CanSelectRange && SelectedRange is { } range:
                RaiseEvent(new SchedulerRangeEventArgs(RangeSelectedEvent, range));
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void ResetBrushes()
    {
        _brushes.Clear();
        _texts.Clear();
        _timeGrid?.Redraw();
        foreach (var month in _months)
            month.InvalidateVisual();
    }

    internal IBrush? Brush(string key)
    {
        if (_brushes.TryGetValue(key, out var brush))
            return brush;
        brush = this.TryFindResource(key, ActualThemeVariant, out var value) ? value as IBrush : null;
        _brushes[key] = brush;
        return brush;
    }
}

public class RiceCalendarEventEventArgs(RoutedEvent routedEvent, RiceCalendarEvent calendarEvent) : RoutedEventArgs(routedEvent)
{
    public RiceCalendarEvent Event { get; } = calendarEvent;
}

public class RiceCalendarEventChangingEventArgs(RoutedEvent routedEvent, RiceCalendarEvent calendarEvent, DateTime newStart, DateTime newEnd)
    : RiceCalendarEventEventArgs(routedEvent, calendarEvent)
{
    public DateTime NewStart { get; } = newStart;

    public DateTime NewEnd { get; } = newEnd;

    /// <summary>Keeps the event where it was.</summary>
    public bool Cancel { get; set; }
}

public class RiceCalendarCreateEventArgs(RoutedEvent routedEvent, DateTime start, DateTime end, bool isAllDay) : RoutedEventArgs(routedEvent)
{
    public DateTime Start { get; } = start;

    /// <summary>Exclusive: an hour after <see cref="Start"/>, or the next midnight for a day.</summary>
    public DateTime End { get; } = end;

    public bool IsAllDay { get; } = isAllDay;
}
