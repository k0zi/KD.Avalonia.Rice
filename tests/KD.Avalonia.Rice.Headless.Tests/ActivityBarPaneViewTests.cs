using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using Material.Icons;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>Activity bar items bound to tool windows of a dock layout: the stripes of an IDE.</summary>
public class ActivityBarPaneViewTests
{
    private sealed record Ide(Window Window, RiceActivityBar Bar, RiceDockLayout Layout, RiceDockPane Output, RiceDockPane Terminal, RiceDockPane Database,
        RiceActivityBarItem OutputItem, RiceActivityBarItem TerminalItem, RiceActivityBarItem DatabaseItem)
    {
        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static Ide Open()
    {
        var output = new RiceDockPane { Name = "output", Header = "Output", Icon = MaterialIconKind.Console, Dock = DockSide.Bottom, Group = "bottom" };
        var terminal = new RiceDockPane { Name = "terminal", Header = "Terminal", Icon = MaterialIconKind.Console, Dock = DockSide.Bottom, Group = "bottom" };
        var database = new RiceDockPane { Name = "database", Header = "Database", Icon = MaterialIconKind.Database, Dock = DockSide.Right, StartsClosed = true };
        var layout = new RiceDockLayout();
        layout.Children.Add(output);
        layout.Children.Add(terminal);
        layout.Children.Add(database);
        layout.Children.Add(new RiceDockPane { Name = "doc", Header = "Program.cs", Dock = DockSide.Document });

        var outputItem = new RiceActivityBarItem { Pane = output };
        var terminalItem = new RiceActivityBarItem { Pane = terminal, Header = "Terminal (Alt+F12)" };
        var databaseItem = new RiceActivityBarItem { Pane = database };
        var explorer = new RiceActivityBarItem { Header = "Explorer", Icon = MaterialIconKind.FileMultipleOutline };
        var bar = new RiceActivityBar
        {
            Items = { explorer, new RiceActivityBarSeparator(), outputItem },
            Footer = new StackPanel { Children = { terminalItem, new RiceActivityBarSeparator() } },
        };
        var right = new RiceActivityBar { Side = Dock.Right, Header = new StackPanel { Children = { databaseItem } } };
        DockPanel.SetDock(bar, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);
        var window = new Window { Width = 1000, Height = 600, Content = new DockPanel { Children = { bar, right, layout } } };
        window.Show();
        var ide = new Ide(window, bar, layout, output, terminal, database, outputItem, terminalItem, databaseItem);
        ide.Settle();
        return ide;
    }

    private static void Click(Ide ide, Visual target)
    {
        var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), ide.Window)!.Value;
        ide.Window.MouseMove(point);
        ide.Window.MouseDown(point, MouseButton.Left);
        ide.Window.MouseUp(point, MouseButton.Left);
        ide.Settle();
    }

    [AvaloniaFact]
    public void An_item_takes_its_panes_icon_and_header_unless_it_has_its_own()
    {
        var ide = Open();
        Assert.Equal("Output", ide.OutputItem.Header);
        Assert.Equal(MaterialIconKind.Console, ide.OutputItem.Icon);
        Assert.Equal("Terminal (Alt+F12)", ide.TerminalItem.Header);
        Assert.Equal("Database", ToolTip.GetTip(ide.DatabaseItem));
    }

    [AvaloniaFact]
    public void A_click_shows_the_pane_brings_it_forward_and_hides_it_when_it_is_in_front()
    {
        var ide = Open();
        Assert.False(ide.Database.IsOpen);
        Assert.DoesNotContain(":open", ide.DatabaseItem.Classes);

        Click(ide, ide.DatabaseItem);
        Assert.True(ide.Database.IsOpen);
        Assert.True(((IPseudoClasses)ide.DatabaseItem.Classes).Contains(":open"));

        // Output and Terminal are tabs of one group: only the one in front is lit
        Click(ide, ide.TerminalItem);
        Assert.True(ide.Terminal.IsSelectedInGroup);
        Assert.True(ide.TerminalItem.Classes.Contains(":open"));
        Assert.False(ide.OutputItem.Classes.Contains(":open"));

        Click(ide, ide.OutputItem); // behind Terminal: comes forward, stays open
        Assert.True(ide.Output.IsSelectedInGroup);
        Assert.True(ide.Terminal.IsOpen);
        Assert.False(ide.TerminalItem.Classes.Contains(":open"));
        Assert.Null(ide.Bar.SelectedItem); // a pane's item is not selected by the bar

        Click(ide, ide.OutputItem); // in front: closes
        Assert.False(ide.Output.IsOpen);
        Assert.False(ide.OutputItem.Classes.Contains(":open"));
    }

    [AvaloniaFact]
    public void Enter_on_a_pane_item_works_it_without_selecting_it()
    {
        var ide = Open();
        ide.OutputItem.Focus();
        ide.OutputItem.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = ide.OutputItem });
        ide.Settle();
        Assert.Null(ide.Bar.SelectedItem);
        Assert.False(ide.Output.IsOpen); // it was in front
    }

    [AvaloniaFact]
    public void Separators_are_not_items_and_the_palette_lists_the_pane_items()
    {
        var ide = Open();
        var separator = ide.Bar.GetVisualDescendants().OfType<RiceActivityBarSeparator>().First();
        Assert.False(separator.Focusable);
        Assert.DoesNotContain(ide.Bar.GetVisualDescendants().OfType<RiceActivityBarItem>(), i => i.Content is RiceActivityBarSeparator);
        ide.Bar.SelectedIndex = 1; // the separator
        Assert.NotEqual(separator, ide.Bar.ContainerFromIndex(1) is RiceActivityBarItem item ? item.Content : null);

        var commands = ide.Bar.GetNavigationCommands().ToList();
        Assert.Equal(["Explorer", "Output", "Terminal (Alt+F12)"], commands.Select(c => c.Title));
        commands.Single(c => c.Title == "Terminal (Alt+F12)").Invoke();
        ide.Settle();
        Assert.True(ide.Terminal.IsSelectedInGroup);
        Assert.Equal("Database", Assert.Single(ide.Window.GetVisualDescendants().OfType<RiceActivityBar>().Last().GetNavigationCommands()).Title);
    }
}
