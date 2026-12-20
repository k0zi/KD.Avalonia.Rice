using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>The window's title bar: the title text that can be hidden, the content beside it and the content on the right.</summary>
public class TitleBarViewTests
{
    private static RiceWindow Show(RiceWindow window)
    {
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return window;
    }

    private static RiceTitleBar Bar(RiceWindow window) => window.GetVisualDescendants().OfType<RiceTitleBar>().Single();

    private static TextBlock TitleText(RiceWindow window) => Bar(window).FindControl<TextBlock>("TitleText")!;

    [AvaloniaFact]
    public void The_title_text_shows_unless_turned_off_and_the_window_keeps_its_title()
    {
        var window = Show(new RiceWindow { Title = "Notes – Demo", Width = 800, Height = 400 });
        Assert.True(TitleText(window).IsVisible);
        Assert.Equal("Notes – Demo", TitleText(window).Text);

        window.ShowTitle = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(TitleText(window).IsVisible);
        Assert.Equal("Notes – Demo", window.Title);
    }

    [AvaloniaFact]
    public void The_right_content_stands_before_the_buttons_and_keeps_its_width_when_the_bar_is_narrow()
    {
        var right = new Border { Width = 220, Height = 20, Name = "Toolbar" };
        var left = new Border { Width = 900, Height = 20, Name = "Wide" };
        var window = Show(new RiceWindow
        {
            Title = "Demo",
            Width = 640,
            Height = 300,
            TitleBarContent = left,
            TitleBarRightContent = right,
        });

        Assert.Equal(220, right.Bounds.Width);
        var bar = Bar(window);
        var rightEdge = right.TranslatePoint(new Point(right.Bounds.Width, 0), bar)!.Value.X;
        var close = bar.FindControl<Button>("CloseButton")!;
        var buttons = close.GetVisualParent<StackPanel>()!;
        var buttonsStart = buttons.TranslatePoint(default, bar)!.Value.X;
        Assert.True(rightEdge <= buttonsStart + 0.5, $"{rightEdge} > {buttonsStart}");
        Assert.True(rightEdge >= buttonsStart - 1, "right after the buttons, not elsewhere");

        // the left content is cut, never drawn over the right one
        var presenter = bar.FindControl<ContentPresenter>("ContentPresenter")!;
        Assert.True(presenter.ClipToBounds);
        var presenterEnd = presenter.TranslatePoint(new Point(presenter.Bounds.Width, 0), bar)!.Value.X;
        var rightStart = right.TranslatePoint(default, bar)!.Value.X;
        Assert.True(presenterEnd <= rightStart + 0.5, $"{presenterEnd} > {rightStart}");
    }

    [AvaloniaFact]
    public void Without_right_content_nothing_takes_its_place()
    {
        var window = Show(new RiceWindow { Title = "Demo", Width = 640, Height = 300 });
        Assert.False(Bar(window).FindControl<ContentPresenter>("RightContentPresenter")!.IsVisible);
    }

    [AvaloniaFact]
    public void Title_bar_toolbars_get_flat_buttons_with_colored_icons_and_borderless_drop_downs()
    {
        var run = new Button { Classes = { "rice-titlebar-tool", "success" }, Content = new Material.Icons.Avalonia.MaterialIcon { Kind = Material.Icons.MaterialIconKind.Play } };
        var stop = new Button { Classes = { "rice-titlebar-tool", "danger" }, Content = new Material.Icons.Avalonia.MaterialIcon { Kind = Material.Icons.MaterialIconKind.Stop } };
        var configuration = new ComboBox { Classes = { "rice-titlebar" }, ItemsSource = new[] { "Debug", "Release" }, SelectedIndex = 0 };
        var window = Show(new RiceWindow
        {
            Title = "Demo",
            Width = 800,
            Height = 300,
            TitleBarRightContent = new StackPanel { Orientation = Orientation.Horizontal, Children = { configuration, run, stop } },
        });

        Assert.Equal(new Thickness(0), run.BorderThickness);
        Assert.Equal(28, run.Height);
        Assert.True(window.TryFindResource("RiceSuccessBrush", window.ActualThemeVariant, out var runBrush));
        Assert.Equal(((global::Avalonia.Media.ISolidColorBrush)runBrush!).Color, ((global::Avalonia.Media.ISolidColorBrush)((Material.Icons.Avalonia.MaterialIcon)run.Content!).Foreground!).Color);
        Assert.True(window.TryFindResource("RiceDangerBrush", window.ActualThemeVariant, out var stopBrush));
        Assert.Equal(((global::Avalonia.Media.ISolidColorBrush)stopBrush!).Color, ((global::Avalonia.Media.ISolidColorBrush)((Material.Icons.Avalonia.MaterialIcon)stop.Content!).Foreground!).Color);
        Assert.Equal(new Thickness(0), configuration.BorderThickness);
        Assert.Equal(28, configuration.Height);
        Assert.Equal(global::Avalonia.Media.Brushes.Transparent, configuration.Background);
    }
}
