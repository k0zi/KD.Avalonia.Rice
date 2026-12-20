using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>The breadcrumb on screen: wrapping or one line, and segments that open a menu.</summary>
public class BreadcrumbViewTests
{
    private static readonly string[] LongPath =
        ["src", "Greenhouse.Cli", "Commands", "Irrigation", "Schedules", "WeeklyScheduleCommand.cs", "WeeklyScheduleCommand", "ExecuteAsync"];

    private static (Window Window, RiceBreadcrumb Crumbs) Show(RiceBreadcrumb crumbs, double width = 360)
    {
        var window = new Window { Width = width, Height = 200, Content = new StackPanel { Children = { crumbs } } };
        window.Show();
        Settle(window);
        return (window, crumbs);
    }

    private static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static List<RiceBreadcrumbItem> Segments(RiceBreadcrumb crumbs) =>
        crumbs.GetVisualDescendants().OfType<RiceBreadcrumbItem>().ToList();

    private static void Click(Window window, Control target)
    {
        var point = target.TranslatePoint(new Point(target.Bounds.Width - 8, target.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Settle(window);
    }

    [AvaloniaFact]
    public void A_long_path_wraps_by_default_and_stays_on_one_line_with_its_end_in_view_when_single_line()
    {
        var (window, crumbs) = Show(new RiceBreadcrumb { ItemsSource = LongPath });
        var rows = Segments(crumbs).Select(s => Math.Round(s.TranslatePoint(default, crumbs)!.Value.Y)).Distinct().Count();
        Assert.True(rows > 1, "wraps");

        crumbs.IsSingleLine = true;
        Settle(window);
        Assert.Contains(":single-line", crumbs.Classes);
        var segments = Segments(crumbs);
        Assert.Single(segments.Select(s => Math.Round(s.TranslatePoint(default, crumbs)!.Value.Y)).Distinct());
        Assert.True(crumbs.Bounds.Height < 40, "one row high");

        // the current location is in view, the start is cut
        var last = segments[^1];
        var lastEnd = last.TranslatePoint(new Point(last.Bounds.Width, 0), crumbs)!.Value.X;
        Assert.InRange(lastEnd, 0, crumbs.Bounds.Width + 0.5);
        Assert.True(segments[0].TranslatePoint(default, crumbs)!.Value.X < 0, "the first segment is scrolled out");
    }

    [AvaloniaFact]
    public void A_segment_with_a_menu_opens_it_instead_of_navigating_the_last_one_too()
    {
        var clicked = new List<int>();
        var siblings = new MenuFlyout { Items = { new MenuItem { Header = "OtherCommand" } } };
        var crumbs = new RiceBreadcrumb
        {
            Items =
            {
                new RiceBreadcrumbItem { Content = "src" },
                new RiceBreadcrumbItem { Content = "Commands", Flyout = siblings },
                new RiceBreadcrumbItem { Content = "Run" },
            },
        };
        crumbs.ItemClicked += (_, e) => clicked.Add(e.Index);
        var (window, _) = Show(crumbs, 600);
        var segments = Segments(crumbs);

        Click(window, segments[1]);
        Assert.True(siblings.IsOpen);
        Assert.Empty(clicked);
        siblings.Hide();

        Click(window, segments[0]);
        Assert.Equal([0], clicked);
        Click(window, segments[2]); // the current location, no menu: nothing
        Assert.Equal([0], clicked);
    }

    [AvaloniaFact]
    public void The_flyout_provider_gives_data_items_their_menus()
    {
        var asked = new List<object?>();
        MenuFlyout? opened = null;
        var crumbs = new RiceBreadcrumb
        {
            ItemsSource = new[] { "Greenhouse", "Irrigation", "Run" },
            IsSingleLine = true,
            FlyoutProvider = item =>
            {
                asked.Add(item);
                return opened = new MenuFlyout { Items = { new MenuItem { Header = "next to " + item } } };
            },
        };
        var (window, _) = Show(crumbs, 600);
        var segments = Segments(crumbs);
        Assert.All(segments, s => Assert.Contains(":has-menu", s.Classes));

        Click(window, segments[^1]); // the last one opens its menu too
        Assert.Equal(["Run"], asked);
        Assert.True(opened!.IsOpen);
    }
}
