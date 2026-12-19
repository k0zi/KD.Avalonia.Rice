using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Controls.Scheduling;

namespace KD.Avalonia.Rice.Headless.Tests;

public class ResourceTimelineViewTests
{
    private static readonly DateTime October = new(2026, 10, 1);

    private static RiceTimelineBar Bar(string resource, int from, int days, string title = "Vacation") =>
        new() { Resource = resource, Title = title, Start = October.AddDays(from - 1), End = October.AddDays(from - 1 + days) };

    private static (Window Window, RiceResourceTimeline Timeline) Open(IEnumerable<string> resources, IEnumerable<RiceTimelineBar> bars,
        Action<RiceResourceTimeline>? setup = null)
    {
        var timeline = new RiceResourceTimeline
        {
            ResourcesSource = new ObservableCollection<string>(resources),
            ItemsSource = new ObservableCollection<RiceTimelineBar>(bars),
            DisplayDate = October,
            FirstDayOfWeek = DayOfWeek.Monday,
        };
        setup?.Invoke(timeline);
        var window = new RiceWindow { Width = 1200, Height = 600, Content = timeline };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, timeline);
    }

    private static RiceTimelineBarView View(RiceResourceTimeline timeline, RiceTimelineBar bar) => timeline.BarViews.Single(v => v.Bar == bar);

    private static Point Day(Window window, RiceResourceTimeline timeline, string resource, int day)
    {
        var canvas = timeline.GetVisualDescendants().OfType<TimelineCanvas>().Single();
        var row = timeline.Rows.Single(r => Equals(r.Resource, resource));
        return canvas.TranslatePoint(new Point((day - 0.5) * timeline.DayWidth, row.Top + row.Height / 2), window)!.Value;
    }

    private static void Drag(Window window, Point from, Point to)
    {
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + (to - from) / 2);
        window.MouseMove(to);
        window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Only_the_rows_in_sight_exist()
    {
        var names = Enumerable.Range(0, 1000).Select(i => $"r{i}").ToList();
        var (window, timeline) = Open(names, names.SelectMany(n => new[] { Bar(n, 2, 3), Bar(n, 10, 4) }));
        Assert.InRange(timeline.ResourceCells.Count(), 5, 20);
        Assert.InRange(timeline.BarViews.Count(), 10, 40);

        var scroller = timeline.GetVisualDescendants().OfType<ScrollViewer>().First();
        for (var i = 1; i <= 10; i++)
        {
            scroller.Offset = new Vector(0, i * 3500);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Contains(timeline.ResourceCells, c => Equals(c.Content, "r880"));
        Assert.InRange(timeline.GetVisualDescendants().OfType<TimelineResourceCell>().Count(), 5, 45);
        Assert.InRange(timeline.GetVisualDescendants().OfType<RiceTimelineBarView>().Count(), 10, 90);
        // The names stay beside their bars.
        var cell = timeline.ResourceCells.Single(c => Equals(c.Content, "r880"));
        var bar = timeline.BarViews.First(v => Equals(v.Bar!.Resource, "r880"));
        Assert.Equal(cell.TranslatePoint(new Rect(cell.Bounds.Size).Center, window)!.Value.Y, bar.TranslatePoint(new Rect(bar.Bounds.Size).Center, window)!.Value.Y, 1.0);
        window.Close();
    }

    [AvaloniaFact]
    public void Changes_of_the_data_show_up()
    {
        var bar = Bar("a", 5, 2);
        var (window, timeline) = Open(["a", "b"], [bar, Bar("ghost", 1, 5)]);
        Assert.Single(timeline.BarViews);
        var before = View(timeline, bar).Bounds;

        bar.Start = bar.Start.AddDays(-2);
        bar.Resource = "b";
        Dispatcher.UIThread.RunJobs();
        var after = View(timeline, bar).Bounds;
        Assert.True(after.X < before.X && after.Y > before.Y && after.Width > before.Width);

        var resources = (ObservableCollection<string>)timeline.ResourcesSource!;
        resources.Move(1, 0);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(before.Y, View(timeline, bar).Bounds.Y);
        resources.Remove("b");
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(timeline.BarViews);
        window.Close();
    }

    [AvaloniaFact]
    public void Days_with_too_many_bars_are_counted()
    {
        var (window, timeline) = Open(["a", "b", "c"], [Bar("a", 5, 5), Bar("b", 8, 5), Bar("c", 9, 1)], t => t.OverlapThreshold = 2);

        Assert.Equal([1, 1, 1, 2, 3, 1, 1, 1, 0], timeline.Counts[4..13]);
        window.Close();
    }

    [AvaloniaFact]
    public void A_drag_moves_a_bar_to_another_day_and_row()
    {
        var bar = Bar("a", 5, 3);
        var (window, timeline) = Open(["a", "b"], [bar]);
        var log = new List<string>();
        var cancel = true;
        timeline.ItemChanging += (_, e) =>
        {
            log.Add($"{e.NewResource} {e.NewStart:dd}-{e.NewEnd:dd}");
            e.Cancel = cancel;
        };
        timeline.ItemChanged += (_, _) => log.Add("changed");

        Drag(window, Day(window, timeline, "a", 6), Day(window, timeline, "b", 9));
        Assert.Empty(log); // read only unless told otherwise

        timeline.IsReadOnly = false;
        Drag(window, Day(window, timeline, "a", 6), Day(window, timeline, "b", 9));
        Assert.Equal(["b 08-11"], log);
        Assert.Equal("a", bar.Resource);

        cancel = false;
        Drag(window, Day(window, timeline, "a", 6), Day(window, timeline, "b", 9));
        Assert.Equal(("b", October.AddDays(7), October.AddDays(10)), (bar.Resource, bar.Start, bar.End));
        Assert.Equal("changed", log[^1]);

        bar.IsReadOnly = true;
        log.Clear();
        Drag(window, Day(window, timeline, "b", 9), Day(window, timeline, "a", 3));
        Assert.Empty(log);
        window.Close();
    }

    [AvaloniaFact]
    public void The_ends_of_a_bar_are_dragged_but_a_day_is_left()
    {
        var bar = Bar("a", 5, 3);
        var (window, timeline) = Open(["a"], [bar], t => t.IsReadOnly = false);
        var view = View(timeline, bar);
        var right = view.TranslatePoint(new Point(view.Bounds.Width - 2, 10), window)!.Value;
        Drag(window, right, right + new Point(2 * timeline.DayWidth, 0));
        Assert.Equal((October.AddDays(4), October.AddDays(9)), (bar.Start, bar.End));

        var left = view.TranslatePoint(new Point(2, 10), window)!.Value;
        Drag(window, left, left + new Point(12 * timeline.DayWidth, 0));
        Assert.Equal((October.AddDays(8), October.AddDays(9)), (bar.Start, bar.End));
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dragging_over_empty_days_selects_them(bool backwards)
    {
        var (window, timeline) = Open(["a", "b"], [Bar("a", 5, 3)]);
        var selected = new List<TimelineRangeEventArgs>();
        timeline.RangeSelected += (_, e) => selected.Add(e);

        Drag(window, Day(window, timeline, "b", backwards ? 14 : 12), Day(window, timeline, "b", backwards ? 12 : 14));

        var range = Assert.Single(selected);
        Assert.Equal(("b", October.AddDays(11), October.AddDays(14)), (range.Resource, range.Start, range.End));

        timeline.CanSelectRange = false;
        Drag(window, Day(window, timeline, "b", 12), Day(window, timeline, "b", 14));
        Assert.Single(selected);
        window.Close();
    }

    [AvaloniaFact]
    public void The_keyboard_walks_changes_and_selects()
    {
        var (first, second, below, later) = (Bar("a", 2, 2), Bar("a", 20, 2), Bar("c", 19, 1), Bar("a", 60, 1));
        var (window, timeline) = Open(["a", "b", "c"], [first, second, below, later], t => t.IsReadOnly = false);
        var activated = new List<RiceTimelineBar>();
        var ranges = new List<TimelineRangeEventArgs>();
        timeline.ItemActivated += (_, e) => activated.Add(e.Item);
        timeline.RangeSelected += (_, e) => ranges.Add(e);
        timeline.Focus();

        Press(window, PhysicalKey.ArrowRight);
        Assert.Same(first, timeline.SelectedItem);
        Press(window, PhysicalKey.ArrowRight);
        Assert.Same(second, timeline.SelectedItem);
        Press(window, PhysicalKey.ArrowDown);
        Assert.Same(below, timeline.SelectedItem);
        Press(window, PhysicalKey.Enter);
        Assert.Same(below, Assert.Single(activated));

        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.Control);
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.Control | RawInputModifiers.Shift);
        Press(window, PhysicalKey.ArrowUp, RawInputModifiers.Control);
        Assert.Equal(("b", October.AddDays(19), October.AddDays(21)), (below.Resource, below.Start, below.End));

        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.Shift);
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.Shift);
        Press(window, PhysicalKey.Enter);
        Assert.Equal(("b", October.AddDays(19), October.AddDays(21)), (ranges.Single().Resource, ranges[0].Start, ranges[0].End));

        timeline.SelectedItem = second;
        Press(window, PhysicalKey.ArrowRight); // the next bar of the row is in another month
        Assert.Same(later, timeline.SelectedItem);
        Assert.Equal(11, timeline.DisplayDate.Month);
        Press(window, PhysicalKey.PageUp);
        Assert.Equal(10, timeline.DisplayDate.Month);
        window.Close();
    }

    [AvaloniaFact]
    public void A_double_click_opens_a_bar()
    {
        var bar = Bar("a", 5, 3);
        var (window, timeline) = Open(["a"], [bar], t => t.IsReadOnly = false);
        RiceTimelineBar? activated = null;
        timeline.ItemActivated += (_, e) => activated = e.Item;
        var point = Day(window, timeline, "a", 6);
        for (var i = 0; i < 2; i++)
        {
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }
        Assert.Same(bar, activated);
        Assert.Same(bar, timeline.SelectedItem);
        window.Close();
    }

    [AvaloniaFact]
    public void A_year_scrolls_sideways_and_keeps_the_names()
    {
        var (window, timeline) = Open(["a"], [Bar("a", 5, 10)], t => t.Scale = TimelineScale.Year);
        window.Width = 900;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("2026", timeline.Title);
        Assert.Equal(4, timeline.DayWidth);
        Assert.True(timeline.ScrollOffset.X > 0); // October is in sight
        Assert.Single(timeline.BarViews);
        var cell = Assert.Single(timeline.ResourceCells);
        Assert.Equal(timeline.TranslatePoint(new Point(1, 0), window)!.Value.X, cell.TranslatePoint(default, window)!.Value.X, 1.0);

        timeline.Scale = TimelineScale.Quarter;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Q4 2026", timeline.Title);
        Assert.Equal(2, timeline.GetVisualDescendants().OfType<RiceSegmentedControl>().Single().SelectedIndex);
        window.Close();
    }

    [AvaloniaFact]
    public void The_column_is_resized_and_bars_have_names_for_a_screen_reader()
    {
        var bar = Bar("a", 5, 3);
        var (window, timeline) = Open(["a"], [bar]);
        var resizer = timeline.GetVisualDescendants().OfType<Thumb>().Single(t => t.Name == RiceResourceTimeline.PartColumnResizer);
        var point = resizer.TranslatePoint(new Point(3, 200), window)!.Value;
        Drag(window, point, point + new Point(50, 0));
        Assert.Equal(250, timeline.ResourceColumnWidth, 2.0);

        var peer = ControlAutomationPeer.CreatePeerForElement(View(timeline, bar));
        Assert.StartsWith("a, Vacation, ", peer.GetName());
        ((ISelectionItemProvider)peer).Select();
        Assert.Same(bar, timeline.SelectedItem);
        window.Close();
    }
}
