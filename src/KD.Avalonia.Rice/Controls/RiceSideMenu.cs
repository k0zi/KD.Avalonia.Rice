using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;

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
            coerce: (o, value) => o is RiceSideMenu menu ? menu.CoerceIsCollapsed(value) : value);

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
    // Parents (data items) of an item chosen in the flyout that have no container yet.
    private readonly List<object> _parentsToExpand = [];
    private bool _closingToIcons;
    private bool _reopenAfterIconOnly;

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
        if (item is not null && _parentsToExpand.Remove(item))
            container.SetCurrentValue(TreeViewItem.IsExpandedProperty, true);
        if (SelectedItem is not null && (_selectionPath.Count == 0 || Equals(item, SelectedItem)))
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
            flyout.Items.Add(SubMenuItem(item, ItemTemplateOf(parent), []));
        flyout.ShowAt(parent);

        Control SubMenuItem(object? item, IDataTemplate? itemTemplate, object[] dataParents)
        {
            if (item is RiceSideMenuItem menuItem)
            {
                // Header controls already have a parent, so only their text is shown.
                var header = menuItem.Header is Control control ? ControlText(control) : menuItem.Header;
                var entry = new MenuItem
                {
                    Header = menuItem.HeaderTemplate is null ? WithoutAccessKey(header) : header,
                    HeaderTemplate = menuItem.HeaderTemplate,
                    IsEnabled = menuItem.IsEnabled,
                    IsVisible = menuItem.IsVisible,
                };
                if (ShareableIcon(menuItem.Icon) is { } icon)
                    entry.Icon = new RiceIconPresenter { Content = icon, Width = 16, Height = 16 };
                // Not IsSelected: that is only set once the item was visible in the menu itself.
                if (ReferenceEquals(menuItem, SelectedItem) || menuItem.HasSelectedChild)
                    entry.FontWeight = FontWeight.SemiBold;
                if (menuItem.HasChildren)
                {
                    foreach (var child in menuItem.Items)
                        entry.Items.Add(SubMenuItem(child, ItemTemplateOf(menuItem), []));
                }
                else
                {
                    entry.Click += (_, _) =>
                    {
                        SelectedItem = menuItem;
                        AttachToParents(menuItem);
                        menuItem.PerformClick();
                    };
                }
                return entry;
            }

            if (item is Separator)
                return new Separator();

            // Data items have no containers yet (their parent was never expanded): the template tells their sub items.
            // Other controls belong to the menu, like the header controls above.
            var template = item is null or Control ? null : parent.FindDataTemplate(item, itemTemplate);
            var dataHeader = item is Control other ? ControlText(other) : item;
            var dataEntry = new MenuItem
            {
                Header = template is null ? WithoutAccessKey(dataHeader) : dataHeader,
                HeaderTemplate = template,
            };
            if (Equals(item, SelectedItem))
                dataEntry.FontWeight = FontWeight.SemiBold;
            foreach (var child in ChildrenOf(item, template))
                dataEntry.Items.Add(SubMenuItem(child, itemTemplate, [.. dataParents, item!]));
            if (dataEntry.ItemCount == 0)
            {
                dataEntry.Click += (_, _) =>
                {
                    SelectedItem = item;
                    if (_selectionPath.Count == 0)
                    {
                        MarkSelectionPath(parent);
                        _parentsToExpand.AddRange(dataParents);
                    }
                };
            }
            return dataEntry;
        }

        // Never shown in the menu, an item has no visual parent its Click could bubble to: creates the items panels.
        static void AttachToParents(RiceSideMenuItem item)
        {
            if (item.GetVisualParent() is not null || item.Parent is not RiceSideMenuItem owner)
                return;
            AttachToParents(owner);
            owner.ApplyTemplate();
            owner.Presenter?.ApplyTemplate();
        }

        static IDataTemplate? ItemTemplateOf(ItemsControl control) =>
            control.ItemTemplate ?? (control.DisplayMemberBinding is { } member
                ? new FuncDataTemplate<object?>((_, _) => new TextBlock { [!TextBlock.TextProperty] = member })
                : null);

        // A menu entry takes "_" for an access key and hides it, the side menu shows it.
        static object? WithoutAccessKey(object? header) => header is string text ? text.Replace("_", "__") : header;

        static string ControlText(Control header)
        {
            var texts = header.GetSelfAndLogicalDescendants().OfType<TextBlock>()
                .Select(block => block.Text).Where(text => !string.IsNullOrEmpty(text)).ToList();
            if (texts.Count > 0)
                return string.Join(" ", texts);
            return header is ContentControl { Content: string content } ? content : string.Empty;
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

    // Keys of the focused item in an icon only menu. The default handling works on the sub items inside the menu, which
    // are never visible there: it would expand them unseen, and the focus could not move past them.
    internal bool HandleIconOnlyKey(RiceSideMenuItem item, KeyEventArgs e)
    {
        if (!IsIconOnly || e.Handled || e.KeyModifiers != KeyModifiers.None || !item.IsFocused || item.Parent != this)
            return false;
        switch (e.Key)
        {
            case Key.Enter or Key.Right when item.HasChildren:
                ShowSubItems(item);
                return true;
            case Key.Left when item.HasChildren:
                return true;
            case Key.Up or Key.Down:
                var step = e.Key == Key.Down ? 1 : -1;
                for (var i = IndexFromContainer(item) + step; i >= 0 && i < ItemCount; i += step)
                {
                    if (ContainerFromIndex(i) is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } next
                        && next.Focus(NavigationMethod.Directional))
                        break;
                }
                return true;
            default:
                return false;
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
            var reopen = !IsIconOnly && _reopenAfterIconOnly;
            _closingToIcons = IsIconOnly && !IsCollapsed;
            CoerceValue(IsCollapsedProperty);
            _closingToIcons = false;
            if (reopen)
                SetCurrentValue(IsCollapsedProperty, false);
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

    // A two-way binding writes the forced true to its source and gets it back as the new value, so the open state is
    // remembered here. A value set later, while the menu is icon only, replaces it.
    private bool CoerceIsCollapsed(bool value)
    {
        _reopenAfterIconOnly = _closingToIcons && (value || _reopenAfterIconOnly);
        return value || IsIconOnly;
    }

    // Marks the parents of the selected item (they show the indicator while closed) and expands them.
    private void UpdateSelectionPath()
    {
        foreach (var item in _selectionPath)
            item.HasSelectedChild = false;
        _selectionPath.Clear();
        _parentsToExpand.Clear();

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
