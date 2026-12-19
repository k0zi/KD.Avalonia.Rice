using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls.AiChat;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>
/// The AI chat as a coding agent's window uses it: Ctrl+Enter queues, ↑ recalls, Shift+Enter continues a list, files
/// dropped with Shift become paths, sent files are clickable, the work of an answer folds, the place read stays.
/// </summary>
public class AiChatComposerViewTests
{
    private static (Window Window, RiceAiChat Chat, TextBox Box) Show(RiceAiChat chat, double width = 700, double height = 500)
    {
        var window = new Window { Width = width, Height = height, Content = chat };
        window.Show();
        Settle(window);
        var box = window.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_TextBox");
        return (window, chat, box);
    }

    private static void Settle(Window window)
    {
        for (var i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    // Real files in a folder of the test: storage items cannot be made up.
    private static void Drop(Window window, RiceAiChat chat, KeyModifiers modifiers, params string[] paths)
    {
        var data = new DataTransfer();
        foreach (var path in paths)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "x");
            var file = window.StorageProvider.TryGetFileFromPathAsync(new Uri(path)).GetAwaiter().GetResult()
                       ?? throw new InvalidOperationException("no storage provider");
            data.Add(DataTransferItem.CreateFile(file));
        }
        chat.RaiseEvent(new DragEventArgs(DragDrop.DropEvent, data, chat, default, modifiers));
    }

    [AvaloniaFact]
    public void Ctrl_Enter_queues_the_prompt_and_Enter_sends_it()
    {
        var (window, chat, box) = Show(new RiceAiChat { IsBusy = true, AllowSubmitWhileBusy = true });
        var prompts = new List<RiceAiPrompt>();
        chat.PromptSubmitted += (_, e) => prompts.Add(e.Prompt);
        box.Focus();

        chat.Text = "after this";
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.Control);
        chat.Text = "steer now";
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Settle(window);

        Assert.Collection(prompts,
            p => Assert.Equal(("after this", true, true), (p.Text, p.Queue, p.WhileBusy)),
            p => Assert.Equal(("steer now", false, true), (p.Text, p.Queue, p.WhileBusy)));
        Assert.True(string.IsNullOrEmpty(chat.Text));
        window.Close();
    }

    [AvaloniaFact]
    public void Up_recalls_what_was_sent_and_Down_goes_back_to_the_draft()
    {
        var messages = new ObservableCollection<RiceAiMessage>
        {
            new(RiceAiRole.User, "first"), new(RiceAiRole.Assistant, "an answer"), new(RiceAiRole.User, "second"),
        };
        var (window, chat, box) = Show(new RiceAiChat { ItemsSource = messages });
        box.Focus();
        chat.Text = "draft";
        Settle(window);
        box.CaretIndex = 0;

        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.Equal("second", chat.Text);
        Assert.Equal(6, box.CaretIndex);
        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.Equal("first", chat.Text);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.Equal("draft", chat.Text);

        chat.PromptHistory = ["from another conversation"];
        chat.Text = "";                                                         // typing starts from the newest again
        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.Equal("from another conversation", chat.Text);

        chat.AllowPromptHistory = false;
        chat.Text = "";
        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.Equal("", chat.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void Shift_Enter_on_a_list_item_starts_the_next_one()
    {
        var (window, chat, box) = Show(new RiceAiChat());
        box.Focus();
        chat.Text = "Steps:\n1. build";
        Settle(window);
        box.CaretIndex = chat.Text.Length;

        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.Shift);
        Settle(window);

        Assert.Equal("Steps:\n1. build\n2. ", chat.Text);
        Assert.Equal(chat.Text.Length, box.CaretIndex);
        window.Close();
    }

    [AvaloniaFact]
    public void Text_and_paths_go_in_at_the_caret()
    {
        var (window, chat, box) = Show(new RiceAiChat());
        chat.Text = "look at now";
        Settle(window);
        box.CaretIndex = 7;

        chat.InsertPaths(["/src/My App/a.cs", "/src/b.cs"]);
        Assert.Equal("look at \"/src/My App/a.cs\" /src/b.cs now", chat.Text);
        Assert.Equal(37, chat.CaretIndex);

        chat.InsertText("!");
        Assert.Equal("look at \"/src/My App/a.cs\" /src/b.cs !now", chat.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void Dropped_files_attach_with_Shift_their_paths_go_in_and_the_application_can_take_them()
    {
        var (window, chat, box) = Show(new RiceAiChat());
        var folder = Path.Combine(Path.GetTempPath(), "rice-ai-drop-" + Guid.NewGuid().ToString("N"), "My Files");
        var notes = Path.Combine(folder, "notes.txt");

        Drop(window, chat, KeyModifiers.None, notes, Path.Combine(folder, "data.csv"));
        Settle(window);
        Assert.Equal(new[] { "notes.txt", "data.csv" }, chat.Attachments.Select(a => a.Name));
        Assert.Equal(notes, chat.Attachments[0].Path);

        chat.Attachments.Clear();
        chat.Text = "see";
        Settle(window);
        box.CaretIndex = 3;
        Drop(window, chat, KeyModifiers.Shift, notes);
        Settle(window);
        Assert.Equal($"see \"{notes}\" ", chat.Text);
        Assert.Empty(chat.Attachments);

        RiceAiFilesEventArgs? received = null;
        chat.FilesReceived += (_, e) =>
        {
            received = e;
            e.Handled = true;
        };
        Drop(window, chat, KeyModifiers.None, notes, Path.Combine(folder, "b.cs"));
        Settle(window);
        Assert.Equal(2, received?.Files.Count);
        Assert.False(received?.IsPasted);
        Assert.Empty(chat.Attachments);                                         // the application took them
        window.Close();
        Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
    }

    [AvaloniaFact]
    public void A_sent_file_is_clickable_and_has_a_context_menu_of_the_application()
    {
        var picture = new RiceAiAttachment { Name = "shot.png", Path = "/tmp/shot.png", MimeType = "image/png" };
        var user = new RiceAiMessage(RiceAiRole.User, "what is this?");
        user.Attachments.Add(picture);
        var (window, chat, _) = Show(new RiceAiChat { ItemsSource = new ObservableCollection<RiceAiMessage> { user } });
        RiceAiAttachmentEventArgs? clicked = null;
        RiceAiAttachmentEventArgs? context = null;
        chat.AttachmentClicked += (_, e) => clicked = e;
        chat.AttachmentContextRequested += (_, e) =>
        {
            context = e;
            e.Handled = true;
        };

        var chip = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("ai-chip") && b.DataContext == picture);
        var center = chip.TranslatePoint(new Point(chip.Bounds.Width / 2, chip.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Settle(window);

        Assert.Same(picture, clicked?.Attachment);
        Assert.Same(user, clicked?.Message);
        Assert.Same(chip, clicked?.Target);

        var request = new ContextRequestedEventArgs();
        chip.RaiseEvent(request);
        Assert.Same(picture, context?.Attachment);
        Assert.True(request.Handled);

        // In the prompt box: no message; its remove button is not a click on the file.
        clicked = null;
        var pending = new RiceAiAttachment { Name = "draft.txt" };
        chat.Attachments.Add(pending);
        Settle(window);
        var composerChip = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("ai-chip") && b.DataContext == pending);
        var remove = composerChip.GetVisualDescendants().OfType<Button>().Single();
        var removeCenter = remove.TranslatePoint(new Point(remove.Bounds.Width / 2, remove.Bounds.Height / 2), window)!.Value;
        window.MouseDown(removeCenter, MouseButton.Left);
        window.MouseUp(removeCenter, MouseButton.Left);
        Settle(window);
        Assert.Null(clicked);
        Assert.Empty(chat.Attachments);
        window.Close();
    }

    [AvaloniaFact]
    public void The_work_of_an_answer_folds_into_one_line_that_opens()
    {
        var answer = RiceAiMessage.StartAssistant();
        answer.AddToolCall("grep", "Search the code").Complete("found");
        answer.AppendText("It is in App.cs.");
        answer.Complete();
        var steps = answer.CollapseSteps(TimeSpan.FromSeconds(3))!;
        var (window, _, _) = Show(new RiceAiChat { ItemsSource = new ObservableCollection<RiceAiMessage> { answer } });

        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Worked for 3 s · 1 tool" && t.IsEffectivelyVisible);
        bool ToolShown() => window.GetVisualDescendants().OfType<Border>().Any(b => b.Classes.Contains("ai-tool") && b.IsEffectivelyVisible);
        Assert.False(ToolShown());

        steps.IsExpanded = true;
        Settle(window);
        Assert.True(ToolShown());                                               // the tool card, with the parts' own template
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_narrower_window_keeps_the_message_read_at_the_top(bool keep)
    {
        var long_ = string.Join(' ', Enumerable.Repeat("words that wrap when the window gets narrower", 6));
        var messages = new ObservableCollection<RiceAiMessage>();
        for (var i = 0; i < 24; i++)
            messages.Add(new RiceAiMessage(i % 2 == 0 ? RiceAiRole.User : RiceAiRole.Assistant, $"Message {i}. {long_}"));
        var (window, chat, _) = Show(new RiceAiChat { ItemsSource = messages, KeepReadingPosition = keep }, 800, 500);
        var scroller = chat.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "PART_ScrollViewer" && s.TemplatedParent == chat);
        var items = chat.GetVisualDescendants().OfType<ItemsControl>().Single(c => c.Name == "PART_ItemsControl");
        var read = items.ContainerFromIndex(12)!;
        double TopOf(Control c) => c.TranslatePoint(default, items)!.Value.Y;

        scroller.Offset = new Vector(0, TopOf(read));
        Settle(window);
        Assert.Equal(TopOf(read), scroller.Offset.Y, 1);

        window.Width = 420;
        Settle(window);

        if (keep)
            Assert.Equal(TopOf(read), scroller.Offset.Y, 1);
        else
            Assert.True(Math.Abs(TopOf(read) - scroller.Offset.Y) > 20);
        window.Close();
    }
}
