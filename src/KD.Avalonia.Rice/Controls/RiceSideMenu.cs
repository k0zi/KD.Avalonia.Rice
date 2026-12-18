using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// Side menu with icon + text items, an optional header and footer and a collapse button.
/// Collapsed, only the icons are visible, the items keep working (text shown as tool tip). With <see cref="IsIconOnly"/>
/// the menu stays that way: it cannot be opened, the sub items are listed in a flyout next to their parent.
/// Items can have sub items (nested <see cref="RiceSideMenuItem"/>s, or <c>ItemsSource</c> with a <c>TreeDataTemplate</c>):
/// clicking such a parent item expands / collapses it instead of selecting it.
/// Selection works like a <see cref="TreeView"/>: bind <c>SelectedItem</c>, handle <c>SelectionChanged</c>.
/// </summary>
public class RiceSideMenu : TreeView
{
    /// <summary>Inherited by the items, the header and the footer, so their content can follow it too.</summary>
    public static readonly StyledProperty<bool> IsCollapsedProperty =
        AvaloniaProperty.Register<RiceSideMenu, bool>(nameof(IsCollapsed), inherits: true,
            defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay,
            coerce: (o, value) => value || o is RiceSideMenu { IsIconOnly: true });

    public static readonly StyledProperty<bool> IsIconOnlyProperty =
        AvaloniaProperty.Register<RiceSideMenu, bool>(nameof(IsIconOnly));

    public static readonly StyledProperty<double> ExpandedWidthProperty =
        AvaloniaProperty.Register<RiceSideMenu, double>(nameof(ExpandedWidth), 240);

    public static readonly StyledProperty<double> CollapsedWidthProperty =
        AvaloniaProperty.Register<RiceSideMenu, double>(nameof(CollapsedWidth), 56);

    public static readonly StyledProperty<bool> ShowCollapseButtonProperty =
        AvaloniaProperty.Register<RiceSideMenu, bool>(nameof(ShowCollapseButton), true);

    public static readonly StyledProperty<object?> HeaderProperty =
        HeaderedContentControl.HeaderProperty.AddOwner<RiceSideMenu>();

    public static readonly StyledProperty<IDataTemplate?> HeaderTemplateProperty =
        HeaderedContentControl.HeaderTemplateProperty.AddOwner<RiceSideMenu>();

    public static readonly StyledProperty<object?> FooterProperty =
        RiceCard.FooterProperty.AddOwner<RiceSideMenu>();

    public static readonly StyledProperty<IDataTemplate?> FooterTemplateProperty =
        RiceCard.FooterTemplateProperty.AddOwner<RiceSideMenu>();

    public static readonly RoutedEvent<RoutedEventArgs> CollapsedChangedEvent =
        RoutedEvent.Register<RiceSideMenu, RoutedEventArgs>(nameof(CollapsedChanged), RoutingStrategies.Bubble);

    private Button? _collapseButton;
    private readonly List<RiceSideMenuItem> _selectionPath = [];

    public bool IsCollapsed
    {
        get => GetValue(IsCollapsedProperty);
        set => SetValue(IsCollapsedProperty, value);
    }

    /// <summary>
    /// The menu is always collapsed to its icons: <see cref="IsCollapsed"/> stays true, the collapse button and the
    /// header are hidden. Clicking an item with sub items lists those in a flyout. Turned off, the menu returns to the
    /// <see cref="IsCollapsed"/> state it had.
    /// </summary>
    public bool IsIconOnly
    {
        get => GetValue(IsIconOnlyProperty);
        set => SetValue(IsIconOnlyProperty, value);
    }

    public double ExpandedWidth
    {
        get => GetValue(ExpandedWidthProperty);
        set => SetValue(ExpandedWidthProperty, value);
    }

    public double CollapsedWidth
    {
        get => GetValue(CollapsedWidthProperty);
        set => SetValue(CollapsedWidthProperty, value);
    }

    public bool ShowCollapseButton
    {
        get => GetValue(ShowCollapseButtonProperty);
        set => SetValue(ShowCollapseButtonProperty, value);
    }

    /// <summary>Optional content above the items (e.g. logo and app name).</summary>
    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public IDataTemplate? HeaderTemplate
    {
        get => GetValue(HeaderTemplateProperty);
        set => SetValue(HeaderTemplateProperty, value);
    }

    /// <summary>Optional content below the items, e.g. <see cref="RiceSideMenuItem"/>s with a <c>Command</c>.</summary>
    public object? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    public IDataTemplate? FooterTemplate
    {
        get => GetValue(FooterTemplateProperty);
        set => SetValue(FooterTemplateProperty, value);
    }

    public event EventHandler<RoutedEventArgs>? CollapsedChanged
    {
        add => AddHandler(CollapsedChangedEvent, value);
        remove => RemoveHandler(CollapsedChangedEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceSideMenu);

    /// <summary>Opens / collapses the menu; does nothing while it is <see cref="IsIconOnly"/>.</summary>
    public void ToggleCollapsed()
    {
        if (!IsIconOnly)
            IsCollapsed = !IsCollapsed;
    }

    /// <summary>
    /// One command per item that can be selected (parent items only group them) and per footer item, for the
    /// <see cref="RiceCommandPalette"/>. Sub items show their parent as description. Data items (<c>ItemsSource</c>)
    /// are listed on the top level only, by their <c>ToString()</c>.
    /// </summary>
    public IEnumerable<RiceCommandItem> GetNavigationCommands()
    {
        var commands = new List<RiceCommandItem>();
        AddItems(Items, null);
        foreach (var footerItem in FooterItems(Footer))
        {
            if (Title(footerItem.Header) is { } title)
                commands.Add(NavigationCommand(title, footerItem.Icon, null, footerItem.PerformClick));
        }
        return commands;

        void AddItems(IEnumerable<object?> items, string? parent)
        {
            foreach (var item in items)
            {
                if (item is RiceSideMenuItem menuItem)
                {
                    if (Title(menuItem.Header) is not { } title)
                        continue;
                    if (menuItem.HasChildren)
                        AddItems(menuItem.Items, parent is null ? title : $"{parent} › {title}");
                    else
                        commands.Add(NavigationCommand(title, menuItem.Icon, parent, () => SelectedItem = menuItem));
                }
                else if (parent is null && item?.ToString() is { Length: > 0 } text)
                {
                    commands.Add(NavigationCommand(text, null, null, () => SelectedItem = item));
                }
            }
        }

        static string? Title(object? header) => header is string text && text.Length > 0 ? text : null;

        static RiceCommandItem NavigationCommand(string title, object? icon, string? parent, Action execute) => new(title, execute)
        {
            Icon = ShareableIcon(icon),
            Description = parent,
            Category = RiceStrings.CommandPaletteNavigation,
        };

        static IEnumerable<RiceSideMenuItem> FooterItems(object? footer) => footer switch
        {
            RiceSideMenuItem item => [item],
            Panel panel => panel.Children.OfType<RiceSideMenuItem>(),
            _ => [],
        };
    }

    // A control can have one parent only: an Image icon is shared by its source, other control icons are left out.
    private static object? ShareableIcon(object? icon) => icon switch
    {
        Image image => image.Source,
        Control => null,
        _ => icon,
    };

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) =>
        new RiceSideMenuItem();

    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey) =>
        NeedsContainer<RiceSideMenuItem>(item, out recycleKey);

    protected override void ContainerForItemPreparedOverride(Control container, object? item, int index)
    {
        base.ContainerForItemPreparedOverride(container, item, index);
        // Containers of data items are created later, the selection may have been set before.
        if (SelectedItem is not null && _selectionPath.Count == 0)
            UpdateSelectionPath();
    }

    // Parent items are not selected, they expand / collapse. Collapsed, the menu opens first to show the sub items;
    // an icon only menu cannot open, it shows them in a flyout.
    public override bool UpdateSelectionFromEvent(Control container, RoutedEventArgs eventArgs)
    {
        if (container is not RiceSideMenuItem { HasChildren: true } parent || TreeItemFromContainer(parent) is null)
            return base.UpdateSelectionFromEvent(container, eventArgs);

        var trigger = !eventArgs.Handled && eventArgs switch
        {
            PointerEventArgs pointer => ShouldTriggerSelection(container, pointer),
            KeyEventArgs key => ShouldTriggerSelection(container, key),
            _ => false,
        };
        if (!trigger)
            return false;

        if (IsIconOnly)
        {
            ShowSubItems(parent);
        }
        else if (IsCollapsed)
        {
            IsCollapsed = false;
            parent.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
        }
        else
        {
            parent.SetCurrentValue(TreeViewItem.IsExpandedProperty, !parent.IsExpanded);
        }
        eventArgs.Handled = true;
        return true;
    }

    private void ShowSubItems(RiceSideMenuItem parent)
    {
        var flyout = new MenuFlyout { Placement = PlacementMode.RightEdgeAlignedTop };
        foreach (var item in parent.Items)
            flyout.Items.Add(SubMenuItem(item, parent.ItemTemplate));
        flyout.ShowAt(parent);

        MenuItem SubMenuItem(object? item, IDataTemplate? itemTemplate)
        {
            if (item is RiceSideMenuItem menuItem)
            {
                // Header controls already have a parent, so only their text is shown.
                var entry = new MenuItem
                {
                    Header = menuItem.Header is Control header ? RiceDockTab.HeaderText(header) : menuItem.Header,
                    HeaderTemplate = menuItem.HeaderTemplate,
                    IsEnabled = menuItem.IsEnabled,
                    IsVisible = menuItem.IsVisible,
                };
                if (ShareableIcon(menuItem.Icon) is { } icon)
                    entry.Icon = new RiceIconPresenter { Content = icon, Width = 16, Height = 16 };
                if (menuItem.IsSelected || menuItem.HasSelectedChild)
                    entry.FontWeight = FontWeight.SemiBold;
                if (menuItem.HasChildren)
                {
                    foreach (var child in menuItem.Items)
                        entry.Items.Add(SubMenuItem(child, menuItem.ItemTemplate));
                }
                else
                {
                    entry.Click += (_, _) =>
                    {
                        SelectedItem = menuItem;
                        menuItem.PerformClick();
                    };
                }
                return entry;
            }

            // Data items have no containers yet (their parent was never expanded): the template tells their sub items.
            var template = item is null ? itemTemplate : parent.FindDataTemplate(item, itemTemplate);
            var dataEntry = new MenuItem { Header = item, HeaderTemplate = template };
            if (Equals(item, SelectedItem))
                dataEntry.FontWeight = FontWeight.SemiBold;
            foreach (var child in ChildrenOf(item, template))
                dataEntry.Items.Add(SubMenuItem(child, itemTemplate));
            if (dataEntry.ItemCount == 0)
            {
                dataEntry.Click += (_, _) =>
                {
                    SelectedItem = item;
                    if (_selectionPath.Count == 0)
                        MarkSelectionPath(parent);
                };
            }
            return dataEntry;
        }

        static List<object?> ChildrenOf(object? item, IDataTemplate? template)
        {
            if (item is null || template is not ITreeDataTemplate tree)
                return [];
            var probe = new ItemsControl();
            using var binding = tree.BindChildren(probe, ItemsSourceProperty, item);
            return [.. probe.Items];
        }
    }

    // Arrow keys move the focus and the selection together; parent items only get the focus.
    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        if (e.NavigationMethod == NavigationMethod.Directional
            && GetContainerFromEventSource(e.Source!) is RiceSideMenuItem { HasChildren: true })
            return;
        base.OnGotFocus(e);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _collapseButton?.Click -= OnCollapseButtonClick;
        _collapseButton = e.NameScope.Find<Button>("PART_CollapseButton");
        _collapseButton?.Click += OnCollapseButtonClick;
        UpdateCollapseButtonTip();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsIconOnlyProperty)
        {
            PseudoClasses.Set(":icononly", IsIconOnly);
            CoerceValue(IsCollapsedProperty);
        }
        else if (change.Property == IsCollapsedProperty)
        {
            PseudoClasses.Set(":collapsed", IsCollapsed);
            UpdateCollapseButtonTip();
            RaiseEvent(new RoutedEventArgs(CollapsedChangedEvent));
        }
        else if (change.Property == SelectedItemProperty)
        {
            UpdateSelectionPath();
        }
    }

    // Marks the parents of the selected item (they show the indicator while closed) and expands them.
    private void UpdateSelectionPath()
    {
        foreach (var item in _selectionPath)
            item.HasSelectedChild = false;
        _selectionPath.Clear();

        var selected = SelectedItem switch
        {
            null => null,
            Control control when control.Parent is not null => control,
            var item => TreeContainerFromItem(item),
        };
        MarkSelectionPath(selected?.Parent as RiceSideMenuItem);
    }

    private void MarkSelectionPath(RiceSideMenuItem? closest)
    {
        for (var parent = closest; parent is not null; parent = parent.Parent as RiceSideMenuItem)
        {
            parent.HasSelectedChild = true;
            parent.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
            _selectionPath.Add(parent);
        }
    }

    private void OnCollapseButtonClick(object? sender, RoutedEventArgs e) => ToggleCollapsed();

    private void UpdateCollapseButtonTip()
    {
        if (_collapseButton is not null)
            ToolTip.SetTip(_collapseButton, IsCollapsed ? RiceStrings.ExpandMenu : RiceStrings.CollapseMenu);
    }
}
