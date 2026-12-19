using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls.AiChat;
using KD.Avalonia.Rice.Controls.Markdowns;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>The AI chat on screen: sending while busy, the application's message buttons, the latest button, the inline suggestion, find.</summary>
public class AiChatViewTests
{
    private sealed class Command(Action<RiceAiMessage> run) : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => parameter is RiceAiMessage;

        public void Execute(object? parameter) => run((RiceAiMessage)parameter!);
    }

    private static (Window Window, RiceAiChat Chat) Show(RiceAiChat chat, double height = 500)
    {
        var window = new Window { Width = 700, Height = height, Content = chat };
        window.Show();
        Settle(window);
        return (window, chat);
    }

    // The conversation's own scroll viewer (the prompt box has one of the same name).
    private static ScrollViewer Conversation(RiceAiChat chat) =>
        chat.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "PART_ScrollViewer" && s.TemplatedParent == chat);

    private static void Settle(Window window)
    {
        for (var i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    [AvaloniaFact]
    public void While_busy_a_typed_prompt_is_sent_and_an_empty_box_stops()
    {
        var messages = new ObservableCollection<RiceAiMessage> { new(RiceAiRole.User, "first") };
        var (window, chat) = Show(new RiceAiChat { ItemsSource = messages, IsBusy = true, AllowSubmitWhileBusy = true });
        var prompts = new List<RiceAiPrompt>();
        var stops = 0;
        chat.PromptSubmitted += (_, e) =>
        {
            prompts.Add(e.Prompt);
            messages.Add(new RiceAiMessage(RiceAiRole.User, e.Prompt.Text) { IsQueued = e.Prompt.WhileBusy });
        };
        chat.StopRequested += (_, _) => stops++;
        var send = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_SendButton");

        Assert.Equal(RiceStrings.AiChatStop, ToolTip.GetTip(send));            // nothing typed: the button stops
        chat.Text = "next";
        Settle(window);
        Assert.Equal(RiceStrings.AiChatSendWhileBusy, ToolTip.GetTip(send));
        send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(window);

        Assert.True(Assert.Single(prompts).WhileBusy);
        Assert.Equal(0, stops);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == RiceStrings.AiChatQueued && t.IsEffectivelyVisible);
        send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, stops);                                                 // the box is empty again: it stops
        window.Close();
    }

    [AvaloniaFact]
    public void Message_buttons_of_the_application_run_with_their_message()
    {
        var user = new RiceAiMessage(RiceAiRole.User, "question");
        var answer = new RiceAiMessage(RiceAiRole.Assistant, "answer");
        RiceAiMessage? rewound = null;
        var back = new RiceAiMessageAction("Back to here", Material.Icons.MaterialIconKind.Undo, new Command(m => rewound = m))
        {
            Role = RiceAiRole.User,
        };
        var (window, chat) = Show(new RiceAiChat { ItemsSource = new ObservableCollection<RiceAiMessage> { user, answer }, MessageActions = [back] });
        RiceAiMessageActionEventArgs? invoked = null;
        chat.MessageActionInvoked += (_, e) => invoked = e;

        var button = Assert.Single(window.GetVisualDescendants().OfType<Button>(), b => b.Tag as string == "message-action");
        Assert.Equal("Back to here", ToolTip.GetTip(button));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Same(user, rewound);
        Assert.Same(user, invoked?.Message);
        Assert.Same(back, invoked?.Action);
        window.Close();
    }

    [AvaloniaFact]
    public void Tab_takes_the_inline_suggestion_shown_in_the_empty_box()
    {
        var (window, chat) = Show(new RiceAiChat { InlineSuggestion = "Add tests for it" });
        var box = window.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_TextBox");
        Assert.Equal("Add tests for it", box.PlaceholderText);

        box.Focus();
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Settle(window);
        Assert.Equal("Add tests for it", chat.Text);
        Assert.Equal(16, box.CaretIndex);

        chat.InlineSuggestion = null;
        Settle(window);
        Assert.Equal(chat.PlaceholderText, box.PlaceholderText);
        window.Close();
    }

    [AvaloniaFact]
    public void Scrolled_up_the_latest_button_shows_and_says_when_more_came()
    {
        var messages = new ObservableCollection<RiceAiMessage>();
        for (var i = 0; i < 30; i++)
            messages.Add(new RiceAiMessage(i % 2 == 0 ? RiceAiRole.User : RiceAiRole.Assistant, $"Message {i}\n\nwith a second paragraph"));
        var (window, chat) = Show(new RiceAiChat { ItemsSource = messages }, 400);
        var scroller = Conversation(chat);
        Assert.False(chat.IsLatestButtonShown);                                 // at the end

        scroller.Offset = scroller.Offset.WithY(0);
        Settle(window);
        Assert.True(chat.IsLatestButtonShown);
        var text = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_LatestText");
        Assert.Equal(RiceStrings.AiChatBackToLatest, text.Text);

        messages.Add(new RiceAiMessage(RiceAiRole.Assistant, "Something new"));
        Settle(window);
        Assert.Equal(RiceStrings.AiChatNewContent, text.Text);
        Assert.Equal(0, scroller.Offset.Y);                                      // the place read stays

        window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_LatestButton")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(window);
        Assert.False(chat.IsLatestButtonShown);
        Assert.True(scroller.Offset.Y > 0);
        window.Close();
    }

    [AvaloniaFact]
    public void Find_marks_the_places_in_an_answer_and_scrolls_to_its_message()
    {
        var messages = new ObservableCollection<RiceAiMessage>();
        for (var i = 0; i < 20; i++)
            messages.Add(new RiceAiMessage(RiceAiRole.Assistant, i == 2 ? "Here is the needle, and a Needle again." : $"Filler {i}\n\nmore filler"));
        var (window, chat) = Show(new RiceAiChat { ItemsSource = messages }, 400);
        var scroller = Conversation(chat);

        messages[2].Highlight("needle", 1);
        Assert.True(chat.ScrollIntoView(messages[2]));
        Settle(window);

        var view = window.GetVisualDescendants().OfType<MarkdownView>().Single(v => v.Markdown?.Contains("needle", StringComparison.Ordinal) == true);
        Assert.Equal(2, view.HighlightCount);
        Assert.Equal(1, view.CurrentHighlight);
        Assert.True(scroller.Offset.Y < scroller.Extent.Height - scroller.Viewport.Height - 50);   // up from the end
        Assert.True(chat.IsLatestButtonShown);
        window.Close();
    }
}
