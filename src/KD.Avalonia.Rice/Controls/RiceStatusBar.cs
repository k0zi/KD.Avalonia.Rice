using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// The status bar at the foot of a window: <see cref="Content"/> on the left (a path, a message) and the items
/// (<see cref="RiceStatusBarItem"/>s: the branch, the problems, the caret, the encoding…) on the right. When the items do
/// not fit, the ones with the lowest <see cref="RiceStatusBarItem.Priority"/> leave the bar for a "…" menu; the left
/// content gives way first (it is cut). <see cref="IsHighlighted"/> colors the bar, e.g. while debugging.
/// </summary>
[TemplatePart("PART_OverflowButton", typeof(Button))]
public class RiceStatusBar : ItemsControl
{
    public static readonly StyledProperty<object?> ContentProperty =
        ContentControl.ContentProperty.AddOwner<RiceStatusBar>();

    /// <summary>The bar in the accent color (e.g. while a program is debugged). Pseudo class <c>:highlighted</c>.</summary>
    public static readonly StyledProperty<bool> IsHighlightedProperty =
        AvaloniaProperty.Register<RiceStatusBar, bool>(nameof(IsHighlighted));

    public static readonly DirectProperty<RiceStatusBar, IReadOnlyList<RiceStatusBarItem>> OverflowItemsProperty =
        AvaloniaProperty.RegisterDirect<RiceStatusBar, IReadOnlyList<RiceStatusBarItem>>(nameof(OverflowItems), o => o.OverflowItems);

    private IReadOnlyList<RiceStatusBarItem> _overflowItems = [];
    private Button? _overflowButton;

    /// <summary>The left side: a path, a message, any control.</summary>
    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    /// <inheritdoc cref="IsHighlightedProperty"/>
    public bool IsHighlighted
    {
        get => GetValue(IsHighlightedProperty);
        set => SetValue(IsHighlightedProperty, value);
    }

    /// <summary>The items that do not fit now, in the "…" menu.</summary>
    public IReadOnlyList<RiceStatusBarItem> OverflowItems
    {
        get => _overflowItems;
        private set => SetAndRaise(OverflowItemsProperty, ref _overflowItems, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceStatusBar);

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) => new RiceStatusBarItem();

    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey) =>
        NeedsContainer<RiceStatusBarItem>(item, out recycleKey);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_overflowButton is not null)
            _overflowButton.Click -= OnOverflowClick;
        _overflowButton = e.NameScope.Find<Button>("PART_OverflowButton");
        if (_overflowButton is not null)
        {
            _overflowButton.Click += OnOverflowClick;
            ToolTip.SetTip(_overflowButton, RiceStrings.StatusBarMore);
            _overflowButton.IsVisible = OverflowItems.Count > 0;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsHighlightedProperty)
            PseudoClasses.Set(":highlighted", IsHighlighted);
    }

    // From the panel, after a measure: the items it had to leave out.
    internal void SetOverflow(IReadOnlyList<RiceStatusBarItem> hidden)
    {
        if (hidden.SequenceEqual(OverflowItems))
            return;
        OverflowItems = hidden;
        if (_overflowButton is not null)
            _overflowButton.IsVisible = hidden.Count > 0;
    }

    /// <summary>The "…" menu: an entry per item left out, which acts as a click on it.</summary>
    internal MenuFlyout BuildOverflowMenu()
    {
        var menu = new MenuFlyout();
        foreach (var item in OverflowItems)
        {
            var entry = new MenuItem { Header = item.Title, IsEnabled = item.IsEnabled };
            entry.Click += (_, _) => item.PerformClick();
            menu.Items.Add(entry);
        }
        return menu;
    }

    private void OnOverflowClick(object? sender, RoutedEventArgs e)
    {
        if (_overflowButton is not null && OverflowItems.Count > 0)
            BuildOverflowMenu().ShowAt(_overflowButton);
    }
}

/// <summary>
/// The panel of a <see cref="RiceStatusBar"/>'s items: a row that, short of room, leaves out the items of the lowest
/// <see cref="RiceStatusBarItem.Priority"/> (the later ones first among equals) and tells the bar which.
/// </summary>
public class RiceStatusBarPanel : Panel
{
    private readonly HashSet<Control> _hidden = [];

    protected override Size MeasureOverride(Size availableSize)
    {
        _hidden.Clear();
        var infinite = new Size(double.PositiveInfinity, availableSize.Height);
        foreach (var child in Children)
            child.Measure(infinite);
        var visible = Children.Where(c => c.IsVisible).ToList();
        var width = visible.Sum(c => c.DesiredSize.Width);
        if (width > availableSize.Width)
        {
            var order = visible
                .Select((c, i) => (Control: c, Index: i, Priority: c is RiceStatusBarItem item ? item.Priority : 0))
                .OrderBy(x => x.Priority).ThenByDescending(x => x.Index);
            foreach (var (control, _, _) in order)
            {
                if (width <= availableSize.Width)
                    break;
                _hidden.Add(control);
                width -= control.DesiredSize.Width;
            }
        }
        (this.FindAncestorOfType<RiceStatusBar>())?.SetOverflow(
            [.. Children.Where(c => _hidden.Contains(c)).OfType<RiceStatusBarItem>()]);
        var height = visible.Where(c => !_hidden.Contains(c)).Select(c => c.DesiredSize.Height).DefaultIfEmpty(0).Max();
        return new Size(Math.Max(0, width), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var x = 0.0;
        foreach (var child in Children)
        {
            if (!child.IsVisible || _hidden.Contains(child))
            {
                child.Arrange(default);
                continue;
            }
            child.Arrange(new Rect(x, 0, child.DesiredSize.Width, finalSize.Height));
            x += child.DesiredSize.Width;
        }
        return finalSize;
    }

    /// <summary>Whether a child was left out for want of room (for the tests).</summary>
    internal bool IsLeftOut(Control child) => _hidden.Contains(child);
}

/// <summary>The kind of a <see cref="RiceStatusBarItem"/>: its text color.</summary>
public enum RiceStatusKind
{
    Normal,
    Accent,
    Warning,
    Error,
}

/// <summary>
/// One part of a <see cref="RiceStatusBar"/>: a flat button with an optional <see cref="Icon"/> and text – clicked, with
/// a <c>Command</c> or a <c>Flyout</c>, or only shown (<c>IsHitTestVisible="False"</c>). <see cref="Kind"/> colors it,
/// <see cref="Priority"/> decides what leaves the bar first when it is short of room.
/// </summary>
public class RiceStatusBarItem : Button
{
    public static readonly StyledProperty<object?> IconProperty =
        RiceCard.IconProperty.AddOwner<RiceStatusBarItem>();

    public static readonly StyledProperty<RiceStatusKind> KindProperty =
        AvaloniaProperty.Register<RiceStatusBarItem, RiceStatusKind>(nameof(Kind));

    /// <summary>Higher stays longer when the bar is short of room. Default 0.</summary>
    public static readonly StyledProperty<int> PriorityProperty =
        AvaloniaProperty.Register<RiceStatusBarItem, int>(nameof(Priority));

    /// <summary>The item's name in the "…" menu; its text content, or its tool tip, when not set.</summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<RiceStatusBarItem, string?>(nameof(Title));

    public object? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public RiceStatusKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public int Priority
    {
        get => GetValue(PriorityProperty);
        set => SetValue(PriorityProperty, value);
    }

    public string? Title
    {
        get => GetValue(TitleProperty) ?? Content as string ?? ToolTip.GetTip(this) as string;
        set => SetValue(TitleProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceStatusBarItem);

    /// <summary>Acts as a click: raises <c>Click</c>, runs the <c>Command</c>, opens the <c>Flyout</c>.</summary>
    public void PerformClick() => OnClick();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty)
        {
            PseudoClasses.Set(":accent", Kind == RiceStatusKind.Accent);
            PseudoClasses.Set(":warning", Kind == RiceStatusKind.Warning);
            PseudoClasses.Set(":error", Kind == RiceStatusKind.Error);
        }
        else if (change.Property == IconProperty)
            PseudoClasses.Set(":has-icon", Icon is not null);
        else if (change.Property == PriorityProperty || change.Property == IsVisibleProperty)
            (Parent as Layoutable)?.InvalidateMeasure();
    }
}
