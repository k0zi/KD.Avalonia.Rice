using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// Narrow strip of icon buttons on the side of a window: every item opens a view of the main area. The items
/// (<see cref="RiceActivityBarItem"/>) show only an icon, their <c>Header</c> as tool tip, and an optional badge. The selected item gets an accent indicator.
/// <para>
/// It is a <see cref="ListBox"/>: bind <c>SelectedItem</c> / handle <c>SelectionChanged</c>. With
/// <c>SelectionMode="Single,Toggle"</c> a click on the selected item clears the selection (to hide a side
/// panel). Items in the <see cref="Footer"/> (e.g. settings, account) are not selectable, they work as buttons
/// (<c>Click</c>, <c>Command</c>).
/// </para>
/// </summary>
public class RiceActivityBar : ListBox
{
    /// <summary>
    /// Side of the window the bar is on: <see cref="Dock.Left"/> (default) or <see cref="Dock.Right"/>. The border and
    /// the selection indicator go on the side toward the window's content. Inherited by the items.
    /// </summary>
    public static readonly StyledProperty<Dock> SideProperty =
        AvaloniaProperty.Register<RiceActivityBar, Dock>(nameof(Side), Dock.Left, inherits: true);

    public static readonly StyledProperty<object?> HeaderProperty =
        HeaderedContentControl.HeaderProperty.AddOwner<RiceActivityBar>();

    public static readonly StyledProperty<IDataTemplate?> HeaderTemplateProperty =
        HeaderedContentControl.HeaderTemplateProperty.AddOwner<RiceActivityBar>();

    public static readonly StyledProperty<object?> FooterProperty =
        RiceCard.FooterProperty.AddOwner<RiceActivityBar>();

    public static readonly StyledProperty<IDataTemplate?> FooterTemplateProperty =
        RiceCard.FooterTemplateProperty.AddOwner<RiceActivityBar>();

    public Dock Side
    {
        get => GetValue(SideProperty);
        set => SetValue(SideProperty, value);
    }

    /// <summary>Optional content above the items, e.g. the app's logo.</summary>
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

    /// <summary>Optional content at the bottom, e.g. <see cref="RiceActivityBarItem"/>s with a <c>Command</c> in a <c>StackPanel</c>.</summary>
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

    protected override Type StyleKeyOverride => typeof(RiceActivityBar);

    /// <summary>
    /// One command per item and per footer item with a text <c>Header</c>, for the <see cref="RiceCommandPalette"/>:
    /// items get selected, footer items clicked. Data items (<c>ItemsSource</c>) are listed by their <c>ToString()</c>.
    /// </summary>
    public IEnumerable<RiceCommandItem> GetNavigationCommands()
    {
        var commands = new List<RiceCommandItem>();
        foreach (var item in Items)
        {
            if (item is RiceActivityBarSeparator)
                continue;
            if (item is RiceActivityBarItem barItem)
            {
                if (barItem.Header is string { Length: > 0 } title)
                    commands.Add(Command(title, barItem.Icon, barItem.Pane is null ? () => SelectedItem = barItem : barItem.PerformClick));
            }
            else if (item?.ToString() is { Length: > 0 } text)
            {
                commands.Add(Command(text, null, () => SelectedItem = item));
            }
        }
        static IEnumerable<RiceActivityBarItem> Buttons(object? content) => content switch
        {
            RiceActivityBarItem single => [single],
            Panel panel => panel.Children.OfType<RiceActivityBarItem>(),
            _ => [],
        };
        foreach (var footerItem in Buttons(Header).Concat(Buttons(Footer)))
        {
            if (footerItem.Header is string { Length: > 0 } title)
                commands.Add(Command(title, footerItem.Icon, footerItem.PerformClick));
        }
        return commands;

        // A control can have one parent only: an Image icon is shared by its source, other control icons are left out.
        static RiceCommandItem Command(string title, object? icon, Action execute) => new(title, execute)
        {
            Icon = icon switch
            {
                Image image => image.Source,
                Control => null,
                _ => icon,
            },
            Category = RiceStrings.CommandPaletteNavigation,
        };
    }

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) =>
        new RiceActivityBarItem();

    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey)
    {
        if (item is RiceActivityBarSeparator)
        {
            recycleKey = null;
            return false; // its own container, never selected
        }
        return NeedsContainer<RiceActivityBarItem>(item, out recycleKey);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SideProperty)
            PseudoClasses.Set(":right", Side == Dock.Right);
    }
}
