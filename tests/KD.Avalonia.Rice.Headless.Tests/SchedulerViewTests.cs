using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Controls.Scheduling;

namespace KD.Avalonia.Rice.Headless.Tests;

public class SchedulerViewTests
{
    private static (Window Window, RiceScheduler Scheduler, List<SchedulerRange> Selected) Open(SchedulerViewMode mode,
        DateTime date, bool canSelect = true, params RiceCalendarEvent[] events)
    {
        var scheduler = new RiceScheduler
        {
            ViewMode = mode,
            DisplayDate = date,
            FirstDayOfWeek = DayOfWeek.Monday,
            CanSelectRange = canSelect,
            ItemsSource = events.ToList(),
        };
        var selected = new List<SchedulerRange>();
        scheduler.RangeSelected += (_, e) => selected.Add(e.Range);
        var window = new RiceWindow { Width = 1100, Height = 860, Content = scheduler };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, scheduler, selected);
    }

    private static Point CenterOf(Visual visual, Rect part, Window window) => visual.TranslatePoint(part.Center, window)!.Value;

    private static Point DayPoint(Window window, RiceScheduler scheduler, DateTime date)
    {
        if (scheduler.ViewMode == SchedulerViewMode.Year)
        {
            var month = scheduler.GetVisualDescendants().OfType<SchedulerMiniMonth>().Single(m => m.Month.Month == date.Month);
            return CenterOf(month, month.CellOf(date), window);
        }
        var cell = scheduler.GetVisualDescendants().OfType<RiceSchedulerDayCell>().Single(c => c.Date == date);
        return CenterOf(cell, new Rect(cell.Bounds.Size), window);
    }

    private static void Drag(Window window, Point from, Point to)
    {
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + (to - from) / 2);
        window.MouseMove(to);
        window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [InlineData(SchedulerViewMode.Year, false)]
    [InlineData(SchedulerViewMode.Year, true)]
    [InlineData(SchedulerViewMode.Month, false)]
    [InlineData(SchedulerViewMode.Month, true)]
    public void Dragging_over_days_selects_them_across_months(SchedulerViewMode mode, bool backwards)
    {
        var (window, scheduler, selected) = Open(mode, new DateTime(2026, 1, 15));
        var (a, b) = (new DateTime(2026, 1, 30), new DateTime(2026, 2, 3));

        Drag(window, DayPoint(window, scheduler, backwards ? b : a), DayPoint(window, scheduler, backwards ? a : b));

        var expected = new SchedulerRange(a, b.AddDays(1), true);
        Assert.Equal(expected, Assert.Single(selected));
        Assert.Equal(expected, scheduler.SelectedRange);
        window.Close();
    }

    [AvaloniaFact]
    public void Without_range_selection_a_drag_does_nothing()
    {
        var (window, scheduler, selected) = Open(SchedulerViewMode.Month, new DateTime(2026, 1, 15), canSelect: false);

        Drag(window, DayPoint(window, scheduler, new DateTime(2026, 1, 13)), DayPoint(window, scheduler, new DateTime(2026, 1, 15)));
        scheduler.Focus();
        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.Shift);

        Assert.Empty(selected);
        Assert.Null(scheduler.SelectedRange);
        window.Close();
    }

    [AvaloniaFact]
    public void Dragging_an_event_still_moves_it()
    {
        var day = new DateTime(2026, 1, 13);
        var moved = new RiceCalendarEvent { Title = "Review", Start = day.AddHours(9), End = day.AddHours(10) };
        var (window, scheduler, selected) = Open(SchedulerViewMode.Month, day, true, moved);
        var chip = scheduler.GetVisualDescendants().OfType<RiceSchedulerEventChip>().Single();

        Drag(window, CenterOf(chip, new Rect(chip.Bounds.Size), window), DayPoint(window, scheduler, day.AddDays(2)));

        Assert.Equal(day.AddDays(2).AddHours(9), moved.Start);
        Assert.Empty(selected);
        window.Close();
    }

    [AvaloniaFact]
    public void Hours_are_selected_in_steps_within_a_day()
    {
        var day = new DateTime(2026, 1, 14);
        var (window, scheduler, selected) = Open(SchedulerViewMode.Week, day);
        var grid = scheduler.GetVisualDescendants().OfType<SchedulerTimeGrid>().Single();
        var viewport = scheduler.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.IsVisualAncestorOf(grid));
        var top = viewport.TranslatePoint(new Point(0, 0), grid)!.Value.Y;
        var x = SchedulerTimeGrid.GutterWidth + 2.5 * (grid.Bounds.Width - SchedulerTimeGrid.GutterWidth) / 7;

        Drag(window, grid.TranslatePoint(new Point(x, top + 61), window)!.Value, grid.TranslatePoint(new Point(x + 400, top + 133), window)!.Value);

        var range = Assert.Single(selected);
        Assert.False(range.IsAllDay);
        Assert.Equal(day, range.Start.Date);
        Assert.Equal(day, range.LastDay);
        Assert.Equal(0, range.Start.Minute % scheduler.SnapMinutes);
        Assert.Equal(0, range.End.Minute % scheduler.SnapMinutes);
        Assert.InRange((range.End - range.Start).TotalHours, 72 / scheduler.HourHeight, 72 / scheduler.HourHeight + scheduler.SnapMinutes / 30.0);
        window.Close();
    }

    [AvaloniaFact]
    public void The_keyboard_extends_the_selection_and_escape_drops_a_drag()
    {
        var (window, scheduler, selected) = Open(SchedulerViewMode.Year, new DateTime(2026, 1, 15));
        var day = new DateTime(2026, 1, 30);
        scheduler.Focus();
        scheduler.SelectedRange = new SchedulerRange(day, day.AddDays(1), true);

        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.Shift);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Shift);
        Assert.Equal(new SchedulerRange(day, day.AddDays(9), true), scheduler.SelectedRange);
        Assert.Empty(selected);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Single(selected);

        window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        var one = new SchedulerRange(day.AddDays(7), day.AddDays(8), true);
        Assert.Equal(one, scheduler.SelectedRange);

        window.MouseDown(DayPoint(window, scheduler, new DateTime(2026, 5, 4)), MouseButton.Left);
        window.MouseMove(DayPoint(window, scheduler, new DateTime(2026, 5, 8)));
        Assert.NotEqual(one, scheduler.ShownRange);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        window.MouseUp(DayPoint(window, scheduler, new DateTime(2026, 5, 8)), MouseButton.Left);
        Assert.Equal(one, scheduler.ShownRange);
        Assert.Single(selected);
        window.Close();
    }

    [AvaloniaFact]
    public void Shift_and_a_click_extend_the_selection()
    {
        var (window, scheduler, selected) = Open(SchedulerViewMode.Year, new DateTime(2026, 1, 15));
        var (a, b) = (new DateTime(2026, 6, 10), new DateTime(2026, 7, 2));

        Drag(window, DayPoint(window, scheduler, a), DayPoint(window, scheduler, a));
        var point = DayPoint(window, scheduler, b);
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.Shift);
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.Shift);

        Assert.Equal([new SchedulerRange(a, a.AddDays(1), true), new SchedulerRange(a, b.AddDays(1), true)], selected);
        window.Close();
    }

    [AvaloniaFact]
    public void The_switch_offers_the_year_only_when_asked()
    {
        var (window, scheduler, _) = Open(SchedulerViewMode.Month, new DateTime(2026, 1, 15));
        var control = scheduler.GetVisualDescendants().OfType<RiceSegmentedControl>().Single();
        Assert.Equal([RiceStrings.SchedulerMonth, RiceStrings.SchedulerWeek, RiceStrings.SchedulerDay], control.Items.Cast<string>());
        Assert.Equal(0, control.SelectedIndex);

        scheduler.AvailableViews = SchedulerViews.All;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(4, control.Items.Count);
        Assert.Equal(SchedulerViewMode.Month, scheduler.ViewMode);
        Assert.Equal(1, control.SelectedIndex);

        control.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(SchedulerViewMode.Year, scheduler.ViewMode);
        Assert.Equal("2026", scheduler.Title);
        Assert.Equal(12, scheduler.GetVisualDescendants().OfType<SchedulerMiniMonth>().Count());
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false, SchedulerViewMode.Day)]
    [InlineData(true, SchedulerViewMode.Year)]
    public void A_double_click_on_a_day_of_the_year_opens_it_unless_handled(bool handled, SchedulerViewMode expected)
    {
        var (window, scheduler, _) = Open(SchedulerViewMode.Year, new DateTime(2026, 1, 15));
        var day = new DateTime(2026, 8, 20);
        DateTime? activated = null;
        scheduler.DayActivated += (_, e) => (activated, e.Handled) = (e.Date, handled);
        var point = DayPoint(window, scheduler, day);

        for (var i = 0; i < 2; i++)
        {
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(day, activated);
        Assert.Equal(expected, scheduler.ViewMode);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_double_click_on_an_empty_day_asks_for_an_event(bool canSelect)
    {
        var (window, scheduler, _) = Open(SchedulerViewMode.Month, new DateTime(2026, 1, 15), canSelect);
        var asked = 0;
        scheduler.CreateEventRequested += (_, _) => asked++;
        var point = DayPoint(window, scheduler, new DateTime(2026, 1, 20));
        for (var i = 0; i < 2; i++)
        {
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }

        Assert.Equal(1, asked);
        window.Close();
    }

    [AvaloniaFact]
    public void Holidays_come_from_the_selector()
    {
        var (window, scheduler, _) = Open(SchedulerViewMode.Month, new DateTime(2026, 1, 15));
        var newYear = new DateTime(2026, 1, 1);
        scheduler.DayKindSelector = d => d == newYear ? SchedulerDayKind.Holiday : SchedulerDayKind.Normal;
        Dispatcher.UIThread.RunJobs();

        var cells = scheduler.GetVisualDescendants().OfType<RiceSchedulerDayCell>().ToList();
        Assert.Equal(newYear, Assert.Single(cells, c => c.Classes.Contains(":holiday")).Date);
        Assert.DoesNotContain(cells, c => c.Classes.Contains(":weekend"));
        window.Close();
    }

    [AvaloniaFact]
    public void The_year_opens_at_the_month_and_stays_there_when_the_events_change()
    {
        var (window, scheduler, _) = Open(SchedulerViewMode.Year, new DateTime(2026, 12, 15));
        window.Height = 500;
        scheduler.DisplayDate = new DateTime(2026, 12, 16);
        Dispatcher.UIThread.RunJobs();
        ScrollViewer Scroller() => scheduler.GetVisualDescendants().OfType<SchedulerMiniMonth>().First().FindAncestorOfType<ScrollViewer>()!;

        var offset = Scroller().Offset.Y;
        Assert.InRange(offset, Scroller().Extent.Height - Scroller().Viewport.Height - 13, double.MaxValue);

        scheduler.ItemsSource = new[] { new RiceCalendarEvent { Title = "New", Start = new DateTime(2026, 11, 2), End = new DateTime(2026, 11, 3) } };
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(offset, Scroller().Offset.Y);

        // Only as far as needed: what is in sight stays where it is.
        scheduler.DisplayDate = new DateTime(2026, 11, 2);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(offset, Scroller().Offset.Y);
        window.Close();
    }
}
