using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>The dock layout on screen: rows of tabs short of room, the keyboard, screen readers, maximize, busy panes,
/// titled tabs, sliding out on hover and closed panes kept on their strips.</summary>
public class DockLayoutViewTests
{
    private sealed class Ide
    {
        public required Window Window { get; init; }
        public required RiceDockLayout Layout { get; init; }
        public required RiceDockPane Explorer { get; init; }
        public required RiceDockPane Output { get; init; }
        public required RiceDockPane Errors { get; init; }
        public required List<RiceDockPane> Documents { get; init; }

        public RiceDockGroupView DocumentGroup => Groups().First(g => g.Node.IsDocument);

        public RiceDockGroupView GroupOf(RiceDockPane pane) => Groups().First(g => g.Node.Panes.Contains(pane));

        public IEnumerable<RiceDockGroupView> Groups() => Layout.GetVisualDescendants().OfType<RiceDockGroupView>();

        public IEnumerable<RiceDockTab> Tabs(RiceDockGroupView group) => group.GetVisualDescendants().OfType<RiceDockTab>();

        public IEnumerable<Button> StripButtons() =>
            Layout.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("rice-dock-strip"));

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static Ide Open(int documents = 3, double width = 1000, Action<RiceDockLayout>? setUp = null)
    {
        var explorer = new RiceDockPane { Name = "explorer", Header = "Explorer", Dock = DockSide.Left, Content = new TextBlock { Text = "files" } };
        var output = new RiceDockPane { Name = "output", Header = "Output", Dock = DockSide.Bottom, Group = "bottom", Size = 160 };
        var errors = new RiceDockPane { Name = "errors", Header = "Errors", Dock = DockSide.Bottom, Group = "bottom", Size = 160 };
        var docs = Enumerable.Range(1, documents)
            .Select(i => new RiceDockPane { Name = $"doc{i}", Header = $"Document number {i}.cs", Dock = DockSide.Document })
            .ToList();
        var layout = new RiceDockLayout();
        setUp?.Invoke(layout);
        layout.Children.Add(explorer);
        layout.Children.Add(output);
        layout.Children.Add(errors);
        foreach (var doc in docs)
            layout.Children.Add(doc);
        var window = new Window { Width = width, Height = 600, Content = layout };
        window.Show();
        var ide = new Ide { Window = window, Layout = layout, Explorer = explorer, Output = output, Errors = errors, Documents = docs };
        ide.Settle();
        return ide;
    }

    private static void Press(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers, Source = target });

    private static object? Focused(Ide ide) => ide.Window.FocusManager?.GetFocusedElement();

    // ---- Rows of tabs short of room ------------------------------------------------------------------------------

    [AvaloniaFact]
    public void A_row_of_tabs_with_room_hides_none_and_shows_no_button()
    {
        var ide = Open(documents: 2);

        Assert.Empty(ide.DocumentGroup.HiddenTabs());
        Assert.False(ide.DocumentGroup.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_TopHiddenTabs").IsVisible);
    }

    [AvaloniaFact]
    public void A_row_of_tabs_short_of_room_keeps_the_selected_tab_in_sight_and_lists_the_others()
    {
        var ide = Open(documents: 16, width: 800);
        var group = ide.DocumentGroup;
        var button = group.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_TopHiddenTabs");

        Assert.NotEmpty(group.HiddenTabs());
        Assert.True(button.IsVisible);

        // The last tab chosen scrolls into sight; the first ones go out of it.
        var last = ide.Documents[^1];
        ide.Layout.ActivatePane(last);
        ide.Settle();
        Assert.DoesNotContain(last, group.HiddenTabs());
        Assert.Contains(ide.Documents[0], group.HiddenTabs());

        // The list holds exactly the tabs out of sight, in their order.
        var hidden = group.HiddenTabs();
        group.ShowHiddenTabs();
        ide.Settle();
        var list = group.HiddenTabsList!;
        Assert.Equal(hidden, list.Items.Cast<ListBoxItem>().Select(i => i.Tag));

        // Typing narrows it; Enter shows the chosen tab and closes the list.
        group.HiddenTabsFilter!.Text = "number 2";
        Assert.Equal([ide.Documents[1]], list.Items.Cast<ListBoxItem>().Select(i => i.Tag));
        Press(group.HiddenTabsFilter, Key.Enter);
        ide.Settle();
        Assert.Equal(ide.Documents[1], ide.DocumentGroup.Node.Selected);
        Assert.Null(ide.DocumentGroup.HiddenTabsList);
        Assert.DoesNotContain(ide.Documents[1], ide.DocumentGroup.HiddenTabs());
    }

    // ---- Corners ----------------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public void Side_tool_windows_go_down_the_whole_height_on_an_ultrawide_layout_and_back()
    {
        var ide = Open(documents: 2, width: 1400);
        Assert.True(ide.GroupOf(ide.Output).Bounds.Width > ide.GroupOf(ide.Explorer).Bounds.Width); // declared: explorer first

        ide.Layout.EdgeArrangement = DockEdgeArrangement.BottomFullWidth;
        ide.Settle();
        var layout = ide.Layout.Bounds;
        Assert.True(ide.GroupOf(ide.Output).Bounds.Width > layout.Width - 20);       // the bottom across the whole width
        Assert.True(ide.GroupOf(ide.Explorer).Bounds.Height < layout.Height - 100); // the side above it

        ide.Layout.EdgeArrangement = DockEdgeArrangement.SidesFullHeight;
        ide.Settle();
        Assert.True(ide.GroupOf(ide.Explorer).Bounds.Height > layout.Height - 40);  // the side down the whole height
        Assert.True(ide.GroupOf(ide.Output).Bounds.Width < layout.Width - 150);     // the bottom between the sides
        Assert.InRange(ide.GroupOf(ide.Output).Bounds.Height, 140, 180);            // its size kept

        // a saved layout keeps the arrangement it was saved with only until it is shown: the setting wins
        var saved = ide.Layout.SaveLayout();
        ide.Layout.EdgeArrangement = DockEdgeArrangement.BottomFullWidth;
        Assert.True(ide.Layout.RestoreLayout(saved));
        ide.Settle();
        Assert.True(ide.GroupOf(ide.Output).Bounds.Width > layout.Width - 20);
    }

    // ---- Document tabs in a column ---------------------------------------------------------------------------------

    [AvaloniaFact]
    public void Document_tabs_stand_in_a_column_on_the_left_or_the_right_with_their_whole_names()
    {
        var ide = Open(documents: 20, width: 800, setUp: l => l.DocumentTabPlacement = DocumentTabPlacement.Left);
        var group = ide.DocumentGroup;
        var host = group.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_TopTabsHost");
        var tabs = ide.Tabs(group).ToList();

        Assert.Equal(Dock.Left, DockPanel.GetDock(host));
        Assert.Equal(200, host.Bounds.Width, 0.5);
        Assert.All(tabs, t => Assert.True(t.InColumn));
        Assert.True(tabs[1].Bounds.Top >= tabs[0].Bounds.Bottom - 0.5); // one under the other
        Assert.Equal(tabs[0].Bounds.Width, tabs[1].Bounds.Width, 0.5);   // as wide as the column
        Assert.Empty(group.HiddenTabs());                                // the column scrolls: no hidden tabs list
        Assert.False(group.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_TopHiddenTabs").IsVisible);

        // the last one chosen scrolls into sight in the column
        ide.Layout.ActivatePane(ide.Documents[^1]);
        ide.Settle();
        var scroll = group.GetVisualDescendants().OfType<ScrollViewer>().Single(v => v.Name == "PART_TopScroll");
        Assert.True(scroll.Offset.Y > 0);

        // on the right, then back on top in a row
        ide.Layout.DocumentTabPlacement = DocumentTabPlacement.Right;
        ide.Settle();
        host = ide.DocumentGroup.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_TopTabsHost");
        Assert.Equal(Dock.Right, DockPanel.GetDock(host));
        Assert.True(host.Bounds.Left > ide.DocumentGroup.Bounds.Width / 2);
        ide.Layout.DocumentTabPlacement = DocumentTabPlacement.Top;
        ide.Settle();
        tabs = ide.Tabs(ide.DocumentGroup).ToList();
        Assert.All(tabs, t => Assert.False(t.InColumn));
        Assert.Equal(tabs[0].Bounds.Top, tabs[1].Bounds.Top, 0.5); // side by side again
        Assert.NotEmpty(ide.DocumentGroup.HiddenTabs());

        // tool windows keep their tabs at their foot
        Assert.All(ide.Tabs(ide.GroupOf(ide.Output)), t => Assert.False(t.InColumn));
    }

    [AvaloniaFact]
    public void The_hidden_tabs_list_says_when_the_filter_leaves_none_and_up_and_down_move()
    {
        var ide = Open(documents: 16, width: 800);
        var group = ide.DocumentGroup;
        group.ShowHiddenTabs();
        ide.Settle();

        Press(group.HiddenTabsFilter!, Key.Down);
        Assert.Equal(1, group.HiddenTabsList!.SelectedIndex);
        Press(group.HiddenTabsFilter!, Key.Up);
        Assert.Equal(0, group.HiddenTabsList!.SelectedIndex);

        group.HiddenTabsFilter!.Text = "nothing like this";
        Assert.Equal(0, group.HiddenTabsList!.ItemCount);
        var panel = Assert.IsType<DockPanel>(group.HiddenTabsFlyout!.Content);
        Assert.Contains(panel.Children.OfType<TextBlock>(), t => t.Text == RiceStrings.DockNoTabsFound && t.IsVisible);

        Press(group.HiddenTabsFilter!, Key.Escape);
        ide.Settle();
        Assert.Null(group.HiddenTabsList);
    }

    [AvaloniaFact]
    public void The_wheel_scrolls_a_row_of_tabs_sideways()
    {
        var ide = Open(documents: 16, width: 800);
        var scroll = ide.DocumentGroup.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "PART_TopScroll");
        var at = scroll.TranslatePoint(new Point(40, scroll.Bounds.Height / 2), ide.Window)!.Value;

        ide.Window.MouseWheel(at, new Vector(0, -1));
        ide.Settle();

        Assert.True(scroll.Offset.X > 0);
        var scrolled = scroll.Offset.X;
        ide.Window.MouseWheel(at, new Vector(0, 1));
        ide.Settle();
        Assert.True(scroll.Offset.X < scrolled);
    }

    // ---- Keyboard and screen readers -----------------------------------------------------------------------------

    [AvaloniaFact]
    public void Arrows_home_and_end_go_along_the_tabs_and_delete_closes_one()
    {
        var ide = Open(documents: 3);
        var group = ide.DocumentGroup;
        ide.Layout.ActivatePane(ide.Documents[0]);
        ide.Settle();
        var first = ide.Tabs(group).Single(t => t.Pane == ide.Documents[0]);
        Assert.True(first.IsTabStop);
        Assert.All(ide.Tabs(group).Where(t => t != first), t => Assert.False(t.IsTabStop));
        first.Focus();

        Press(first, Key.Right);
        Assert.Equal(ide.Documents[1], group.Node.Selected);
        Assert.Equal(ide.Documents[1], (Focused(ide) as RiceDockTab)?.Pane);

        Press((RiceDockTab)Focused(ide)!, Key.End);
        Assert.Equal(ide.Documents[2], group.Node.Selected);
        Press((RiceDockTab)Focused(ide)!, Key.Right);
        Assert.Equal(ide.Documents[0], group.Node.Selected); // round the row
        Press((RiceDockTab)Focused(ide)!, Key.Home);
        Assert.Equal(ide.Documents[0], group.Node.Selected);

        Press((RiceDockTab)Focused(ide)!, Key.Delete);
        Assert.False(ide.Documents[0].IsOpen);
        Assert.Equal(group.Node.Selected, (Focused(ide) as RiceDockTab)?.Pane);

        Press((RiceDockTab)Focused(ide)!, Key.F4, KeyModifiers.Control);
        Assert.Single(group.Node.Panes);
    }

    [AvaloniaFact]
    public void A_tab_is_a_named_tab_item_in_a_named_row_of_tabs()
    {
        var ide = Open(documents: 2);
        var tab = ide.Tabs(ide.DocumentGroup).Single(t => t.IsSelected);

        var peer = ControlAutomationPeer.CreatePeerForElement(tab);
        Assert.Equal(AutomationControlType.TabItem, peer.GetAutomationControlType());
        Assert.Equal(tab.Pane.Header, peer.GetName());
        Assert.True(((ISelectionItemProvider)peer).IsSelected);

        var other = ide.Tabs(ide.DocumentGroup).Single(t => !t.IsSelected);
        ((ISelectionItemProvider)ControlAutomationPeer.CreatePeerForElement(other)).Select();
        Assert.Equal(other.Pane, ide.DocumentGroup.Node.Selected);

        // Choosing a tab draws the row again.
        var strip = (Control)ide.Tabs(ide.DocumentGroup).First().GetVisualParent()!;
        var stripPeer = ControlAutomationPeer.CreatePeerForElement(strip);
        Assert.Equal(AutomationControlType.Tab, stripPeer.GetAutomationControlType());
        Assert.Equal(RiceStrings.DockTabs, stripPeer.GetName());
    }

    [AvaloniaFact]
    public void The_strips_at_the_edges_are_named_regions()
    {
        var ide = Open();
        ide.Explorer.IsCollapsed = true;
        ide.Settle();

        var strip = (Control)ide.StripButtons().Single().GetVisualParent()!;
        var peer = ControlAutomationPeer.CreatePeerForElement(strip);
        Assert.Equal(AutomationLandmarkType.Region, peer.GetLandmarkType());
        Assert.Equal(string.Format(RiceStrings.DockStrip, RiceStrings.DockSideLeft), peer.GetName());
        Assert.Equal("Explorer", AutomationProperties.GetName(ide.StripButtons().Single()));
    }

    [AvaloniaFact]
    public void A_pane_s_tip_shows_on_its_tab_and_its_strip_button_and_follows_a_change()
    {
        var ide = Open();
        ToolTip.SetTip(ide.Output, "Output (Ctrl+Alt+O)");
        ide.Settle();
        Assert.Equal("Output (Ctrl+Alt+O)", ToolTip.GetTip(ide.Tabs(ide.GroupOf(ide.Output)).Single(t => t.Pane == ide.Output)));

        ide.Explorer.IsCollapsed = true;
        ide.Settle();
        Assert.Equal("Explorer", ToolTip.GetTip(ide.StripButtons().Single())); // no tip: its name
        ToolTip.SetTip(ide.Explorer, "Explorer (Ctrl+Shift+E)");
        ide.Settle();
        Assert.Equal("Explorer (Ctrl+Shift+E)", ToolTip.GetTip(ide.StripButtons().Single()));
    }

    // ---- Maximize -------------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public void A_maximized_group_fills_the_layout_and_is_not_saved()
    {
        var ide = Open();
        var saved = ide.Layout.SaveLayout();

        ide.Layout.MaximizePane(ide.Output);
        ide.Settle();

        Assert.Equal(ide.Output, ide.Layout.MaximizedPane);
        Assert.Equal([ide.GroupOf(ide.Output)], ide.Groups());
        Assert.Contains(":maximized", ide.GroupOf(ide.Output).Classes);
        Assert.Equal(saved, ide.Layout.SaveLayout());

        // Showing another group's pane gives the others their room back.
        ide.Layout.ActivatePane(ide.Explorer);
        ide.Settle();
        Assert.Null(ide.Layout.MaximizedPane);
        Assert.Equal(3, ide.Groups().Count());
        Assert.True(ide.Explorer.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void Closing_a_pane_or_restore_ends_the_maximized_group()
    {
        var ide = Open();
        ide.Layout.MaximizePane(ide.Output);
        ide.Layout.ClosePane(ide.Errors);
        ide.Settle();
        Assert.Null(ide.Layout.MaximizedPane);

        ide.Layout.MaximizePane(ide.Documents[0]);
        ide.Settle();
        Assert.Equal([ide.DocumentGroup], ide.Groups());
        ide.Layout.RestoreMaximized();
        ide.Settle();
        Assert.Equal(3, ide.Groups().Count());
    }

    [AvaloniaFact]
    public void A_double_click_on_the_title_maximizes_only_when_asked()
    {
        var ide = Open(setUp: l => l.MaximizeOnTitleDoubleClick = true);
        var title = ide.GroupOf(ide.Explorer).GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_TitleBar");
        var at = title.TranslatePoint(new Point(30, title.Bounds.Height / 2), ide.Window)!.Value;

        ide.Window.MouseDown(at, MouseButton.Left);
        ide.Window.MouseUp(at, MouseButton.Left);
        ide.Window.MouseDown(at, MouseButton.Left);
        ide.Window.MouseUp(at, MouseButton.Left);
        ide.Settle();

        Assert.Equal(ide.Explorer, ide.Layout.MaximizedPane);
        Assert.False(ide.Explorer.IsFloating);
    }

    // ---- Busy panes and titled tabs -------------------------------------------------------------------------------

    [AvaloniaFact]
    public void A_busy_pane_shows_a_spinner_on_its_title_its_tab_and_its_strip_button()
    {
        var ide = Open();
        ide.Output.IsBusy = true;
        ide.Settle();

        Assert.Contains(":busy", ide.GroupOf(ide.Output).Classes);
        Assert.Contains(":busy", ide.Tabs(ide.GroupOf(ide.Output)).Single(t => t.Pane == ide.Output).Classes);
        Assert.DoesNotContain(":busy", ide.Tabs(ide.GroupOf(ide.Output)).Single(t => t.Pane == ide.Errors).Classes);
        var title = ide.GroupOf(ide.Output).GetVisualDescendants().OfType<RiceSpinner>().Single(s => s.Name == "PART_Busy" && s.Width == 14);
        Assert.True(title.IsVisible);

        // Behind another tab it is still seen on its own tab, and on the strip while auto hidden.
        ide.Layout.ActivatePane(ide.Errors);
        ide.Settle();
        Assert.DoesNotContain(":busy", ide.GroupOf(ide.Output).Classes);
        Assert.Contains(":busy", ide.Tabs(ide.GroupOf(ide.Output)).Single(t => t.Pane == ide.Output).Classes);

        ide.Output.IsCollapsed = true;
        ide.Settle();
        var button = ide.StripButtons().Single(b => b.Tag == ide.Output);
        Assert.Single(button.GetLogicalDescendants().OfType<RiceSpinner>());

        ide.Output.IsBusy = false;
        ide.Settle();
        Assert.Empty(ide.StripButtons().Single(b => b.Tag == ide.Output).GetLogicalDescendants().OfType<RiceSpinner>());
    }

    [AvaloniaFact]
    public void Titled_tabs_name_a_lone_tool_window_at_its_foot()
    {
        var ide = Open();
        Assert.Empty(ide.Tabs(ide.GroupOf(ide.Explorer)));

        ide.Layout.AlwaysShowToolTabs = true;
        ide.Settle();

        var tab = Assert.Single(ide.Tabs(ide.GroupOf(ide.Explorer)));
        Assert.Equal(ide.Explorer, tab.Pane);
        Assert.Contains(":has-tabs", ide.GroupOf(ide.Explorer).Classes);
    }

    // ---- Auto hidden panes on hover -------------------------------------------------------------------------------

    [AvaloniaFact]
    public void Resting_on_a_strip_button_slides_the_pane_out_and_leaving_it_hides_it_again()
    {
        var ide = Open(setUp: l => l.OpenAutoHiddenOnHover = true);
        ide.Explorer.IsCollapsed = true;
        ide.Settle();

        ide.Layout.SimulateHover(ide.Explorer, onFlyout: false);
        ide.Layout.OnHoverElapsed();
        Assert.Equal(ide.Explorer, ide.Layout.FlyoutPane);

        // On the slid out pane it stays.
        ide.Layout.SimulateHover(null, onFlyout: true);
        ide.Layout.OnHoverElapsed();
        Assert.Equal(ide.Explorer, ide.Layout.FlyoutPane);

        ide.Layout.SimulateHover(null, onFlyout: false);
        ide.Layout.OnHoverElapsed();
        Assert.Null(ide.Layout.FlyoutPane);
    }

    [AvaloniaFact]
    public void A_pane_slid_out_by_a_click_stays_when_the_pointer_leaves_and_without_hover_nothing_slides_out()
    {
        var ide = Open(setUp: l => l.OpenAutoHiddenOnHover = true);
        ide.Explorer.IsCollapsed = true;
        ide.Settle();
        ide.StripButtons().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(ide.Explorer, ide.Layout.FlyoutPane);

        ide.Layout.SimulateHover(null, onFlyout: false);
        ide.Layout.OnHoverElapsed();
        Assert.Equal(ide.Explorer, ide.Layout.FlyoutPane);

        ide.Layout.OpenAutoHiddenOnHover = false;
        ide.StripButtons().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Null(ide.Layout.FlyoutPane);
        ide.Layout.SimulateHover(ide.Explorer, onFlyout: false);
        ide.Layout.OnHoverElapsed();
        Assert.Null(ide.Layout.FlyoutPane);
    }

    // ---- Closed panes -----------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public void A_closed_pane_keeps_a_button_on_its_strip_that_shows_it_again()
    {
        var ide = Open(setUp: l => l.KeepClosedPanesOnStrip = true);
        var opened = new List<RiceDockPane>();
        ide.Layout.PaneOpened += (_, e) => opened.Add(e.Pane);

        ide.Layout.ClosePane(ide.Explorer);
        ide.Settle();

        var button = Assert.Single(ide.StripButtons());
        Assert.Equal(ide.Explorer, button.Tag);
        Assert.Contains("closed", button.Classes);

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ide.Settle();
        Assert.True(ide.Explorer.IsOpen);
        Assert.Empty(ide.StripButtons());
        Assert.Equal([ide.Explorer], opened);
    }

    [AvaloniaFact]
    public void Without_keeping_them_closed_panes_leave_no_button_but_their_group_lists_them()
    {
        var ide = Open();
        ide.Layout.ClosePane(ide.Output);
        ide.Settle();

        Assert.Empty(ide.StripButtons());
        Assert.Equal([ide.Output], ide.Layout.ClosedPanesNear(ide.GroupOf(ide.Errors).Node));
        Assert.Empty(ide.Layout.ClosedPanesNear(ide.GroupOf(ide.Explorer).Node));
        Assert.Empty(ide.Layout.ClosedPanesNear(ide.DocumentGroup.Node));
    }

    [AvaloniaFact]
    public void A_closed_pane_keeps_its_side_in_a_saved_layout()
    {
        var ide = Open(setUp: l => l.KeepClosedPanesOnStrip = true);
        ide.Layout.ClosePane(ide.Output);
        var json = ide.Layout.SaveLayout();
        Assert.Contains("\"closedSides\"", json);

        var other = Open(setUp: l => l.KeepClosedPanesOnStrip = true);
        Assert.True(other.Layout.RestoreLayout(json));
        other.Settle();

        Assert.False(other.Output.IsOpen);
        var button = Assert.Single(other.StripButtons());
        Assert.Equal(other.Output, button.Tag);
        Assert.Equal(other.Layout.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "PART_BottomStrip"), button.GetVisualParent());
    }

    // ---- Panes declared closed, the tab in front -------------------------------------------------------------------

    [AvaloniaFact]
    public void A_pane_declared_closed_starts_closed_and_shows_in_the_group_of_its_kind()
    {
        RiceDockPane? problems = null;
        var ide = Open(setUp: layout =>
        {
            problems = new RiceDockPane { Name = "problems", Header = "Problems", Dock = DockSide.Bottom, Group = "bottom", StartsClosed = true };
            layout.Children.Add(problems);
        });
        Assert.False(problems!.IsOpen);
        Assert.Contains(problems, ide.Layout.ClosedPanes);
        Assert.DoesNotContain(ide.Groups(), g => g.Node.Panes.Contains(problems));

        problems.Show();
        ide.Settle();
        Assert.True(problems.IsOpen);
        Assert.Same(ide.GroupOf(ide.Output), ide.GroupOf(problems)); // with Output and Errors, not a group of its own
        Assert.True(problems.IsSelectedInGroup);

        ide.Layout.ResetLayout();
        ide.Settle();
        Assert.False(problems.IsOpen);
        Assert.False(problems.IsSelectedInGroup);
        Assert.True(ide.Output.IsOpen);
    }

    [AvaloniaFact]
    public void A_saved_layout_wins_over_starts_closed_and_one_that_does_not_know_the_pane_leaves_it_closed()
    {
        RiceDockPane? problems = null;
        var ide = Open(setUp: layout =>
        {
            problems = new RiceDockPane { Name = "problems", Header = "Problems", Dock = DockSide.Bottom, Group = "bottom", StartsClosed = true };
            layout.Children.Add(problems);
        });
        problems!.Show();
        ide.Settle();
        var withProblems = ide.Layout.SaveLayout();
        problems.Close();
        ide.Settle();

        Assert.True(ide.Layout.RestoreLayout(withProblems));
        ide.Settle();
        Assert.True(problems.IsOpen);

        // a layout saved before the pane existed
        var before = Open();
        var old = before.Layout.SaveLayout();
        Assert.True(ide.Layout.RestoreLayout(old));
        ide.Settle();
        Assert.False(problems.IsOpen);
    }

    [AvaloniaFact]
    public void Only_the_tab_in_front_is_selected_in_its_group()
    {
        var ide = Open();
        ide.Output.Show();
        ide.Settle();
        Assert.True(ide.Output.IsSelectedInGroup);
        Assert.False(ide.Errors.IsSelectedInGroup);

        ide.Errors.Show();
        ide.Settle();
        Assert.False(ide.Output.IsSelectedInGroup);
        Assert.True(ide.Errors.IsSelectedInGroup);

        ide.Errors.IsCollapsed = true; // auto hidden: on its strip, not a tab
        ide.Settle();
        Assert.False(ide.Errors.IsSelectedInGroup);
        Assert.True(ide.Output.IsSelectedInGroup);

        ide.Output.Close();
        ide.Settle();
        Assert.False(ide.Output.IsSelectedInGroup);
    }

    [AvaloniaFact]
    public void Hidden_tool_tabs_leave_the_title_of_the_pane_in_front_and_the_menu_switches_between_them()
    {
        var ide = Open(setUp: layout => layout.HideToolTabs = true);
        var bottom = ide.GroupOf(ide.Output);
        Assert.Same(bottom, ide.GroupOf(ide.Errors));
        Assert.Empty(ide.Tabs(bottom));
        Assert.DoesNotContain(":has-tabs", bottom.Classes);
        Assert.NotEmpty(ide.Tabs(ide.DocumentGroup)); // documents keep their tabs

        var menu = bottom.BuildMenu();
        var panes = menu.Items.OfType<MenuItem>().TakeWhile(i => i.ToggleType == MenuItemToggleType.Radio).ToList();
        Assert.Equal(["Output", "Errors"], panes.Select(i => i.Header));
        var front = ide.Output.IsSelectedInGroup ? "Output" : "Errors";
        Assert.Equal(front, panes.Single(i => i.IsChecked).Header);

        var other = panes.Single(i => !i.IsChecked);
        other.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        ide.Settle();
        Assert.Equal(other.Header, ide.Output.IsSelectedInGroup ? "Output" : "Errors");

        ide.Layout.HideToolTabs = false;
        ide.Settle();
        Assert.Equal(2, ide.Tabs(ide.GroupOf(ide.Output)).Count());
        Assert.DoesNotContain(ide.GroupOf(ide.Output).BuildMenu().Items.OfType<MenuItem>(), i => i.ToggleType == MenuItemToggleType.Radio);
    }
}
