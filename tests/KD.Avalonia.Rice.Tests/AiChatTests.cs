using System.Globalization;
using KD.Avalonia.Rice.Controls.AiChat;

namespace KD.Avalonia.Rice.Tests;

public class AiChatTests
{
    // No dispatcher loop in the tests: the model is changed on the test thread.
    public AiChatTests() => RiceAiObservable.MarshalToUiThread = false;

    [Fact]
    public void Streamed_text_goes_to_the_last_text_part()
    {
        var message = RiceAiMessage.StartAssistant();

        message.AppendText("Hello");
        message.AppendText(", world");

        var part = Assert.IsType<RiceAiTextPart>(Assert.Single(message.Parts));
        Assert.Equal("Hello, world", part.Text);
        Assert.Equal(RiceAiMessageStatus.Streaming, message.Status);
    }

    [Fact]
    public void Text_after_a_tool_call_starts_a_new_part()
    {
        var message = RiceAiMessage.StartAssistant();
        message.AppendText("Reading the file.");
        var tool = message.AddToolCall("read_file", "Read App.cs");
        message.AppendText("Done.");

        Assert.Collection(message.Parts,
            p => Assert.Equal("Reading the file.", Assert.IsType<RiceAiTextPart>(p).Text),
            p => Assert.Same(tool, p),
            p => Assert.Equal("Done.", Assert.IsType<RiceAiTextPart>(p).Text));
        Assert.Equal("Reading the file.\n\nDone.", message.Text);
    }

    [Fact]
    public void Text_ends_the_thinking()
    {
        var message = RiceAiMessage.StartAssistant();
        message.AppendThinking("Let me ");
        message.AppendThinking("think.");

        var thinking = Assert.IsType<RiceAiThinkingPart>(Assert.Single(message.Parts));
        Assert.True(thinking.IsActive);
        Assert.Equal("Let me think.", thinking.Text);
        Assert.Equal(RiceStrings.AiChatThinking, thinking.Header);

        message.AppendText("Answer");

        Assert.False(thinking.IsActive);
        Assert.NotNull(thinking.Duration);
        Assert.Equal(2, message.Parts.Count);
    }

    [Theory]
    [InlineData(0.2, "1 s")]
    [InlineData(8.4, "8 s")]
    [InlineData(75, "1 min 15 s")]
    public void Thinking_duration_is_readable(double seconds, string expected) =>
        Assert.Equal(expected, RiceAiThinkingPart.FormatDuration(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Ended_thinking_shows_its_duration()
    {
        var thinking = new RiceAiThinkingPart();
        thinking.End(TimeSpan.FromSeconds(8));

        Assert.Equal(string.Format(RiceStrings.AiChatThoughtFor, "8 s"), thinking.Header);
    }

    [Fact]
    public async Task Permission_answer_completes_the_request_and_deny_marks_the_tool()
    {
        var message = RiceAiMessage.StartAssistant();
        var tool = message.AddToolCall("edit_file", "Edit App.cs");

        var request = message.RequestPermissionAsync("Edit App.cs?", "src/App.cs", toolCall: tool);
        var part = Assert.IsType<RiceAiPermissionPart>(message.Parts.Last());
        Assert.True(part.IsPending);
        Assert.Equal(3, part.Options.Count);

        part.Choose(part.Options.Single(o => o.Kind == RiceAiPermissionKind.Deny));

        var answer = await request;
        Assert.Equal(RiceAiPermissionKind.Deny, answer.Kind);
        Assert.True(part.IsDenied);
        Assert.False(part.IsPending);
        Assert.Equal(RiceAiToolCallStatus.Denied, tool.Status);
    }

    [Fact]
    public async Task Allowing_keeps_the_tool_running()
    {
        var message = RiceAiMessage.StartAssistant();
        var tool = message.AddToolCall("bash", input: "ls");

        var request = message.RequestPermissionAsync("Run ls?", toolCall: tool);
        var part = Assert.IsType<RiceAiPermissionPart>(message.Parts.Last());
        part.Choose(part.Options[0]);
        part.Choose(part.Options[2]); // a second click does not change the answer

        Assert.Equal(RiceAiPermissionKind.AllowOnce, (await request).Kind);
        Assert.True(part.IsAllowed);
        Assert.Equal(RiceAiToolCallStatus.Running, tool.Status);
    }

    [Fact]
    public async Task Stopping_drops_open_questions_and_running_tools()
    {
        var message = RiceAiMessage.StartAssistant();
        var tool = message.AddToolCall("bash");
        var request = message.RequestPermissionAsync("Run it?");

        message.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        var part = Assert.IsType<RiceAiPermissionPart>(message.Parts.Last());
        Assert.True(part.IsCancelled);
        Assert.False(part.IsPending);
        Assert.Equal(RiceAiToolCallStatus.Failed, tool.Status);
        Assert.Equal(RiceAiMessageStatus.Cancelled, message.Status);
        Assert.True(message.IsFinished);
    }

    [Fact]
    public async Task Canceled_token_drops_the_question()
    {
        var message = RiceAiMessage.StartAssistant();
        using var cancellation = new CancellationTokenSource();
        var request = message.RequestPermissionAsync("Run it?", cancellationToken: cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
    }

    [Fact]
    public void Failing_shows_the_error()
    {
        var message = RiceAiMessage.StartAssistant();
        message.Fail("Rate limited");

        Assert.True(message.IsError);
        Assert.Equal("Rate limited", message.ErrorText);
    }

    [Fact]
    public void Info_line_has_model_tokens_and_cost()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var message = new RiceAiMessage(RiceAiRole.Assistant, "x") { Model = "Rice Large" };
            Assert.Equal("Rice Large", message.InfoText);
            message.Usage = new RiceAiUsage(1204, 356, 0.0123m);
            Assert.Equal("Rice Large · 1,204 in · 356 out · $0.0123", message.InfoText);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void User_message_from_a_prompt_keeps_the_command_and_the_attachments()
    {
        var attachment = new RiceAiAttachment { Name = "a.png", MimeType = "image/png" };
        var message = RiceAiMessage.FromPrompt(new RiceAiPrompt
        {
            Text = "opus",
            SlashCommand = new RiceAiSlashCommand("model"),
            Attachments = [attachment],
        });

        Assert.True(message.IsUser);
        Assert.Equal("/model opus", message.Text);
        Assert.Same(attachment, Assert.Single(message.Attachments));
        Assert.True(attachment.IsImage);
    }

    [Theory]
    [InlineData("/", 1, '/', 0, "")]
    [InlineData("/cle", 4, '/', 0, "cle")]
    [InlineData("look at @src/Ap", 15, '@', 8, "src/Ap")]
    [InlineData("@", 1, '@', 0, "")]
    [InlineData("a\n@foo", 6, '@', 2, "foo")]
    public void Trigger_is_found_before_the_caret(string text, int caret, char trigger, int start, string query)
    {
        var found = AiComposerText.FindTrigger(text, caret);

        Assert.Equal(new ComposerTrigger(trigger, start, query), found);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("/clear now", 10)] // past the command word
    [InlineData("mail@example", 12)] // "@" inside a word
    [InlineData("say /hi", 7)] // "/" not at the start
    [InlineData("@foo bar", 8)]
    public void No_trigger_outside_a_command_or_mention_word(string text, int caret) =>
        Assert.Null(AiComposerText.FindTrigger(text, caret));

    [Fact]
    public void Applying_a_suggestion_replaces_the_word_and_adds_a_space()
    {
        var trigger = AiComposerText.FindTrigger("see @Ap and", 7)!.Value;

        var (text, caret) = AiComposerText.Apply("see @Ap and", trigger, "src/App.cs");

        Assert.Equal("see @src/App.cs and", text);
        Assert.Equal(16, caret);
    }

    [Fact]
    public void Applying_a_command_at_the_end()
    {
        var trigger = AiComposerText.FindTrigger("/mo", 3)!.Value;

        Assert.Equal(("/model ", 7), AiComposerText.Apply("/mo", trigger, "model"));
    }

    [Fact]
    public void Commands_are_filtered_fuzzy_best_first()
    {
        RiceAiSlashCommand[] commands = [new("clear"), new("compact"), new("model"), new("cost")];

        Assert.Equal(["clear", "compact", "model", "cost"],
            AiComposerText.FilterCommands(commands, "").Select(m => m.Command.Name));
        // The shorter of two equal matches first, as in the command palette.
        Assert.Equal(["cost", "compact"], AiComposerText.FilterCommands(commands, "co").Select(m => m.Command.Name));
        Assert.Equal("clear", AiComposerText.FilterCommands(commands, "cl")[0].Command.Name);
        Assert.Empty(AiComposerText.FilterCommands(commands, "xyz"));
    }

    [Fact]
    public void Known_command_is_parsed_from_the_prompt()
    {
        RiceAiSlashCommand[] commands = [new("model"), new("clear")];

        var parsed = AiComposerText.ParseCommand("/Model  rice-large ", commands);

        Assert.NotNull(parsed);
        Assert.Equal("model", parsed.Value.Command.Name);
        Assert.Equal("rice-large", parsed.Value.Arguments);
        Assert.Null(AiComposerText.ParseCommand("/unknown x", commands));
        Assert.Null(AiComposerText.ParseCommand("no command", commands));
        Assert.Null(AiComposerText.ParseCommand("/clear", null));
    }

    [Fact]
    public void Only_mentions_still_in_the_text_are_sent()
    {
        var app = new RiceAiMention { InsertText = "App.cs" };
        var readme = new RiceAiMention { InsertText = "README.md" };

        var mentions = AiComposerText.MentionsIn("fix @App.cs, see @App.cs and README.md", [app, readme, app]);

        Assert.Same(app, Assert.Single(mentions));
    }

    [Fact]
    public void Prompt_has_the_selected_choices_and_the_command()
    {
        var large = new RiceAiChoice("large", "Large");
        var fast = new RiceAiChoice("fast", "Fast");
        var high = new RiceAiChoice("high", "High");
        var chat = new Controls.AiChat.RiceAiChat
        {
            Models = [large, fast],
            EffortLevels = [high],
            SlashCommands = [new RiceAiSlashCommand("model")],
            Text = "  /model fast  ",
        };
        chat.Attachments.Add(new RiceAiAttachment { Name = "notes.txt" });

        var prompt = chat.BuildPrompt();

        Assert.NotNull(prompt);
        Assert.Same(large, prompt.Model); // the first model is selected
        Assert.Same(high, prompt.Effort);
        Assert.Null(prompt.PermissionMode);
        Assert.Equal("model", prompt.SlashCommand?.Name);
        Assert.Equal("fast", prompt.Text);
        Assert.Single(prompt.Attachments);
    }

    [Fact]
    public void Nothing_is_sent_empty_or_while_busy()
    {
        var chat = new Controls.AiChat.RiceAiChat { Text = "   " };
        Assert.Null(chat.BuildPrompt());

        chat.Text = "hello";
        chat.IsBusy = true;
        Assert.Null(chat.BuildPrompt());

        chat.IsBusy = false;
        Assert.Equal("hello", chat.BuildPrompt()?.Text);

        RiceAiPrompt? submitted = null;
        chat.PromptSubmitted += (_, e) => submitted = e.Prompt;
        Assert.True(chat.Submit());
        Assert.Equal("hello", submitted?.Text);
        Assert.Null(chat.Text);
    }

    [Fact]
    public void A_prompt_is_sent_while_busy_when_allowed_and_says_so()
    {
        var chat = new Controls.AiChat.RiceAiChat { Text = "and then this", IsBusy = true, AllowSubmitWhileBusy = true };

        var prompt = chat.BuildPrompt();

        Assert.True(prompt?.WhileBusy);
        chat.IsBusy = false;
        Assert.False(chat.BuildPrompt()?.WhileBusy);
    }

    [Fact]
    public void A_message_action_is_for_its_role_and_the_messages_it_applies_to()
    {
        var user = new RiceAiMessage(RiceAiRole.User, "hi");
        var answer = new RiceAiMessage(RiceAiRole.Assistant, "hello");
        var note = new RiceAiMessage(RiceAiRole.System, "cleared");

        Assert.True(new RiceAiMessageAction("Any").IsFor(user));
        Assert.True(new RiceAiMessageAction("Any").IsFor(answer));
        Assert.False(new RiceAiMessageAction("Any").IsFor(note));                  // notes get no buttons
        Assert.False(new RiceAiMessageAction("Back to here") { Role = RiceAiRole.User }.IsFor(answer));
        Assert.False(new RiceAiMessageAction("Branch") { AppliesTo = m => m.IsFinished }.IsFor(RiceAiMessage.StartAssistant()));
    }

    [Fact]
    public void Highlighting_a_message_marks_its_text_parts_and_the_current_place_in_the_right_one()
    {
        var message = new RiceAiMessage(RiceAiRole.Assistant, "a needle, another Needle");
        message.AddToolCall("grep");
        message.AppendText("the last needle");
        var (first, second) = (message.Parts.OfType<RiceAiTextPart>().First(), message.Parts.OfType<RiceAiTextPart>().Last());

        message.Highlight("needle", 2);

        Assert.Equal(("needle", 2, -1), (first.HighlightText, first.HighlightCount, first.CurrentHighlight));
        Assert.Equal(("needle", 1, 0), (second.HighlightText, second.HighlightCount, second.CurrentHighlight));
        message.Highlight("needle", 1);
        Assert.Equal((1, -1), (first.CurrentHighlight, second.CurrentHighlight));
        message.Highlight(null);
        Assert.Equal((null, 0, -1), (first.HighlightText, first.HighlightCount, first.CurrentHighlight));
    }

    [Theory]
    [InlineData("- one", 5, "- one\n- ", 8)]
    [InlineData("  * one", 7, "  * one\n  * ", 12)]
    [InlineData("1. one", 6, "1. one\n2. ", 10)]
    [InlineData("9) nine", 7, "9) nine\n10) ", 12)]
    [InlineData("- one\n- ", 8, "- one\n", 6)]                        // an empty item ends the list
    public void Shift_Enter_on_a_list_item_starts_the_next_one(string text, int caret, string expected, int expectedCaret)
    {
        var (start, end, inserted) = AiComposerText.ContinueList(text, caret)!.Value;

        Assert.Equal(expected, text[..start] + inserted + text[end..]);
        Assert.Equal(expectedCaret, start + inserted.Length);
    }

    [Theory]
    [InlineData("plain text", 5)]
    [InlineData("- one", 1)]                                                  // in the marker
    [InlineData("-one", 4)]
    public void Shift_Enter_outside_a_list_item_is_a_new_line(string text, int caret) =>
        Assert.Null(AiComposerText.ContinueList(text, caret));

    [Fact]
    public void Paths_are_quoted_and_spaced_from_the_words_around()
    {
        Assert.Equal("src/App.cs", AiComposerText.QuotePath("src/App.cs"));
        Assert.Equal("\"My Files/a \\\"b\\\".txt\"", AiComposerText.QuotePath("My Files/a \"b\".txt"));

        Assert.Equal(("see a.cs b.cs now", 14), AiComposerText.Insert("see now", 3, 3, "a.cs b.cs", spaced: true));
        Assert.Equal(("see a.cs ", 9), AiComposerText.Insert("see", 3, 3, "a.cs", spaced: true));
        Assert.Equal(("a.cs ", 5), AiComposerText.Insert("", 0, 0, "a.cs", spaced: true));
        Assert.Equal(("x a.cs z", 7), AiComposerText.Insert("x yy z", 2, 4, "a.cs", spaced: true));   // the selection replaced
        Assert.Equal(("abXd", 3), AiComposerText.Insert("abcd", 2, 3, "X", spaced: false));
    }

    [Fact]
    public void Up_and_down_step_through_what_was_sent_and_back_to_the_draft()
    {
        var history = new AiPromptHistory();
        var sent = new[] { "newest", "older\ntwo lines", "newest", "", "oldest" };
        var asked = 0;
        IEnumerable<string> Sent()
        {
            asked++;
            return sent;
        }

        Assert.Null(history.Step(older: true, "draft", 3, 3, Sent));             // inside the draft: the caret moves
        Assert.Equal("newest", history.Step(older: true, "draft", 0, 0, Sent));
        Assert.Equal("older\ntwo lines", history.Step(older: true, "newest", 6, 6, Sent));
        Assert.Null(history.Step(older: true, "older\ntwo lines", 15, 15, Sent));  // on the second line: up a line
        Assert.Equal("oldest", history.Step(older: true, "older\ntwo lines", 3, 3, Sent));
        Assert.Null(history.Step(older: true, "oldest", 0, 0, Sent));             // nothing older
        Assert.Null(history.Step(older: false, "older\ntwo lines", 3, 3, Sent)); // not on the last line
        Assert.Equal("older\ntwo lines", history.Step(older: false, "oldest", 6, 6, Sent));
        Assert.Equal("newest", history.Step(older: false, "older\ntwo lines", 15, 15, Sent));
        Assert.Equal("draft", history.Step(older: false, "newest", 6, 6, Sent));
        Assert.Null(history.Step(older: false, "draft", 5, 5, Sent));             // the draft is the end
        Assert.Equal(1, asked);

        history.Step(older: true, "draft", 0, 0, Sent);
        history.Reset();                                                          // typed: from the newest again
        Assert.Equal("newest", history.Step(older: true, "", 0, 0, Sent));
        Assert.Equal(3, asked);
    }

    [Fact]
    public void Collapsing_folds_the_work_before_the_final_text()
    {
        var message = RiceAiMessage.StartAssistant();
        message.AppendThinking("hmm");
        message.AppendText("Looking at the needle.");
        var read = message.AddToolCall("read_file");
        read.Complete("ok");
        message.AddToolCall("grep").Complete("bad", succeeded: false);
        message.AppendText("The needle is here.");
        message.Complete();

        var steps = message.CollapseSteps(TimeSpan.FromSeconds(12));

        Assert.NotNull(steps);
        Assert.Collection(message.Parts,
            p => Assert.Same(steps, p),
            p => Assert.Equal("The needle is here.", Assert.IsType<RiceAiTextPart>(p).Text));
        Assert.Equal(4, steps.Parts.Count);
        Assert.False(steps.IsExpanded);
        Assert.Equal("Worked for 12 s · 2 tools", steps.Header);
        Assert.True(steps.HasProblem);
        Assert.Equal("Looking at the needle.\n\nThe needle is here.", message.Text);   // copy takes the folded text too
        Assert.Equal(5, message.AllParts().Count());

        message.Highlight("needle", 1);                                           // the second place: in the final text
        Assert.False(steps.IsExpanded);
        message.Highlight("needle", 0);                                           // the first: in the steps, they open
        Assert.True(steps.IsExpanded);

        steps.Title = "Investigated";
        Assert.Equal("Investigated", steps.Header);
    }

    [Fact]
    public void Nothing_is_collapsed_without_work_before_the_final_text()
    {
        var message = new RiceAiMessage(RiceAiRole.Assistant, "Just an answer.");
        Assert.Null(message.CollapseSteps());
        Assert.IsType<RiceAiTextPart>(Assert.Single(message.Parts));

        Assert.Equal(RiceStrings.AiChatSteps, new RiceAiStepsPart().Header);
        var one = new RiceAiStepsPart();
        one.Parts.Add(new RiceAiToolCallPart { Name = "ls" });
        Assert.Equal(RiceStrings.AiChatToolCountOne, one.Header);
    }

    [Fact]
    public void Ending_an_answer_ends_the_work_in_its_folded_steps_too()
    {
        var message = RiceAiMessage.StartAssistant();
        var steps = new RiceAiStepsPart();
        var tool = new RiceAiToolCallPart { Name = "build" };
        steps.Parts.Add(tool);
        message.Parts.Add(steps);

        message.Cancel();

        Assert.Equal(RiceAiToolCallStatus.Failed, tool.Status);
    }
}
