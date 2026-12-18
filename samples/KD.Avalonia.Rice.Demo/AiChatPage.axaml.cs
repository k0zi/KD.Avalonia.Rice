using System.Collections.ObjectModel;
using Avalonia.Controls;
using KD.Avalonia.Rice.Controls.AiChat;
using KD.Avalonia.Rice.Notifications;
using Material.Icons;

namespace KD.Avalonia.Rice.Demo;

/// <summary>
/// RiceAiChat wired to <see cref="FakeAiBackend"/>. A real application does the same with its AI client: on
/// <c>PromptSubmitted</c> it adds the user message and an empty answer, streams the response into the answer, and
/// cancels the request on <c>StopRequested</c>.
/// </summary>
public partial class AiChatPage : UserControl
{
    private const double ContextWindow = 200_000;

    private static readonly RiceAiChoice[] Models =
    [
        new("rice-large", "Rice Large", "Most capable, for complex work") { Icon = MaterialIconKind.Creation },
        new("rice-fast", "Rice Fast", "Quick everyday answers") { Icon = MaterialIconKind.LightningBoltOutline },
        new("rice-mini", "Rice Mini", "Fastest and cheapest") { Icon = MaterialIconKind.Feather },
    ];

    private static readonly RiceAiChoice[] Efforts =
    [
        new("low", "Low effort", "Answers at once, no thinking"),
        new("medium", "Medium effort", "Thinks briefly"),
        new("high", "High effort", "Thinks longer for harder tasks"),
        new("max", "Max effort", "Thinks as long as needed"),
    ];

    private static readonly string[] ProjectFiles =
    [
        "src/App.axaml.cs", "src/MainWindow.axaml", "src/MainWindow.axaml.cs", "src/Services/SettingsStore.cs",
        "src/ViewModels/MainViewModel.cs", "tests/SettingsStoreTests.cs", "README.md", "docs/getting-started.md",
    ];

    private readonly ObservableCollection<RiceAiMessage> _messages = [];
    private readonly FakeAiBackend _backend = new();
    private CancellationTokenSource? _answering;
    private double _usedTokens;

    public AiChatPage()
    {
        InitializeComponent();

        Chat.ItemsSource = _messages;
        Chat.Models = Models;
        Chat.EffortLevels = Efforts;
        Chat.SelectedEffort = Efforts[1];
        Chat.PermissionModes = [FakeAiBackend.AskMode, FakeAiBackend.AcceptEditsMode, FakeAiBackend.PlanMode, FakeAiBackend.BypassMode];
        Chat.ContextUsage = 0;
        Chat.SlashCommands =
        [
            new RiceAiSlashCommand("clear", "Start a new conversation") { Icon = MaterialIconKind.Broom },
            new RiceAiSlashCommand("compact", "Summarize the conversation to free context") { Icon = MaterialIconKind.ArrowCollapseVertical },
            new RiceAiSlashCommand("model", "Switch the model") { ArgumentHint = "<name>", Icon = MaterialIconKind.Creation },
            new RiceAiSlashCommand("help", "What can this assistant do?") { Icon = MaterialIconKind.HelpCircleOutline },
        ];
        Chat.MentionProvider = (query, _) => Task.FromResult(ProjectFiles
            .Where(f => f.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(f => new RiceAiMention
            {
                InsertText = f,
                Title = Path.GetFileName(f),
                Description = Path.GetDirectoryName(f),
                Icon = MaterialIconKind.FileDocumentOutline,
            }));
        Chat.Suggestions =
        [
            "Explain the Myers diff algorithm",
            "Add a splash screen to @src/App.axaml.cs",
            "Show me what an error looks like",
        ];

        Chat.PromptSubmitted += (_, e) => _ = OnPromptAsync(e.Prompt);
        Chat.StopRequested += (_, _) => _answering?.Cancel();
        Chat.RegenerateRequested += (_, e) => _ = RegenerateAsync(e.Message);
        Chat.EditRequested += (_, e) => _ = EditAsync(e.Message, e.NewText);
        Chat.FeedbackChanged += (_, e) =>
        {
            if (e.Message.Feedback != RiceAiFeedback.None)
                RiceToast.ShowInfo("Thanks for the feedback!", owner: TopLevel.GetTopLevel(this) as Window);
        };
        NewChatButton.Click += (_, _) => Clear();
    }

    private async Task OnPromptAsync(RiceAiPrompt prompt)
    {
        switch (prompt.SlashCommand?.Name)
        {
            case "clear":
                Clear();
                return;
            case "compact":
                _usedTokens /= 4;
                Chat.ContextUsage = _usedTokens / ContextWindow;
                _messages.Add(new RiceAiMessage(RiceAiRole.System, "Conversation compacted"));
                return;
            case "model":
                if (Models.FirstOrDefault(m => m.Name.Contains(prompt.Text, StringComparison.OrdinalIgnoreCase)
                                               || m.Id.Contains(prompt.Text, StringComparison.OrdinalIgnoreCase)) is { } model
                    && prompt.Text.Length > 0)
                {
                    Chat.SelectedModel = model;
                    _messages.Add(new RiceAiMessage(RiceAiRole.System, $"Model changed to {model.Name}"));
                }
                else
                {
                    _messages.Add(new RiceAiMessage(RiceAiRole.System, "Models: " + string.Join(", ", Models.Select(m => m.Name))));
                }
                return;
            case "help":
                _messages.Add(RiceAiMessage.FromPrompt(prompt));
                _messages.Add(new RiceAiMessage(RiceAiRole.Assistant, """
                    I'm a **simulated** assistant. Things to try:

                    - Ask anything: a Markdown answer with code and a table is streamed.
                    - Mention a file with `@` or ask me to *fix* something: I read the file, show a diff and ask before I
                      edit it (switch to **Accept edits** to skip the question, **Plan mode** to only plan).
                    - Ask for an *error* to see a failed answer with a retry button.
                    - `/model fast`, `/compact`, `/clear`.
                    """) { Model = Chat.SelectedModel?.Name });
                return;
        }

        _messages.Add(RiceAiMessage.FromPrompt(prompt));
        await AnswerAsync(prompt, _messages.Count);
    }

    // Writes a new answer at the given place of the conversation.
    private async Task AnswerAsync(RiceAiPrompt prompt, int index)
    {
        var answer = RiceAiMessage.StartAssistant(prompt.Model?.Name);
        _messages.Insert(index, answer);
        _answering = new CancellationTokenSource();
        Chat.IsBusy = true;
        try
        {
            var usage = await _backend.AnswerAsync(prompt, answer, _answering.Token);
            answer.Complete(usage);
            _usedTokens += usage.InputTokens + usage.OutputTokens;
            Chat.ContextUsage = Math.Min(1, _usedTokens / ContextWindow);
            Chat.ContextUsageText = $"{_usedTokens / 1000:0.#}k / {ContextWindow / 1000:0}k tokens";
        }
        catch (OperationCanceledException)
        {
            answer.Cancel();
        }
        catch (Exception e)
        {
            answer.Fail(e.Message);
        }
        finally
        {
            Chat.IsBusy = false;
            _answering.Dispose();
            _answering = null;
        }
    }

    private async Task RegenerateAsync(RiceAiMessage answer)
    {
        var index = _messages.IndexOf(answer);
        if (index < 0 || Chat.IsBusy)
            return;
        // The prompt the answer belongs to: the user message before it.
        var question = _messages.Take(index).LastOrDefault(m => m.IsUser);
        _messages.RemoveAt(index);
        if (question is null)
            return;
        await AnswerAsync(PromptFor(question.Text), index);
    }

    private async Task EditAsync(RiceAiMessage message, string newText)
    {
        var index = _messages.IndexOf(message);
        if (index < 0 || Chat.IsBusy)
            return;
        // The conversation goes on from the edited prompt: it and everything after it are replaced.
        while (_messages.Count > index)
            _messages.RemoveAt(_messages.Count - 1);
        var prompt = PromptFor(newText);
        _messages.Add(RiceAiMessage.FromPrompt(prompt));
        await AnswerAsync(prompt, _messages.Count);
    }

    private RiceAiPrompt PromptFor(string text) => new()
    {
        Text = text,
        Model = Chat.SelectedModel,
        Effort = Chat.SelectedEffort,
        PermissionMode = Chat.SelectedPermissionMode,
        Mentions = text.Contains('@') ? [new RiceAiMention { InsertText = "src/App.axaml.cs" }] : [],
    };

    private void Clear()
    {
        _answering?.Cancel();
        _messages.Clear();
        _usedTokens = 0;
        Chat.ContextUsage = 0;
        Chat.ContextUsageText = null;
        Chat.FocusInput();
    }
}
