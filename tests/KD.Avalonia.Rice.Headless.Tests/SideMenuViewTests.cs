using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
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

    private sealed class Settings : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public bool MenuCollapsed
        {
            get;
            set
            {
                if (field == value)
                    return;
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MenuCollapsed)));
            }
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_bound_menu_returns_to_its_state_after_icon_only(bool collapsed)
    {
        var settings = new Settings { MenuCollapsed = collapsed };
        var menu = new RiceSideMenu { DataContext = settings };
        menu.Bind(RiceSideMenu.IsCollapsedProperty, new Binding(nameof(Settings.MenuCollapsed)));
        var window = Show(menu);
        for (var i = 0; i < 2; i++)
        {
            menu.IsIconOnly = true;
            Assert.True(menu.IsCollapsed);
            menu.IsIconOnly = false;
            Assert.Equal(collapsed, menu.IsCollapsed);
            Assert.Equal(collapsed, settings.MenuCollapsed);
        }
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_state_set_while_icon_only_is_used_afterwards(bool collapsed)
    {
        var menu = new RiceSideMenu { IsCollapsed = !collapsed, IsIconOnly = true };
        menu.IsCollapsed = collapsed;
        menu.IsIconOnly = false;
        Assert.Equal(collapsed, menu.IsCollapsed);
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey)
    {
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void The_arrow_keys_pass_the_hidden_sub_items_of_an_icon_only_menu()
    {
        var home = new RiceSideMenuItem { Header = "Home" };
        var library = new RiceSideMenuItem { Header = "Library", IsExpanded = true, Items = { new RiceSideMenuItem { Header = "Music" } } };
        var off = new RiceSideMenuItem { Header = "Off", IsEnabled = false };
        var chat = new RiceSideMenuItem { Header = "Chat" };
        var menu = new RiceSideMenu { IsIconOnly = true, Items = { home, library, off, chat } };
        var window = Show(menu);
        menu.SelectedItem = home;
        home.Focus(NavigationMethod.Directional);

        Press(window, Key.Down, PhysicalKey.ArrowDown);
        Assert.True(library.IsFocused);
        Assert.Same(home, menu.SelectedItem);
        Press(window, Key.Down, PhysicalKey.ArrowDown);
        Assert.True(chat.IsFocused);
        Assert.Same(chat, menu.SelectedItem);
        Press(window, Key.Down, PhysicalKey.ArrowDown);
        Assert.True(chat.IsFocused);
        Press(window, Key.Up, PhysicalKey.ArrowUp);
        Assert.True(library.IsFocused);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter, PhysicalKey.Enter)]
    [InlineData(Key.Space, PhysicalKey.Space)]
    [InlineData(Key.Right, PhysicalKey.ArrowRight)]
    public void The_flyout_of_an_icon_only_menu_opens_from_the_keyboard(Key key, PhysicalKey physicalKey)
    {
        var library = new RiceSideMenuItem { Header = "Library", Items = { new RiceSideMenuItem { Header = "Music" } } };
        var window = Show(new RiceSideMenu { IsIconOnly = true, Items = { library } });
        library.Focus(NavigationMethod.Directional);
        OpenPresenter = null;
        Press(window, key, physicalKey);
        Assert.Equal("Music", Assert.Single(FlyoutItems(library)).Header);
        Assert.False(library.IsExpanded);
        window.Close();
    }

    [AvaloniaFact]
    public void The_flyout_shows_the_texts_of_the_menu_and_marks_the_selected_item()
    {
        var music = new RiceSideMenuItem { Header = "my_music" };
        var panel = new StackPanel { Children = { new Border(), new TextBlock { Text = "Movies" } } };
        var library = new RiceSideMenuItem { Header = "Library", Items = { music, new RiceSideMenuItem { Header = panel } } };
        var recent = new RiceSideMenuItem
        {
            Header = "Recent",
            ItemsSource = new[] { new Page("a_b") },
            DisplayMemberBinding = new Binding(nameof(Page.Title)) { StringFormat = "<{0}>" },
        };
        var menu = new RiceSideMenu { IsIconOnly = true, Items = { library, recent } };
        var window = Show(menu);

        Click(window, library);
        var items = FlyoutItems(library);
        Assert.Equal(["my__music", "Movies"], items.Select(i => i.Header));
        Assert.Equal(FontWeight.Normal, items[0].FontWeight);
        Choose(items[0]);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();

        Click(window, library);
        Assert.Equal([FontWeight.SemiBold, FontWeight.Normal], FlyoutItems(library).Select(i => i.FontWeight));
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();

        Click(window, recent);
        Assert.Contains(FlyoutItems(recent)[0].GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "<a_b>");
        window.Close();
    }

    [AvaloniaFact]
    public void The_click_of_a_flyout_item_reaches_the_menu()
    {
        var movies = new RiceSideMenuItem { Header = "Movies" };
        var library = new RiceSideMenuItem { Header = "Library", Items = { new RiceSideMenuItem { Header = "Videos", Items = { movies } } } };
        var menu = new RiceSideMenu { IsIconOnly = true, Items = { library } };
        var window = Show(menu);
        Click(window, library);
        var sources = new List<object?>();
        menu.AddHandler(RiceSideMenuItem.ClickEvent, (_, e) => sources.Add(e.Source));
        Choose(Assert.IsType<MenuItem>(Assert.Single(FlyoutItems(library)[0].Items)));
        Assert.Equal([movies], sources);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Controls_among_the_sub_items_stay_in_the_menu(bool shownBefore)
    {
        var caption = new TextBlock { Text = "Section" };
        var library = new RiceSideMenuItem
        {
            Header = "Library",
            IsExpanded = true,
            Items = { caption, new Separator(), new RiceSideMenuItem { Header = "Music" } },
        };
        var menu = new RiceSideMenu { IsIconOnly = !shownBefore, Items = { library } };
        var window = Show(menu);
        menu.IsIconOnly = true;
        Dispatcher.UIThread.RunJobs();

        Click(window, library);
        Assert.Equal(["Section", "Music"], FlyoutItems(library).Select(i => i.Header));
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        menu.IsIconOnly = false;
        Dispatcher.UIThread.RunJobs();
        Assert.True(caption.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void A_nested_data_item_chosen_in_the_flyout_is_shown_when_the_menu_opens()
    {
        var movies = new Page("Movies");
        var menu = new RiceSideMenu
        {
            IsIconOnly = true,
            ItemsSource = new[] { new Page("Library", new Page("Videos", movies)) },
            ItemTemplate = new FuncTreeDataTemplate<Page>((page, _) => new TextBlock { Text = page.Title }, page => page.Children),
        };
        var window = Show(menu);
        var library = (RiceSideMenuItem)menu.ContainerFromIndex(0)!;
        Click(window, library);
        Choose(Assert.IsType<MenuItem>(Assert.Single(FlyoutItems(library)[0].Items)));
        menu.IsIconOnly = false;
        Dispatcher.UIThread.RunJobs();

        var videos = (RiceSideMenuItem)library.ContainerFromIndex(0)!;
        Assert.True(videos.IsExpanded);
        Assert.True(videos.HasSelectedChild);
        Assert.True(((RiceSideMenuItem)videos.ContainerFromIndex(0)!).IsSelected);
        Assert.Same(movies, menu.SelectedItem);
        window.Close();
    }
}
