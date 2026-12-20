using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using Material.Icons;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>The status bar: a path on the left, items on the right, the ones without room in a "…" menu.</summary>
public class StatusBarViewTests
{
    private static (Window Window, RiceStatusBar Bar, List<RiceStatusBarItem> Items) Show(double width)
    {
        var items = new List<RiceStatusBarItem>
        {
            new() { Name = "Branch", Content = "main", Icon = MaterialIconKind.SourceBranch, Priority = 2 },
            new() { Name = "Problems", Content = "2 errors", Kind = RiceStatusKind.Error, Priority = 3 },
            new() { Name = "Caret", Content = "16:6", Priority = 5 },
            new() { Name = "LineEnding", Content = "LF", Priority = 1 },
            new() { Name = "Encoding", Content = "UTF-8", Priority = 1 },
            new() { Name = "Indent", Content = "4 spaces, from .editorconfig" },
            new() { Name = "Language", Content = "C#", Priority = 4 },
        };
        var bar = new RiceStatusBar { Content = new TextBlock { Text = "src › Greenhouse.Cli › Program.cs" } };
        foreach (var item in items)
            bar.Items.Add(item);
        var window = new Window { Width = width, Height = 200, Content = new DockPanel { Children = { bar, new Panel() } } };
        DockPanel.SetDock(bar, Dock.Bottom);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        return (window, bar, items);
    }

    private static Button More(RiceStatusBar bar) => bar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_OverflowButton");

    [AvaloniaFact]
    public void With_room_every_item_shows_in_order_after_the_left_content_and_no_menu_button()
    {
        var (_, bar, items) = Show(1400);
        Assert.Empty(bar.OverflowItems);
        Assert.False(More(bar).IsVisible);
        var xs = items.Select(i => i.TranslatePoint(default, bar)!.Value.X).ToList();
        Assert.Equal(xs.OrderBy(x => x), xs);
        var path = (TextBlock)bar.Content!;
        Assert.True(path.TranslatePoint(default, bar)!.Value.X < xs[0]);
        Assert.Contains(":error", items[1].Classes);
    }

    [AvaloniaFact]
    public void Short_of_room_the_lowest_priority_items_leave_for_the_menu_which_clicks_them()
    {
        var (window, bar, items) = Show(330);
        Assert.NotEmpty(bar.OverflowItems);
        Assert.True(More(bar).IsVisible);
        // the lowest first: Indent (0), then Encoding and LineEnding (1, the later first)
        Assert.Equal("Indent", bar.OverflowItems[0].Name);
        Assert.DoesNotContain(items.Single(i => i.Name == "Caret"), bar.OverflowItems); // the highest stays
        Assert.All(bar.OverflowItems, i => Assert.Equal(0, i.Bounds.Width));

        var clicked = new List<string>();
        foreach (var item in items)
            item.Click += (_, _) => clicked.Add(item.Name!);
        var menu = bar.BuildOverflowMenu();
        var entry = menu.Items.OfType<MenuItem>().First();
        Assert.Equal("4 spaces, from .editorconfig", entry.Header);
        entry.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(["Indent"], clicked);

        window.Width = 1400;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Empty(bar.OverflowItems);
        Assert.False(More(bar).IsVisible);
    }

    [AvaloniaFact]
    public void A_highlighted_bar_takes_the_accent_color()
    {
        var (window, bar, _) = Show(800);
        bar.IsHighlighted = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(":highlighted", bar.Classes);
        Assert.True(window.TryFindResource("RiceAccentBrush", window.ActualThemeVariant, out var accent));
        Assert.Equal(((global::Avalonia.Media.ISolidColorBrush)accent!).Color, ((global::Avalonia.Media.ISolidColorBrush)bar.Background!).Color);
    }
}
