using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Material.Icons;

namespace KD.Avalonia.Rice.Dialogs;

/// <summary>
/// The inside of a dialog: an optional icon, the message, optional custom content and the buttons. Shown by a
/// <see cref="RiceDialogWindow"/> or, where there are no windows, by a <see cref="RiceDialogOverlay"/>.
/// </summary>
internal partial class RiceDialogView : UserControl
{
    private readonly List<(Button Control, DialogButton Button)> _buttons = [];
    private readonly IDialogContent? _dialogContent;

    // Required by the XAML loader / designer.
    public RiceDialogView() : this(new DialogOptions())
    {
    }

    /// <param name="options">What to show.</param>
    /// <param name="renderScaling">Scaling of the screen, for the size of the icon.</param>
    /// <param name="answersKeys">
    /// The buttons answer Enter and Esc themselves, wherever the focus is in the window. An overlay shares its window
    /// with the content below (and with other dialogs), so it handles the keys instead.
    /// </param>
    public RiceDialogView(DialogOptions options, double renderScaling = 1, bool answersKeys = true)
    {
        InitializeComponent();
        ShowIcon(options.Icon, renderScaling);
        MessageText.Text = options.Message;
        MessageText.IsVisible = !string.IsNullOrEmpty(options.Message);
        ContentHost.Content = options.Content;
        ContentHost.ContentTemplate = options.ContentTemplate;
        ContentHost.IsVisible = options.Content is not null;

        foreach (var button in options.Buttons)
        {
            var control = CreateButton(button, answersKeys);
            _buttons.Add((control, button));
            ButtonsPanel.Children.Add(control);
            if (button.IsCancel)
                CancelResult = button.Result;
        }

        _dialogContent = options.Content as IDialogContent ?? (options.Content as Control)?.DataContext as IDialogContent;
        if (_dialogContent is not null)
            _dialogContent.CloseRequested += OnCloseRequested;
    }

    /// <summary>The result of a dialog closed without a button: that of the Esc button, else <see cref="DialogResult.None"/>.</summary>
    public object? CancelResult { get; } = DialogResult.None;

    /// <summary>A button or the content closes the dialog; the argument is the result.</summary>
    public event EventHandler<object?>? CloseRequested;

    public bool HasCancelButton => _buttons.Any(b => b.Button.IsCancel);

    /// <summary>Lets go of the content's view model once the dialog is closed.</summary>
    public void Release()
    {
        if (_dialogContent is not null)
            _dialogContent.CloseRequested -= OnCloseRequested;
    }

    /// <summary>Clicks the default or the cancel button; false when there is none or it is disabled.</summary>
    public bool Click(bool cancel)
    {
        var (control, _) = _buttons.FirstOrDefault(b => cancel ? b.Button.IsCancel : b.Button.IsDefault);
        if (control is not { IsEffectivelyEnabled: true, Command: { } command } || !command.CanExecute(control.CommandParameter))
            return false;
        command.Execute(control.CommandParameter);
        return true;
    }

    /// <summary>Focuses the first field of the content, else the default button, unless the content took the focus itself.</summary>
    public void FocusFirst(InputElement fallback)
    {
        if (IsKeyboardFocusWithin)
            return;
        var field = ContentHost.GetVisualDescendants().OfType<InputElement>()
            .FirstOrDefault(i => i is { Focusable: true, IsTabStop: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true });
        var button = _buttons.FirstOrDefault(b => b.Button.IsDefault).Control ?? _buttons.FirstOrDefault().Control;
        if (field?.Focus() != true && button?.Focus() != true)
            fallback.Focus();
    }

    private void OnCloseRequested(object? sender, object? result) => CloseRequested?.Invoke(this, result);

    private void ShowIcon(DialogIcon icon, double renderScaling)
    {
        IconPresenter.IsVisible = icon != DialogIcon.None;
        if (icon == DialogIcon.None)
            return;
        var image = SystemDialogIcons.Get(icon, (int)IconPresenter.Width, renderScaling);
        if (image is not null)
        {
            IconPresenter.Content = image;
            return;
        }
        (IconPresenter.Content, var colorClass) = icon switch
        {
            DialogIcon.Question => (MaterialIconKind.HelpCircle, "accent"),
            DialogIcon.Information => (MaterialIconKind.Information, "accent"),
            DialogIcon.Warning => (MaterialIconKind.Alert, "warning"),
            _ => (MaterialIconKind.CloseCircle, "danger"),
        };
        IconPresenter.Classes.Add(colorClass);
    }

    private Button CreateButton(DialogButton button, bool answersKeys)
    {
        var control = new Button
        {
            Content = button.Text,
            MinWidth = 88,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            IsDefault = answersKeys && button.IsDefault,
            IsCancel = answersKeys && button.IsCancel,
            Command = new ButtonCommand(this, button),
            CommandParameter = button.CommandParameter,
        };
        control.Classes.Set("accent", button.IsAccent);
        return control;
    }

    // Runs the button's own command first, then closes the dialog; CanExecute comes from the button's command.
    private sealed class ButtonCommand(RiceDialogView view, DialogButton button) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add
            {
                if (button.Command is not null)
                    button.Command.CanExecuteChanged += value;
            }
            remove
            {
                if (button.Command is not null)
                    button.Command.CanExecuteChanged -= value;
            }
        }

        public bool CanExecute(object? parameter) => button.Command?.CanExecute(parameter) ?? true;

        public void Execute(object? parameter)
        {
            button.Command?.Execute(parameter);
            if (button.ClosesDialog)
                view.CloseRequested?.Invoke(view, button.Result);
        }
    }
}
