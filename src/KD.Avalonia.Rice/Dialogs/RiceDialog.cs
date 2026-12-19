using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace KD.Avalonia.Rice.Dialogs;

/// <summary>
/// Shows modal dialogs: messages and questions with the system icons, standard or custom buttons, or a custom view with
/// its view model. Without an owner the active window of the application owns the dialog. On a desktop a dialog is a
/// <see cref="RiceDialogWindow"/>; in a single view application (browser, mobile) it is shown over the content of the
/// main view, see <see cref="DialogOptions.Presentation"/>.
/// </summary>
public static class RiceDialog
{
    public static async Task<DialogResult> ShowAsync(string message, DialogIcon icon = DialogIcon.None,
        DialogButtons buttons = DialogButtons.Ok, string? title = null, Window? owner = null) =>
        await ShowAsync(new DialogOptions { Message = message, Icon = icon, Buttons = buttons.ToButtons(), Title = title }, owner)
            is DialogResult result ? result : DialogResult.None;

    public static Task ShowInfoAsync(string message, string? title = null, Window? owner = null) =>
        ShowAsync(message, DialogIcon.Information, DialogButtons.Ok, title, owner);

    public static Task ShowWarningAsync(string message, string? title = null, Window? owner = null) =>
        ShowAsync(message, DialogIcon.Warning, DialogButtons.Ok, title, owner);

    public static Task ShowErrorAsync(string message, string? title = null, Window? owner = null) =>
        ShowAsync(message, DialogIcon.Error, DialogButtons.Ok, title, owner);

    /// <summary>A Yes / No question; true when the answer is Yes.</summary>
    public static async Task<bool> AskAsync(string question, string? title = null, Window? owner = null) =>
        await ShowAsync(question, DialogIcon.Question, DialogButtons.YesNo, title, owner) == DialogResult.Yes;

    /// <summary>Shows a dialog; returns the <see cref="DialogButton.Result"/> of the button that closed it.</summary>
    public static Task<object?> ShowAsync(DialogOptions options, Window? owner = null) => ShowAsync(options, (TopLevel?)owner);

    /// <summary>
    /// Shows a dialog owned by any top level, e.g. <c>TopLevel.GetTopLevel(this)</c> of a view that runs in a window and
    /// in a browser alike; null: the active one. Returns the <see cref="DialogButton.Result"/> of the button that closed it.
    /// </summary>
    public static async Task<object?> ShowAsync(DialogOptions options, TopLevel? owner)
    {
        owner ??= ActiveTopLevel();
        if (UsesOverlay(options.Presentation, owner))
            return await RiceDialogOverlay.ShowAsync(options, owner ?? throw new InvalidOperationException(
                "A dialog over the content needs an owner: the application has no window or main view on screen."));
        return await ShowWindowAsync(options, owner as Window);
    }

    /// <summary>As the message dialog with a window, owned by any top level (null: the active one).</summary>
    public static async Task<DialogResult> ShowAsync(string message, DialogIcon icon, DialogButtons buttons, string? title, TopLevel? owner) =>
        await ShowAsync(new DialogOptions { Message = message, Icon = icon, Buttons = buttons.ToButtons(), Title = title }, owner)
            is DialogResult result ? result : DialogResult.None;

    /// <summary>A Yes / No question owned by any top level (null: the active one); true when the answer is Yes.</summary>
    public static async Task<bool> AskAsync(string question, string? title, TopLevel? owner) =>
        await ShowAsync(question, DialogIcon.Question, DialogButtons.YesNo, title, owner) == DialogResult.Yes;

    // A browser has no windows; a top level that is no window cannot own one.
    private static bool UsesOverlay(DialogPresentation presentation, TopLevel? owner) => presentation switch
    {
        DialogPresentation.Window => false,
        DialogPresentation.Overlay => true,
        _ => owner is null ? Application.Current?.ApplicationLifetime is ISingleViewApplicationLifetime : owner is not Window,
    };

    private static async Task<object?> ShowWindowAsync(DialogOptions options, Window? owner)
    {
        var dialog = new RiceDialogWindow(options, owner?.RenderScaling ?? 1);
        if (owner is not null)
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            var closed = new TaskCompletionSource();
            dialog.Closed += (_, _) => closed.TrySetResult();
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            dialog.Show();
            await closed.Task;
        }
        return dialog.Result;
    }

    /// <summary>
    /// Shows a new <typeparamref name="TView"/> with <paramref name="viewModel"/> as its data context.
    /// A view model implementing <see cref="IDialogContent"/> can close the dialog itself.
    /// </summary>
    public static Task<object?> ShowAsync<TView>(object viewModel, IEnumerable<DialogButton> buttons,
        DialogIcon icon = DialogIcon.None, string? message = null, string? title = null, Window? owner = null)
        where TView : Control, new() =>
        ShowAsync<TView>(viewModel, buttons, icon, message, title, (TopLevel?)owner);

    /// <summary>As the view and view model dialog with a window, owned by any top level (null: the active one).</summary>
    public static Task<object?> ShowAsync<TView>(object viewModel, IEnumerable<DialogButton> buttons,
        DialogIcon icon, string? message, string? title, TopLevel? owner)
        where TView : Control, new() =>
        ShowAsync(new DialogOptions
        {
            Content = new TView { DataContext = viewModel },
            Buttons = buttons.ToList(),
            Icon = icon,
            Message = message,
            Title = title,
        }, owner);

    internal static Window? ActiveWindow() =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.Windows.FirstOrDefault(w => w.IsActive) ?? desktop.MainWindow
            : null;

    // A single view application has no window, only the top level its main view is in.
    internal static TopLevel? ActiveTopLevel() =>
        ActiveWindow()
        ?? (Application.Current?.ApplicationLifetime is ISingleViewApplicationLifetime { MainView: { } view }
            ? TopLevel.GetTopLevel(view)
            : null);
}
