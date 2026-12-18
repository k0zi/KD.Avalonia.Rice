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
}
