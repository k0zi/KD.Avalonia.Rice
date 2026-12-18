using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Headless.Tests;

public class SideMenuViewTests
{
    private sealed record Page(string Title, params Page[] Children)
    {
        public override string ToString() => Title;
    }

    private static Window Show(RiceSideMenu menu)
    {
        var window = new Window { Width = 600, Height = 400, Content = new DockPanel { Children = { menu, new Panel() } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void Click(Window window, Visual target)
    {
        var point = target.TranslatePoint(new Point(20, 20), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    // The entries of the open flyout (it is a popup of its own or in the overlay layer of the window).
    private static List<MenuItem> FlyoutItems(Control parent)
    {
        var presenter = TopLevel.GetTopLevel(parent)!.GetVisualDescendants().OfType<MenuFlyoutPresenter>().FirstOrDefault()
                        ?? OpenPresenter;
        return presenter?.Items.OfType<MenuItem>().ToList() ?? [];
    }

    private static MenuFlyoutPresenter? OpenPresenter;

    static SideMenuViewTests() =>
        Control.LoadedEvent.AddClassHandler<MenuFlyoutPresenter>((presenter, _) => OpenPresenter = presenter);

    private static void Choose(MenuItem item)
    {
        item.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static T Part<T>(Visual root, string name) where T : Control =>
        root.GetVisualDescendants().OfType<T>().First(c => c.Name == name);

    [AvaloniaFact]
    public void The_window_background_shows_behind_the_menu_and_the_activity_bar()
    {
        var menu = new RiceSideMenu { Items = { new RiceSideMenuItem { Header = "Home" } } };
        var bar = new RiceActivityBar { Items = { new RiceActivityBarItem { Header = "Search" } } };
        var window = new RiceWindow { Content = new DockPanel { Children = { menu, bar } }, Material = RiceWindowMaterial.Gradient };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, ((ISolidColorBrush)menu.Background!).Color.A);
        Assert.Equal(0, ((ISolidColorBrush)bar.Background!).Color.A);
        window.Material = RiceWindowMaterial.Solid;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, ((ISolidColorBrush)menu.Background!).Color.A);
        Assert.Equal(0, ((ISolidColorBrush)bar.Background!).Color.A);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_menu_that_starts_collapsed_has_its_collapsed_width_at_once(bool iconOnly)
    {
        var menu = new RiceSideMenu { Items = { new RiceSideMenuItem { Header = "Home" } } };
        if (iconOnly)
            menu.IsIconOnly = true;
        else
            menu.IsCollapsed = true;
        var window = Show(menu);
        Assert.Equal(menu.CollapsedWidth, menu.Bounds.Width);
        window.Close();
    }

    [AvaloniaFact]
    public void An_icon_only_menu_cannot_be_opened_and_returns_to_its_state_afterwards()
    {
        var menu = new RiceSideMenu { Header = "App", Items = { new RiceSideMenuItem { Header = "Home" } } };
        var window = Show(menu);
        Assert.True(Part<Button>(menu, "PART_CollapseButton").IsVisible);

        menu.IsIconOnly = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(menu.IsCollapsed);
        Assert.True(((RiceSideMenuItem)menu.Items[0]!).IsCollapsed);
        Assert.False(Part<Button>(menu, "PART_CollapseButton").IsVisible);
        Assert.False(Part<Control>(menu, "PART_HeaderPresenter").IsVisible);

        menu.ToggleCollapsed();
        Assert.True(menu.IsCollapsed);
        menu.IsCollapsed = false;
        Assert.True(menu.IsCollapsed);

        menu.IsIconOnly = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(menu.IsCollapsed);
        Assert.True(Part<Button>(menu, "PART_CollapseButton").IsVisible);
        Assert.True(Part<Control>(menu, "PART_HeaderPresenter").IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void The_sub_items_of_an_icon_only_menu_open_in_a_flyout()
    {
        var clicks = 0;
        var music = new RiceSideMenuItem { Header = "Music", Icon = "♫" };
        music.Click += (_, _) => clicks++;
        var movies = new RiceSideMenuItem { Header = new TextBlock { Text = "Movies" } };
        var library = new RiceSideMenuItem
        {
            Header = "Library",
            Items = { music, new RiceSideMenuItem { Header = "Videos", Items = { movies } }, new RiceSideMenuItem { Header = "Off", IsEnabled = false } },
        };
        var menu = new RiceSideMenu { IsIconOnly = true, Items = { library } };
        var window = Show(menu);

        Click(window, library);
        var items = FlyoutItems(library);
        Assert.Equal(["Music", "Videos", "Off"], items.Select(i => i.Header));
        Assert.False(items[2].IsEnabled);
        Assert.True(menu.IsCollapsed);
        Assert.Null(menu.SelectedItem);

        Choose(items[0]);
        Assert.Same(music, menu.SelectedItem);
        Assert.Equal(1, clicks);
        Assert.True(library.HasSelectedChild);

        var nested = Assert.IsType<MenuItem>(Assert.Single(items[1].Items));
        Assert.Equal("Movies", nested.Header);
        Choose(nested);
        Assert.Same(movies, menu.SelectedItem);
        Assert.True(library.HasSelectedChild);
        window.Close();
    }

    [AvaloniaFact]
    public void Data_sub_items_of_an_icon_only_menu_open_in_a_flyout()
    {
        var movies = new Page("Movies");
        var library = new Page("Library", new Page("Music"), new Page("Videos", movies));
        var menu = new RiceSideMenu
        {
            IsIconOnly = true,
            ItemsSource = new ObservableCollection<Page> { new("Home"), library },
            ItemTemplate = new FuncTreeDataTemplate<Page>((page, _) => new TextBlock { Text = page.Title }, page => page.Children),
        };
        var window = Show(menu);
        var container = (RiceSideMenuItem)menu.ContainerFromIndex(1)!;

        Click(window, container);
        var items = FlyoutItems(container);
        Assert.Equal(library.Children, items.Select(i => i.Header));
        Choose(Assert.IsType<MenuItem>(Assert.Single(items[1].Items)));
        Assert.Same(movies, menu.SelectedItem);
        Assert.True(container.HasSelectedChild);
        window.Close();
    }
}
