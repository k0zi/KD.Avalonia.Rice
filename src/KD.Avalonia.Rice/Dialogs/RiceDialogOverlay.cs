using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Dialogs;

/// <summary>
/// A dialog over the content of a top level, for platforms without windows: in its overlay layer, on a dimmed backdrop
/// that keeps the pointer, the keyboard and the focus away from what is below. Dialogs opened from a dialog stack.
/// </summary>
internal sealed class RiceDialogOverlay : Panel
{
    private const double ScreenMargin = 16;

    private static readonly ConditionalWeakTable<TopLevel, List<RiceDialogOverlay>> Stacks = new();

    private readonly TaskCompletionSource<object?> _closed = new();
    private readonly TopLevel _topLevel;
    private readonly OverlayLayer _layer;
    private readonly DialogOptions _options;
    private readonly RiceDialogView _view;
    private readonly Border _frame;
    private readonly IInputElement? _previousFocus;
    private bool _isClosing;

    private RiceDialogOverlay(TopLevel topLevel, OverlayLayer layer, DialogOptions options)
    {
        _topLevel = topLevel;
        _layer = layer;
        _options = options;
        _previousFocus = topLevel.FocusManager?.GetFocusedElement();
        _view = new RiceDialogView(options, topLevel.RenderScaling, answersKeys: false);
        _view.CloseRequested += (_, result) => Close(result);

        var backdrop = new Border();
        backdrop.Bind(Border.BackgroundProperty, backdrop.GetResourceObservable("RiceBackdropBrush"));
        backdrop.PointerPressed += OnBackdropPressed;
        Children.Add(backdrop);

        _frame = new DialogFrame(options.Title ?? options.Message)
        {
            Child = _view,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = true,
            IsTabStop = false,
            FocusAdorner = null,
        };
        _frame.Bind(Border.BackgroundProperty, _frame.GetResourceObservable("RiceBackgroundBrush"));
        _frame.Bind(Border.BorderBrushProperty, _frame.GetResourceObservable("RiceBorderBrush"));
        _frame.Bind(Border.BoxShadowProperty, _frame.GetResourceObservable("RiceDialogShadow"));
        _frame.Bind(Border.CornerRadiusProperty, _frame.GetResourceObservable("RiceWindowCornerRadius"));
        KeyboardNavigation.SetTabNavigation(_frame, KeyboardNavigationMode.Cycle);
        Children.Add(_frame);
        AddHandler(KeyDownEvent, OnDialogKeyDown);
        Opacity = 0;
        Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(120) }];
    }

    /// <summary>The dialog on top of the others of a top level, the only one that takes input.</summary>
    internal static RiceDialogOverlay? Top(TopLevel topLevel) =>
        Stacks.TryGetValue(topLevel, out var stack) ? stack.LastOrDefault() : null;

    internal RiceDialogView View => _view;

    internal Border Frame => _frame;

    public static Task<object?> ShowAsync(DialogOptions options, TopLevel owner)
    {
        if (OverlayLayer.GetOverlayLayer(owner) is not { } layer)
            throw new InvalidOperationException("The owner of the dialog has no overlay layer: it is not shown yet, or its template has no VisualLayerManager.");
        var overlay = new RiceDialogOverlay(owner, layer, options);
        overlay.Open();
        return overlay._closed.Task;
    }

    private void Open()
    {
        var stack = Stacks.GetOrCreateValue(_topLevel);
        stack.Add(this);
        _layer.PropertyChanged += OnLayerPropertyChanged;
        _topLevel.AddHandler(KeyDownEvent, OnTopLevelKeyDown, RoutingStrategies.Tunnel);
        Fit();
        _layer.Children.Add(this);
        // The template of the content is applied on the next layout pass.
        Dispatcher.UIThread.Post(() =>
        {
            Opacity = 1;
            if (!_isClosing && Top(_topLevel) == this)
                _view.FocusFirst(_frame);
        }, DispatcherPriority.Loaded);
    }

    private void Close(object? result)
    {
        if (_isClosing)
            return;
        Leave();
        _layer.Children.Remove(this);
        if (_previousFocus is InputElement previous && previous.IsAttachedToVisualTree())
            previous.Focus();
        _closed.TrySetResult(result);
    }

    private void Leave()
    {
        _isClosing = true;
        if (Stacks.TryGetValue(_topLevel, out var stack))
            stack.Remove(this);
        _layer.PropertyChanged -= OnLayerPropertyChanged;
        _topLevel.RemoveHandler(KeyDownEvent, OnTopLevelKeyDown);
        _view.Release();
    }

    // The top level went away with the dialog open: nobody can answer any more.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_isClosing)
            return;
        Leave();
        _closed.TrySetResult(_view.CancelResult);
    }

    private void OnBackdropPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        if (_options.CloseOnOverlayClick)
            Dismiss();
        else if (!_view.IsKeyboardFocusWithin)
            _view.FocusFirst(_frame);
    }

    // Like Esc: through the cancel button, so its command runs; without one the dialog just closes.
    private void Dismiss()
    {
        if (!_view.Click(cancel: true) && !_view.HasCancelButton)
            Close(_view.CancelResult);
    }

    // Enter and Esc that nothing in the dialog used (a text box with several lines keeps its Enter).
    private void OnDialogKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || Top(_topLevel) != this)
            return;
        e.Handled = e.Key switch
        {
            Key.Enter => _view.Click(cancel: false),
            Key.Escape => _view.Click(cancel: true),
            _ => false,
        };
    }

    // Keys typed while the focus is somewhere below the dialog do not reach it: the dialog takes the focus back.
    private void OnTopLevelKeyDown(object? sender, KeyEventArgs e)
    {
        if (Top(_topLevel) != this || e.Source is not Visual source)
            return;
        if (IsInDialog(source))
            return;
        e.Handled = true;
        _view.FocusFirst(_frame);
        if (e.Key is Key.Enter or Key.Escape)
            _view.Click(cancel: e.Key == Key.Escape);
    }

    // Popups (the list of a combo box in the dialog) are in a layer of their own: only their logical parent is in here.
    private bool IsInDialog(Visual source) => source.GetSelfAndVisualAncestors()
        .Any(v => v == _frame || v is ILogical logical && logical.GetLogicalAncestors().Contains(_frame));

    // The overlay layer is a canvas: the dialog is sized to it and stays inside the screen.
    private void OnLayerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty)
            Fit();
    }

    private void Fit()
    {
        (Width, Height) = (_layer.Bounds.Width, _layer.Bounds.Height);
        _frame.Width = Math.Max(0, Math.Min(Math.Min(_options.Width, _options.MaxWidth), Width - 2 * ScreenMargin));
        _frame.MaxHeight = Math.Max(0, Height - 2 * ScreenMargin);
    }

    /// <summary>The visible dialog, a window for a screen reader.</summary>
    private sealed class DialogFrame : Border
    {
        public DialogFrame(string? name)
        {
            AutomationProperties.SetName(this, name ?? "");
            AutomationProperties.SetControlTypeOverride(this, AutomationControlType.Window);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new ControlAutomationPeer(this);
    }
}
