using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// Icon button of a <see cref="RiceActivityBar"/>. The <see cref="Icon"/> can be an <c>IImage</c>, a
/// <c>MaterialIconKind</c>, a string (e.g. an emoji) or any control; the text <see cref="Header"/> is shown as tool tip.
/// <see cref="Badge"/> puts a counter or a dot on the icon. Inside the bar's item list the item is selectable;
/// in the footer it works as a button (<see cref="Click"/>, <see cref="Command"/>).
/// </summary>
public class RiceActivityBarItem : ListBoxItem
{
    public static readonly StyledProperty<object?> IconProperty =
        RiceCard.IconProperty.AddOwner<RiceActivityBarItem>();

    /// <summary>Name of the item, shown as tool tip (and in the command palette).</summary>
    public static readonly StyledProperty<object?> HeaderProperty =
        HeaderedContentControl.HeaderProperty.AddOwner<RiceActivityBarItem>();

    /// <summary>
    /// Counter or mark on the icon: a number (more than 99 shows "99+") or text in a pill; <c>true</c> or an empty
    /// string shows a dot; null or <c>false</c> nothing.
    /// </summary>
    public static readonly StyledProperty<object?> BadgeProperty =
        AvaloniaProperty.Register<RiceActivityBarItem, object?>(nameof(Badge));

    public static readonly DirectProperty<RiceActivityBarItem, string?> BadgeTextProperty =
        AvaloniaProperty.RegisterDirect<RiceActivityBarItem, string?>(nameof(BadgeText), o => o.BadgeText);

    public static readonly StyledProperty<Dock> SideProperty =
        RiceActivityBar.SideProperty.AddOwner<RiceActivityBarItem>();

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<RiceActivityBarItem, ICommand?>(nameof(Command));

    public static readonly StyledProperty<object?> CommandParameterProperty =
        AvaloniaProperty.Register<RiceActivityBarItem, object?>(nameof(CommandParameter));

    public static readonly RoutedEvent<RoutedEventArgs> ClickEvent =
        RoutedEvent.Register<RiceActivityBarItem, RoutedEventArgs>(nameof(Click), RoutingStrategies.Bubble);

    /// <summary>A tool window the item opens and hides, see <see cref="Pane"/>.</summary>
    public static readonly StyledProperty<RiceDockPane?> PaneProperty =
        AvaloniaProperty.Register<RiceActivityBarItem, RiceDockPane?>(nameof(Pane));

    private string? _badgeText;
    private IDisposable[] _paneSubscriptions = [];

    public object? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public object? Badge
    {
        get => GetValue(BadgeProperty);
        set => SetValue(BadgeProperty, value);
    }

    /// <summary>The text of the badge pill; empty for a dot, null without a badge.</summary>
    public string? BadgeText
    {
        get => _badgeText;
        private set => SetAndRaise(BadgeTextProperty, ref _badgeText, value);
    }

    public Dock Side
    {
        get => GetValue(SideProperty);
        set => SetValue(SideProperty, value);
    }

    /// <summary>Executed when the item is clicked or activated with Enter/Space.</summary>
    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    /// <summary>
    /// A tool window of a <see cref="RiceDockLayout"/>: a click shows it (a closed one at its place, one behind another
    /// tab comes to the front) or, when it is the tab in front, closes it. The item is lit (<c>:open</c>) while the
    /// pane is in front of its group, takes the pane's <c>Icon</c> and <c>Header</c> unless it has its own, and is not
    /// selected by the bar: put such items in the bar's <c>Header</c> or <c>Footer</c>, or among its items next to
    /// the views.
    /// </summary>
    public RiceDockPane? Pane
    {
        get => GetValue(PaneProperty);
        set => SetValue(PaneProperty, value);
    }

    public event EventHandler<RoutedEventArgs>? Click
    {
        add => AddHandler(ClickEvent, value);
        remove => RemoveHandler(ClickEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceActivityBarItem);

    /// <summary>Acts as if the item was clicked: raises <see cref="Click"/> and runs <see cref="Command"/>.</summary>
    public void PerformClick() => OnClick();

    protected virtual void OnClick()
    {
        if (Pane is { } pane)
        {
            if (pane.IsSelectedInGroup)
                pane.Close();
            else
                pane.Show();
        }
        RaiseEvent(new RoutedEventArgs(ClickEvent));
        if (Command?.CanExecute(CommandParameter) == true)
            Command.Execute(CommandParameter);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (Pane is null)
        {
            base.OnPointerPressed(e);
            return;
        }
        // a pane's item is a button: the bar does not select it
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var clicked = e.InitialPressMouseButton == MouseButton.Left && new Rect(Bounds.Size).Contains(e.GetPosition(this));
        base.OnPointerReleased(e);
        if (clicked)
            OnClick();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var activate = !e.Handled && e.Key is Key.Enter or Key.Space;
        if (activate && Pane is not null)
        {
            OnClick(); // before the bar sees the key: it would select the item
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
        if (activate)
        {
            OnClick();
            e.Handled = true;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == HeaderProperty)
        {
            // The icon has no text next to it, so the header is the tool tip. Style priority keeps a user set tool tip.
            SetValue(ToolTip.TipProperty, Header ?? AvaloniaProperty.UnsetValue, BindingPriority.Style);
        }
        else if (change.Property == BadgeProperty)
        {
            BadgeText = FormatBadge(Badge);
            PseudoClasses.Set(":badge", BadgeText is { Length: > 0 });
            PseudoClasses.Set(":dot", BadgeText is { Length: 0 });
        }
        else if (change.Property == SideProperty)
        {
            PseudoClasses.Set(":right", Side == Dock.Right);
        }
        else if (change.Property == PaneProperty)
        {
            foreach (var subscription in _paneSubscriptions)
                subscription.Dispose();
            _paneSubscriptions = [];
            PseudoClasses.Set(":open", false);
            if (change.GetNewValue<RiceDockPane?>() is { } pane)
            {
                _paneSubscriptions =
                [
                    Bind(IconProperty, pane.GetObservable(RiceDockPane.IconProperty), BindingPriority.Style),
                    Bind(HeaderProperty, pane.GetObservable(HeaderedContentControl.HeaderProperty), BindingPriority.Style),
                    pane.GetObservable(RiceDockPane.IsSelectedInGroupProperty).Subscribe(new Observer<bool>(open => PseudoClasses.Set(":open", open))),
                ];
            }
        }
    }

    private sealed class Observer<T>(Action<T> next) : IObserver<T>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(T value) => next(value);
    }

    /// <summary>
    /// Text of a badge: null for none, empty for a dot, counts above 99 as "99+", zero as none. XAML gives strings,
    /// so "True" / "False" and whole numbers in text count as such too.
    /// </summary>
    internal static string? FormatBadge(object? badge) => badge switch
    {
        null or false => null,
        true => "",
        int or long or short or byte or uint or ulong or ushort or sbyte => FormatCount(Convert.ToDecimal(badge, CultureInfo.InvariantCulture)),
        string text when bool.TryParse(text, out var flag) => flag ? "" : null,
        string text when long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) => FormatCount(count),
        _ => badge.ToString() ?? "",
    };

    private static string? FormatCount(decimal count) => count switch
    {
        <= 0 => null,
        > 99 => "99+",
        _ => count.ToString(CultureInfo.CurrentCulture),
    };
}
