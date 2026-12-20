using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// A tab group of a <see cref="RiceDockLayout"/> on screen: the title bar of the selected pane (tool windows), the
/// tabs (on top for documents, at the bottom for two or more tool windows, or for one with
/// <see cref="RiceDockLayout.AlwaysShowToolTabs"/>) and the selected pane.
/// Dragging the title moves the whole group, dragging a tab only its pane (along the tabs it reorders them).
/// A row of tabs wider than its room scrolls with the mouse wheel, keeps the selected tab in sight and ends in a
/// button that lists the tabs out of sight (typing filters them).
/// Pseudo classes: <c>:document</c>, <c>:floating</c>, <c>:flyout</c> (slid out from an auto hide strip),
/// <c>:has-tabs</c>, <c>:empty</c>, <c>:busy</c> (the selected pane is <see cref="RiceDockPane.IsBusy"/>),
/// <c>:maximized</c>.
/// </summary>
public class RiceDockGroupView : TemplatedControl
{
    public static readonly StyledProperty<object?> TitleProperty =
        AvaloniaProperty.Register<RiceDockGroupView, object?>(nameof(Title));

    public static readonly StyledProperty<object?> TitleIconProperty =
        AvaloniaProperty.Register<RiceDockGroupView, object?>(nameof(TitleIcon));

    public static readonly StyledProperty<bool> CanCloseProperty =
        AvaloniaProperty.Register<RiceDockGroupView, bool>(nameof(CanClose));

    public static readonly StyledProperty<bool> CanCollapseProperty =
        AvaloniaProperty.Register<RiceDockGroupView, bool>(nameof(CanCollapse));

    public static readonly StyledProperty<object?> EmptyContentProperty =
        AvaloniaProperty.Register<RiceDockGroupView, object?>(nameof(EmptyContent));

    internal enum ViewMode
    {
        Docked,
        Floating,
        Flyout,
    }

    private const double DragThreshold = 6;
    // How far a notch of the mouse wheel scrolls a row of tabs sideways.
    private const double WheelStep = 48;

    private Panel? _paneHost;
    private Panel? _topTabs;
    private Panel? _bottomTabs;
    private ScrollViewer? _topScroll;
    private ScrollViewer? _bottomScroll;
    private Button? _topHiddenButton;
    private Button? _bottomHiddenButton;
    private bool _bringIntoViewPending;
    private Border? _topTabsHost;
    private Control? _titleBar;
    private Decorator? _actionsHost;
    private Decorator? _emptyHost;
    private Point? _pressPoint;
    private IReadOnlyList<RiceDockPane>? _pressedPanes;
    private RiceDockTab? _pressedTab;
    private bool _reordering;
    private bool _dragging;

    internal RiceDockGroupView(RiceDockLayout layout, DockGroupNode node, ViewMode mode)
    {
        Layout = layout;
        Node = node;
        Mode = mode;
        PseudoClasses.Set(":document", node.IsDocument);
        PseudoClasses.Set(":floating", mode == ViewMode.Floating);
        PseudoClasses.Set(":flyout", mode == ViewMode.Flyout);
    }

    internal RiceDockLayout Layout { get; }

    internal DockGroupNode Node { get; }

    internal ViewMode Mode { get; }

    public object? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public object? TitleIcon
    {
        get => GetValue(TitleIconProperty);
        set => SetValue(TitleIconProperty, value);
    }

    public bool CanClose
    {
        get => GetValue(CanCloseProperty);
        set => SetValue(CanCloseProperty, value);
    }

    public bool CanCollapse
    {
        get => GetValue(CanCollapseProperty);
        set => SetValue(CanCollapseProperty, value);
    }

    /// <summary>Shown by an empty document group (the layout's <see cref="RiceDockLayout.EmptyContent"/>).</summary>
    public object? EmptyContent
    {
        get => GetValue(EmptyContentProperty);
        set => SetValue(EmptyContentProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceDockGroupView);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _paneHost = e.NameScope.Find<Panel>("PART_PaneHost");
        _topTabs = e.NameScope.Find<Panel>("PART_TopTabs");
        _topTabsHost = e.NameScope.Find<Border>("PART_TopTabsHost");
        _bottomTabs = e.NameScope.Find<Panel>("PART_BottomTabs");
        _topScroll = e.NameScope.Find<ScrollViewer>("PART_TopScroll");
        _bottomScroll = e.NameScope.Find<ScrollViewer>("PART_BottomScroll");
        _topHiddenButton = e.NameScope.Find<Button>("PART_TopHiddenTabs");
        _bottomHiddenButton = e.NameScope.Find<Button>("PART_BottomHiddenTabs");
        WireStrip(_topTabs, _topScroll, _topHiddenButton);
        WireStrip(_bottomTabs, _bottomScroll, _bottomHiddenButton);
        if (e.NameScope.Find<Control>("PART_BottomTabsHost") is { } bottomHost)
            bottomHost.ContextRequested += OnTabStripContextRequested;
        if (e.NameScope.Find<Control>("PART_Busy") is { } busy)
            AutomationProperties.SetName(busy, RiceStrings.DockBusy);
        _titleBar = e.NameScope.Find<Control>("PART_TitleBar");
        _actionsHost = e.NameScope.Find<Decorator>("PART_TitleActions");
        _emptyHost = e.NameScope.Find<Decorator>("PART_Empty");
        Wire(e, "PART_CloseButton", RiceStrings.DockClose, () => { if (Node.Selected is { } p) Layout.ClosePane(p); });
        Wire(e, "PART_PinButton", Mode == ViewMode.Flyout ? RiceStrings.DockPin : RiceStrings.DockAutoHide, OnPinClick);
        Wire(e, "PART_MenuButton", RiceStrings.DockOptions, null);
        if (e.NameScope.Find<Button>("PART_MenuButton") is { } menu)
            menu.Click += (_, _) => ShowMenu(menu);
        Refresh();
    }

    private static void Wire(TemplateAppliedEventArgs e, string name, string tip, Action? action)
    {
        if (e.NameScope.Find<Button>(name) is not { } button)
            return;
        ToolTip.SetTip(button, tip);
        AutomationProperties.SetName(button, tip);
        if (action is not null)
            button.Click += (_, _) => action();
    }

    private void WireStrip(Panel? strip, ScrollViewer? scroll, Button? hiddenButton)
    {
        if (strip is not null)
        {
            AutomationProperties.SetName(strip, RiceStrings.DockTabs);
            AutomationProperties.SetControlTypeOverride(strip, AutomationControlType.Tab);
            AutomationProperties.SetAccessibilityView(strip, AccessibilityView.Control);
        }
        if (scroll is not null)
        {
            scroll.AddHandler(PointerWheelChangedEvent, OnStripWheel, RoutingStrategies.Tunnel);
            scroll.ScrollChanged += (_, _) => UpdateHiddenTabsButtons();
        }
        if (hiddenButton is not null)
        {
            ToolTip.SetTip(hiddenButton, RiceStrings.DockHiddenTabs);
            AutomationProperties.SetName(hiddenButton, RiceStrings.DockHiddenTabs);
            hiddenButton.Click += (_, _) => ShowHiddenTabs(hiddenButton);
        }
    }

    // The wheel scrolls a row of tabs sideways, as there is nothing to scroll up and down (a column scrolls as usual).
    private static void OnStripWheel(object? sender, PointerWheelEventArgs e)
    {
        if (sender is not ScrollViewer scroll || e.Delta.Y == 0 || scroll.Extent.Width <= scroll.Viewport.Width
            || scroll.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled)
            return;
        var most = scroll.Extent.Width - scroll.Viewport.Width;
        scroll.Offset = scroll.Offset.WithX(Math.Clamp(scroll.Offset.X - (e.Delta.Y * WheelStep), 0, most));
        e.Handled = true;
    }

    private void OnPinClick()
    {
        if (Mode == ViewMode.Flyout)
        {
            foreach (var pane in Node.Panes.ToList())
                pane.IsCollapsed = false;
        }
        else
            Layout.AutoHideGroup(Node);
    }

    internal void SetActive(bool active) => PseudoClasses.Set(":active", active);

    /// <summary>Brings the panes, tabs and title in line with the node.</summary>
    internal void Refresh()
    {
        var selected = Node.Selected;
        if (_paneHost is not null)
        {
            foreach (var stale in _paneHost.Children.OfType<RiceDockPane>().Where(p => !Node.Panes.Contains(p)).ToList())
                _paneHost.Children.Remove(stale);
            foreach (var pane in Node.Panes)
            {
                if (pane.Parent != _paneHost)
                {
                    RiceDockLayout.Detach(pane);
                    _paneHost.Children.Add(pane);
                }
                pane.IsVisible = pane == selected;
                pane.IsSelectedInGroup = pane == selected;
            }
        }

        var placement = Node.IsDocument ? Layout.DocumentTabPlacement : DocumentTabPlacement.Top;
        PseudoClasses.Set(":tabs-left", placement == DocumentTabPlacement.Left);
        PseudoClasses.Set(":tabs-right", placement == DocumentTabPlacement.Right);
        if (Node.IsDocument && _topTabsHost is { } column)
            column.Width = placement == DocumentTabPlacement.Top ? double.NaN : Layout.DocumentTabColumnWidth;
        var strip = Node.IsDocument ? _topTabs : _bottomTabs;
        var showTabs = Node.IsDocument
                       || (!Layout.HideToolTabs
                           && (Node.Panes.Count > 1 || (Layout.AlwaysShowToolTabs && Mode != ViewMode.Flyout && Node.Panes.Count > 0)));
        _topTabs?.Children.Clear();
        _bottomTabs?.Children.Clear();
        if (strip is not null && showTabs)
        {
            foreach (var pane in Node.Panes)
                strip.Children.Add(new RiceDockTab(this, pane, Node.IsDocument, pane == selected) { InColumn = IsTabColumn });
        }
        PseudoClasses.Set(":has-tabs", !Node.IsDocument && showTabs);
        PseudoClasses.Set(":empty", Node.Panes.Count == 0);
        PseudoClasses.Set(":busy", selected?.IsBusy == true);
        PseudoClasses.Set(":maximized", Layout.MaximizedGroup == Node);
        if (Mode != ViewMode.Flyout && !Node.IsDocument && selected is not null)
            AutomationProperties.SetName(this, RiceDockTab.HeaderText(selected.Header));
        BringSelectedTabIntoView();

        Title = selected?.Header;
        TitleIcon = selected?.Icon;
        // Controls are moved by hand: a stale view of a rebuilt layout may still hold them.
        Place(_actionsHost, selected?.HeaderActions);
        Place(_emptyHost, Node.Panes.Count == 0 ? EmptyContent : null);
        CanClose = selected?.CanClose == true;
        CanCollapse = !Node.IsDocument && Mode != ViewMode.Floating && Node.Panes.Count > 0 && Node.Panes.All(p => p.CanCollapse);
    }

    // After the next layout pass: the selected tab scrolled into sight, and the hidden tabs button shown or not.
    private void BringSelectedTabIntoView()
    {
        if (_bringIntoViewPending)
            return;
        _bringIntoViewPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _bringIntoViewPending = false;
            if (TabStrip?.Children.OfType<RiceDockTab>().FirstOrDefault(t => t.IsSelected) is { } tab && tab.IsAttachedToVisualTree())
                tab.BringIntoView();
            UpdateHiddenTabsButtons();
        }, DispatcherPriority.Loaded);
    }

    private ScrollViewer? TabScroll => Node.IsDocument ? _topScroll : _bottomScroll;

    /// <summary>Whether the tabs stand in a column (documents with tabs on the left or the right), not in a row.</summary>
    internal bool IsTabColumn => Node.IsDocument && Layout.DocumentTabPlacement != DocumentTabPlacement.Top;

    private Button? HiddenTabsButton => Node.IsDocument ? _topHiddenButton : _bottomHiddenButton;

    /// <summary>The panes whose tabs are not wholly in sight in a row of tabs short of room, in their order.</summary>
    internal IReadOnlyList<RiceDockPane> HiddenTabs()
    {
        if (TabStrip is not { } strip || TabScroll is not { } scroll || scroll.Viewport.Width <= 0 || IsTabColumn)
            return []; // a column scrolls up and down: no tab is ever cut off sideways
        var hidden = new List<RiceDockPane>();
        foreach (var tab in strip.Children.OfType<RiceDockTab>())
        {
            if (tab.TranslatePoint(default, scroll) is not { } at)
                continue;
            if (at.X < -0.5 || at.X + tab.Bounds.Width > scroll.Viewport.Width + 0.5)
                hidden.Add(tab.Pane);
        }
        return hidden;
    }

    private void UpdateHiddenTabsButtons()
    {
        if (_topHiddenButton is not null)
            _topHiddenButton.IsVisible = Node.IsDocument && HiddenTabs().Count > 0;
        if (_bottomHiddenButton is not null)
            _bottomHiddenButton.IsVisible = !Node.IsDocument && HiddenTabs().Count > 0;
    }

    /// <summary>The open list of hidden tabs (for tests).</summary>
    internal Flyout? HiddenTabsFlyout { get; private set; }

    internal TextBox? HiddenTabsFilter { get; private set; }

    internal ListBox? HiddenTabsList { get; private set; }

    /// <summary>
    /// Lists the tabs out of sight under the hidden tabs button: icon, header and tooltip, in their order. Typing
    /// filters them by their header, Up and Down move, Enter or a click shows the chosen one, Escape closes the list.
    /// </summary>
    internal void ShowHiddenTabs(Control? anchor = null)
    {
        var hidden = HiddenTabs();
        anchor ??= HiddenTabsButton;
        if (hidden.Count == 0 || anchor is null)
            return;
        var filter = new TextBox { PlaceholderText = RiceStrings.DockHiddenTabsFilter, Margin = new Thickness(0, 0, 0, 6) };
        AutomationProperties.SetName(filter, RiceStrings.DockHiddenTabsFilter);
        var list = new ListBox { MaxHeight = 360, SelectionMode = SelectionMode.Single };
        AutomationProperties.SetName(list, RiceStrings.DockHiddenTabs);
        var none = new TextBlock { Text = RiceStrings.DockNoTabsFound, Margin = new Thickness(8, 4), IsVisible = false, Opacity = 0.7 };
        var panel = new DockPanel { MinWidth = 240, MaxWidth = 420 };
        DockPanel.SetDock(filter, Dock.Top);
        DockPanel.SetDock(none, Dock.Top);
        panel.Children.Add(filter);
        panel.Children.Add(none);
        panel.Children.Add(list);
        var flyout = new Flyout { Content = panel, Placement = PlacementMode.BottomEdgeAlignedRight };

        void Fill()
        {
            var text = filter.Text?.Trim() ?? string.Empty;
            list.ItemsSource = hidden
                .Where(p => text.Length == 0 || RiceDockTab.HeaderText(p.Header).Contains(text, StringComparison.CurrentCultureIgnoreCase))
                .Select(HiddenTabRow)
                .ToList();
            list.SelectedIndex = list.ItemCount > 0 ? 0 : -1;
            none.IsVisible = list.ItemCount == 0;
        }

        void Choose()
        {
            if (list.SelectedItem is not ListBoxItem { Tag: RiceDockPane pane })
                return;
            flyout.Hide();
            Layout.ActivatePane(pane);
        }

        // Every change of the text at once (TextChanged comes later, from the dispatcher).
        filter.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
                Fill();
        };
        panel.AddHandler(KeyDownEvent, (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Down when list.ItemCount > 0:
                    list.SelectedIndex = Math.Min(list.SelectedIndex + 1, list.ItemCount - 1);
                    break;
                case Key.Up when list.ItemCount > 0:
                    list.SelectedIndex = Math.Max(list.SelectedIndex - 1, 0);
                    break;
                case Key.Enter:
                    Choose();
                    break;
                case Key.Escape:
                    flyout.Hide();
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        list.AddHandler(PointerReleasedEvent, (_, _) => Choose(), handledEventsToo: true);
        flyout.Opened += (_, _) => filter.Focus();
        flyout.Closed += (_, _) =>
        {
            if (HiddenTabsFlyout == flyout)
                (HiddenTabsFlyout, HiddenTabsFilter, HiddenTabsList) = (null, null, null);
        };
        Fill();
        (HiddenTabsFlyout, HiddenTabsFilter, HiddenTabsList) = (flyout, filter, list);
        flyout.ShowAt(anchor);
    }

    private static ListBoxItem HiddenTabRow(RiceDockPane pane)
    {
        var header = RiceDockTab.HeaderText(pane.Header);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        if (pane.Icon is not null)
            row.Children.Add(new RiceIconPresenter { Content = pane.Icon, Width = 14, Height = 14, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(words, 1);
        words.Children.Add(new TextBlock { Text = header, TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis });
        if (ToolTip.GetTip(pane) is string tip && !string.IsNullOrWhiteSpace(tip))
            words.Children.Add(new TextBlock { Text = tip, FontSize = 11, Opacity = 0.7, TextTrimming = global::Avalonia.Media.TextTrimming.CharacterEllipsis });
        row.Children.Add(words);
        var item = new ListBoxItem { Content = row, Tag = pane };
        AutomationProperties.SetName(item, header);
        return item;
    }

    /// <summary>Gives the keyboard focus to a pane's tab.</summary>
    internal void FocusTab(RiceDockPane pane)
    {
        if (TabStrip?.Children.OfType<RiceDockTab>().FirstOrDefault(t => t.Pane == pane) is { } tab)
            tab.Focus(NavigationMethod.Directional);
    }

    /// <summary>
    /// Shows the tab <paramref name="step"/> places along from a pane's (round the row), or the first
    /// (<see cref="int.MinValue"/>) or the last (<see cref="int.MaxValue"/>), and gives it the focus.
    /// </summary>
    internal void FocusNextTab(RiceDockPane pane, int step)
    {
        var count = Node.Panes.Count;
        var index = Node.Panes.IndexOf(pane);
        if (count == 0 || index < 0)
            return;
        var next = step switch
        {
            int.MinValue => 0,
            int.MaxValue => count - 1,
            _ => (((index + step) % count) + count) % count,
        };
        Layout.ActivatePane(Node.Panes[next]);
        FocusTab(Node.Panes[next]);
    }

    /// <summary>Closes a pane from its tab; the focus goes to the tab shown next.</summary>
    internal void CloseTab(RiceDockPane pane)
    {
        if (Layout.ClosePane(pane) && Node.Selected is { } next)
            FocusTab(next);
    }

    // A right click on the tool tabs' row (not on a tab) lists the closed panes of this side.
    private void OnTabStripContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Handled || sender is not Control host || (e.Source as Visual)?.FindAncestorOfType<RiceDockTab>(includeSelf: true) is not null)
            return;
        var menu = new MenuFlyout();
        AddClosedPanes(menu);
        if (menu.Items.Count == 0)
            return;
        menu.ShowAt(host, showAtPointer: true);
        e.Handled = true;
    }

    // "Closed windows" and a Show item for each closed pane that was last on this group's side.
    private void AddClosedPanes(MenuFlyout menu)
    {
        var closed = Layout.ClosedPanesNear(Node);
        if (closed.Count == 0)
            return;
        if (menu.Items.Count > 0)
            menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = RiceStrings.DockClosedPanes, IsEnabled = false });
        foreach (var pane in closed)
        {
            var item = new MenuItem { Header = string.Format(RiceStrings.DockShowPane, RiceDockTab.HeaderText(pane.Header)) };
            item.Click += (_, _) => Layout.ShowPane(pane);
            menu.Items.Add(item);
        }
    }

    private static void Place(Decorator? host, object? content)
    {
        if (host is null)
            return;
        var control = content switch
        {
            null => null,
            Control c => c,
            _ => new ContentControl { Content = content },
        };
        if (host.Child == control)
            return;
        if (control is not null)
            RiceDockLayout.Detach(control);
        host.Child = control;
        host.IsVisible = control is not null;
    }

    /// <summary>Lets go of the pane's actions and the empty content (the view is no longer shown).</summary>
    internal void Release()
    {
        Place(_actionsHost, null);
        Place(_emptyHost, null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EmptyContentProperty)
            Place(_emptyHost, Node.Panes.Count == 0 ? EmptyContent : null);
    }

    private void ShowMenu(Control anchor) => BuildMenu().ShowAt(anchor);

    // The group's options menu (the chevron in its title bar).
    internal MenuFlyout BuildMenu()
    {
        var selected = Node.Selected;
        var menu = new MenuFlyout();
        void Item(string header, bool enabled, Action action)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        var all = Node.Panes.ToList();
        if (!Node.IsDocument && Layout.HideToolTabs && all.Count > 1)
        {
            // no tabs to click: the group's panes, the one in front checked
            foreach (var pane in all)
            {
                var item = new MenuItem
                {
                    Header = RiceDockTab.HeaderText(pane.Header),
                    ToggleType = MenuItemToggleType.Radio,
                    IsChecked = pane == selected,
                };
                item.Click += (_, _) => Layout.ActivatePane(pane);
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
        }
        if (Mode == ViewMode.Docked)
            Item(RiceStrings.DockFloat, all.All(p => p.CanFloat), () => Layout.FloatPanes(all, null));
        else
            Item(RiceStrings.DockDock, true, () => Layout.DockBack(all));
        if (!Node.IsDocument)
            Item(RiceStrings.DockAsDocument, all.All(p => p.CanMove), () => Layout.DockAsDocuments(all));
        if (Mode == ViewMode.Docked && !Node.IsDocument)
            Item(RiceStrings.DockAutoHide, CanCollapse, () => Layout.AutoHideGroup(Node));
        if (Mode == ViewMode.Docked)
        {
            var maximized = Layout.MaximizedGroup == Node;
            Item(maximized ? RiceStrings.DockRestore : RiceStrings.DockMaximize, all.Count > 0, () => Layout.ToggleMaximized(Node));
        }
        menu.Items.Add(new Separator());
        Item(RiceStrings.DockClose, selected?.CanClose == true, () => { if (selected is not null) Layout.ClosePane(selected); });
        if (!Node.IsDocument)
            AddClosedPanes(menu);
        return menu;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        // Buttons (title bar, tab close, the content's own) keep their clicks.
        if (e.Source is not Visual source || source.FindAncestorOfType<Button>(includeSelf: true) is not null)
            return;
        var point = e.GetCurrentPoint(this);
        var tab = source.FindAncestorOfType<RiceDockTab>(includeSelf: true);
        var onTitle = _titleBar is not null && (source == _titleBar || _titleBar.IsVisualAncestorOf(source));
        if (tab is null && !onTitle)
            return;

        if (tab is not null && point.Properties.IsMiddleButtonPressed)
        {
            if (Node.IsDocument && tab.Pane.CanClose)
                Layout.ClosePane(tab.Pane);
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed)
            return;

        if (tab is not null)
            Layout.ActivatePane(tab.Pane);
        else if (Node.Selected is { } selected)
            Layout.SetActivePane(selected);

        if (e.ClickCount == 2 && onTitle)
        {
            // Double click on the title maximizes the group (MaximizeOnTitleDoubleClick) or floats it, and docks a
            // floating one again.
            var all = Node.Panes.ToList();
            if (Mode == ViewMode.Docked && Layout.MaximizeOnTitleDoubleClick)
                Layout.ToggleMaximized(Node);
            else if (Mode == ViewMode.Docked && all.All(p => p.CanFloat))
                Layout.FloatPanes(all, null);
            else if (Mode == ViewMode.Floating)
                Layout.DockBack(all);
            e.Handled = true;
            return;
        }

        _pressPoint = point.Position;
        _pressedTab = tab;
        _pressedPanes = tab is not null ? [tab.Pane] : Node.Panes.ToList();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_pressPoint is not { } press || _pressedPanes is not { } panes)
            return;
        var position = e.GetPosition(this);
        var screen = this.PointToScreen(position);
        if (_dragging)
        {
            Layout.UpdateDockDrag(screen);
            e.Handled = true;
            return;
        }
        if (_reordering)
        {
            if (WithinTabStrip(position))
            {
                Reorder(e);
                e.Handled = true;
                return;
            }
            _reordering = false;
        }
        var moved = position - press;
        if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
            return;

        if (_pressedTab is not null && Node.Panes.Count > 1 && WithinTabStrip(position))
        {
            _reordering = true;
            e.Pointer.Capture(this);
            Reorder(e);
        }
        else if (panes.All(p => p.CanMove) && Layout.BeginDockDrag(this, panes, this.PointToScreen(press), screen))
        {
            _dragging = true;
            e.Pointer.Capture(this);
        }
        else
            ResetPress();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var dragging = _dragging;
        var reordering = _reordering;
        ResetPress();
        if (dragging || reordering)
            e.Pointer.Capture(null);
        if (dragging)
            Layout.EndDockDrag(this.PointToScreen(e.GetPosition(this)));
        else if (reordering)
            Layout.OnLayoutChanged();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_dragging)
            Layout.CancelDockDrag();
        ResetPress();
    }

    private void ResetPress()
    {
        _pressPoint = null;
        _pressedPanes = null;
        _pressedTab = null;
        _dragging = false;
        _reordering = false;
    }

    private Panel? TabStrip => Node.IsDocument ? _topTabs : _bottomTabs;

    private bool WithinTabStrip(Point position)
    {
        if (TabStrip is not { } strip || strip.TranslatePoint(default, this) is not { } origin)
            return false;
        if (IsTabColumn)
            return position.X >= origin.X - 12 && position.X <= origin.X + strip.Bounds.Width + 12;
        return position.Y >= origin.Y - 12 && position.Y <= origin.Y + strip.Bounds.Height + 12;
    }

    // Moves the dragged tab to the place of the tab under the pointer.
    private void Reorder(PointerEventArgs e)
    {
        if (TabStrip is not { } strip || _pressedTab?.Pane is not { } pane)
            return;
        var at = e.GetPosition(strip);
        var column = IsTabColumn;
        var x = column ? at.Y : at.X;
        var tabs = strip.Children.OfType<RiceDockTab>().ToList();
        var target = tabs.FirstOrDefault(t => column ? x >= t.Bounds.Top && x < t.Bounds.Bottom : x >= t.Bounds.Left && x < t.Bounds.Right)
                     ?? (x < 0 ? tabs.FirstOrDefault() : tabs.LastOrDefault());
        if (target is null || target.Pane == pane)
            return;
        var to = Node.Panes.IndexOf(target.Pane);
        Node.Panes.Remove(pane);
        Node.Panes.Insert(to, pane);
        Refresh();
        _pressedTab = strip.Children.OfType<RiceDockTab>().FirstOrDefault(t => t.Pane == pane);
    }

    // The pane the focus is in is the active one (its title bar takes the accent color).
    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (Node.Selected is { } selected)
            Layout.SetActivePane(selected);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.Control || Node.Panes.Count < 2 || Node.Selected is not { } selected)
            return;
        var index = Node.Panes.IndexOf(selected);
        var next = e.Key switch
        {
            Key.PageDown => (index + 1) % Node.Panes.Count,
            Key.PageUp => (index - 1 + Node.Panes.Count) % Node.Panes.Count,
            _ => -1,
        };
        if (next < 0)
            return;
        Layout.ActivatePane(Node.Panes[next]);
        e.Handled = true;
    }
}
