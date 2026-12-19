using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Dialogs;

namespace KD.Avalonia.Rice.Headless.Tests;

public class DialogOverlayTests
{
    private sealed class Command(Action run, bool enabled = true) : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => enabled;

        public void Execute(object? parameter) => run();
    }

    private sealed class Closer : IDialogContent
    {
        public event EventHandler<object?>? CloseRequested;

        public bool IsWatched => CloseRequested is not null;

        public void Close(object? result) => CloseRequested?.Invoke(this, result);
    }

    private static (Window Window, TextBox Below) Open(double width = 800, double height = 600)
    {
        var below = new TextBox();
        var window = new RiceWindow { Width = width, Height = height, Content = new StackPanel { Children = { below } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        below.Focus();
        return (window, below);
    }

    private static Task<object?> Show(Window owner, DialogOptions options)
    {
        options.Presentation = DialogPresentation.Overlay;
        var task = RiceDialog.ShowAsync(options, owner);
        Dispatcher.UIThread.RunJobs();
        return task;
    }

    private static void Press(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static object? Result(Task<object?> dialog)
    {
        Dispatcher.UIThread.RunJobs();
        Assert.True(dialog.IsCompletedSuccessfully);
        return dialog.Result;
    }

    private static DialogOptions YesNo => new() { Message = "Sure?", Icon = DialogIcon.Question, Buttons = DialogButtons.YesNo.ToButtons() };

    [AvaloniaTheory]
    [InlineData(PhysicalKey.Enter, DialogResult.Yes)]
    [InlineData(PhysicalKey.Escape, DialogResult.No)]
    public void Enter_and_escape_answer_and_the_focus_goes_back(PhysicalKey key, DialogResult expected)
    {
        var (window, below) = Open();
        var dialog = Show(window, YesNo);
        Assert.Empty(window.OwnedWindows);
        Assert.False(below.IsFocused);

        Press(window, key);

        Assert.Equal(expected, Result(dialog));
        Assert.Null(RiceDialogOverlay.Top(window));
        Assert.True(below.IsFocused);
        window.Close();
    }

    [AvaloniaFact]
    public void Tab_stays_in_the_dialog_and_keys_do_not_reach_the_content_below()
    {
        var (window, below) = Open();
        var dialog = Show(window, YesNo);
        var top = RiceDialogOverlay.Top(window)!;
        for (var i = 0; i < 10; i++)
        {
            Press(window, PhysicalKey.Tab, i % 3 == 0 ? RawInputModifiers.Shift : RawInputModifiers.None);
            Assert.True(top.View.IsKeyboardFocusWithin, $"step {i}");
        }

        below.Focus(); // e.g. by the application
        Press(window, PhysicalKey.A);
        Assert.True(top.View.IsKeyboardFocusWithin);
        Assert.True(string.IsNullOrEmpty(below.Text));
        Assert.False(dialog.IsCompleted);
        window.Close();
    }

    [AvaloniaFact]
    public void Nested_dialogs_close_from_the_top()
    {
        var (window, _) = Open();
        var first = Show(window, YesNo);
        var second = Show(window, new DialogOptions { Message = "Really?", Buttons = DialogButtons.OkCancel.ToButtons() });

        Press(window, PhysicalKey.Enter);
        Assert.Equal(DialogResult.Ok, Result(second));
        Assert.False(first.IsCompleted);
        Assert.True(RiceDialogOverlay.Top(window)!.View.IsKeyboardFocusWithin);

        Press(window, PhysicalKey.Escape);
        Assert.Equal(DialogResult.No, Result(first));
        window.Close();
    }

    [AvaloniaFact]
    public void Commands_run_and_decide_whether_the_dialog_closes()
    {
        var (window, _) = Open();
        var ran = 0;
        var dialog = Show(window, new DialogOptions
        {
            Buttons =
            [
                new DialogButton("Check", "checked") { IsDefault = true, ClosesDialog = false, Command = new Command(() => ran++) },
                new DialogButton("Never", "never") { IsCancel = true, Command = new Command(() => ran += 100, enabled: false) },
            ],
        });

        Press(window, PhysicalKey.Enter);
        Press(window, PhysicalKey.Escape);
        Assert.Equal(1, ran);
        Assert.False(dialog.IsCompleted);
        var buttons = RiceDialogOverlay.Top(window)!.GetVisualDescendants().OfType<Button>().ToList();
        Assert.Equal([true, false], buttons.Select(b => b.IsEffectivelyEnabled));
        window.Close();
        // Nobody can answer any more: the task ends with the result of the cancel button.
        Assert.Equal("never", Result(dialog));
    }

    [AvaloniaFact]
    public void A_view_model_closes_the_dialog_and_is_let_go()
    {
        var (window, _) = Open();
        var model = new Closer();
        var box = new TextBox { DataContext = model, AcceptsReturn = true };
        var dialog = Show(window, new DialogOptions { Content = box, Buttons = DialogButtons.OkCancel.ToButtons() });
        Assert.True(box.IsFocused); // the first field of the content

        Press(window, PhysicalKey.Enter); // a new line, not the default button
        Assert.False(dialog.IsCompleted);

        model.Close("done");
        Assert.Equal("done", Result(dialog));
        Assert.False(model.IsWatched);
        window.Close();
    }

    [AvaloniaFact]
    public void A_click_beside_the_dialog_closes_it_only_when_asked()
    {
        var (window, _) = Open();
        var modal = Show(window, YesNo);
        Click(window, new Point(40, 300));
        Dispatcher.UIThread.RunJobs();
        Assert.False(modal.IsCompleted);
        Press(window, PhysicalKey.Escape);

        var options = YesNo;
        options.CloseOnOverlayClick = true;
        var light = Show(window, options);
        Click(window, new Point(40, 300));
        Assert.Equal(DialogResult.No, Result(light));
        window.Close();
    }

    [AvaloniaFact]
    public void The_dialog_stays_inside_a_small_screen_with_its_buttons_in_sight()
    {
        var (window, _) = Open(320, 260);
        _ = Show(window, new DialogOptions { Content = new Border { Height = 900 }, Buttons = DialogButtons.OkCancel.ToButtons() });
        var top = RiceDialogOverlay.Top(window)!;

        var frame = top.Frame.Bounds;
        Assert.True(frame.Left >= 16 && frame.Right <= top.Bounds.Width - 16 + 0.5 && frame.Top >= 15.5 && frame.Bottom <= top.Bounds.Height - 15.5, frame.ToString());
        var button = top.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, RiceStrings.Ok));
        Assert.True(button.TranslatePoint(new Point(0, button.Bounds.Height), top)!.Value.Y < frame.Bottom);
        window.Close();
    }

    [AvaloniaFact]
    public void A_window_still_gets_a_dialog_window()
    {
        var (window, _) = Open();
        var dialog = RiceDialog.ShowAsync(YesNo, (TopLevel)window);
        Dispatcher.UIThread.RunJobs();

        var shown = Assert.IsType<RiceDialogWindow>(Assert.Single(window.OwnedWindows));
        Assert.Null(RiceDialogOverlay.Top(window));
        shown.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Equal(DialogResult.No, Result(dialog));
        window.Close();
    }
}
