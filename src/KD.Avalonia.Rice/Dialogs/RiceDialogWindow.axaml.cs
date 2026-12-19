using Avalonia.Input;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Dialogs;

/// <summary>
/// Dialog window without a title bar: an optional icon, the message, optional custom content and the buttons.
/// Usually opened through <see cref="RiceDialog"/>; drag it by its background.
/// </summary>
public partial class RiceDialogWindow : RiceWindow
{
    private readonly RiceDialogView _view;

    // Required by the XAML loader / designer.
    public RiceDialogWindow() : this(new DialogOptions())
    {
    }

    public RiceDialogWindow(DialogOptions options, double renderScaling = 1)
    {
        InitializeComponent();
        if (options.Title is { } title)
            Title = title;
        Width = options.Width;
        MaxWidth = options.MaxWidth;
        _view = new RiceDialogView(options, renderScaling);
        _view.CloseRequested += (_, result) =>
        {
            Result = result;
            Close(result);
        };
        Result = _view.CancelResult;
        Content = _view;
    }

    /// <summary>
    /// Result of the button that closed the dialog, or of the Esc button (else <see cref="DialogResult.None"/>)
    /// when it was closed otherwise.
    /// </summary>
    public object? Result { get; private set; }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.Handled && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
            e.Handled = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _view.Release();
    }
}
