using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// One segment of a <see cref="RiceBreadcrumb"/>: optional <see cref="Icon"/> and the content, with a chevron in front
/// of every segment but the first. Pseudo classes: <c>:first</c>, <c>:last</c> (the current location, not clickable).
/// </summary>
public class RiceBreadcrumbItem : ContentControl
{
    public static readonly StyledProperty<object?> IconProperty =
        RiceCard.IconProperty.AddOwner<RiceBreadcrumbItem>();

    /// <summary>A menu the segment opens on click (the last one too) instead of navigating, e.g. the items next to it.</summary>
    public static readonly StyledProperty<FlyoutBase?> FlyoutProperty =
        AvaloniaProperty.Register<RiceBreadcrumbItem, FlyoutBase?>(nameof(Flyout));

    private bool _isLast;

    public RiceBreadcrumbItem() => Focusable = true;

    /// <summary>An <c>IImage</c>, a <c>MaterialIconKind</c>, a string (e.g. an emoji) or any control.</summary>
    public object? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <inheritdoc cref="FlyoutProperty"/>
    public FlyoutBase? Flyout
    {
        get => GetValue(FlyoutProperty);
        set => SetValue(FlyoutProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceBreadcrumbItem);

    internal void SetPosition(bool isFirst, bool isLast)
    {
        _isLast = isLast;
        PseudoClasses.Set(":first", isFirst);
        PseudoClasses.Set(":last", isLast);
        UpdateCursor();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconProperty)
            PseudoClasses.Set(":has-icon", Icon is not null);
        else if (change.Property == FlyoutProperty)
            UpdateCursor();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!e.Handled && e.InitialPressMouseButton == MouseButton.Left && IsPointerOver)
            Click(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key is Key.Enter or Key.Space)
            Click(e);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ControlAutomationPeer(this);

    internal void UpdateCursor()
    {
        var menu = Flyout is not null || (ItemsControl.ItemsControlFromItemContainer(this) as RiceBreadcrumb)?.FlyoutProvider is not null;
        Cursor = _isLast && !menu ? null : new Cursor(StandardCursorType.Hand);
        PseudoClasses.Set(":has-menu", menu);
    }

    private void Click(global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var breadcrumb = ItemsControl.ItemsControlFromItemContainer(this) as RiceBreadcrumb;
        if ((breadcrumb?.FlyoutOf(this) ?? Flyout) is { } menu)
        {
            e.Handled = true;
            menu.ShowAt(this);
            return;
        }
        if (_isLast)
            return;
        e.Handled = true;
        breadcrumb?.OnItemClicked(this);
    }
}
