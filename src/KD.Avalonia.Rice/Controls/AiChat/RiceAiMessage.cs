using System.Collections.ObjectModel;
using System.Globalization;

namespace KD.Avalonia.Rice.Controls.AiChat;

/// <summary>
/// A message of a <see cref="RiceAiChat"/>: the user's prompt, or the assistant's answer made of
/// <see cref="Parts"/> (Markdown text, thinking, tool calls, permission questions). The streaming helpers
/// (<see cref="AppendText"/>, <see cref="AppendThinking"/>, <see cref="AddToolCall"/>, <see cref="RequestPermissionAsync"/>,
/// <see cref="Complete"/>, <see cref="Fail"/>) can be called from any thread.
/// </summary>
public class RiceAiMessage : RiceAiObservable
{
    private RiceAiMessageStatus _status = RiceAiMessageStatus.Complete;
    private string? _errorText;
    private string? _model;
    private RiceAiUsage? _usage;
    private RiceAiFeedback _feedback;
    private bool _isEditing;
    private string? _editText;
    private bool _isQueued;

    public RiceAiMessage()
    {
        Parts.CollectionChanged += (_, _) => OnPropertyChanged(nameof(Text));
    }

    public RiceAiMessage(RiceAiRole role, string? text = null) : this()
    {
        Role = role;
        if (!string.IsNullOrEmpty(text))
            Parts.Add(new RiceAiTextPart(text));
    }

    /// <summary>A user message from a submitted prompt (its text and attachments).</summary>
    public static RiceAiMessage FromPrompt(RiceAiPrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        var text = prompt.SlashCommand is { } command
            ? string.IsNullOrEmpty(prompt.Text) ? "/" + command.Name : $"/{command.Name} {prompt.Text}"
            : prompt.Text;
        var message = new RiceAiMessage(RiceAiRole.User, text);
        foreach (var attachment in prompt.Attachments)
            message.Attachments.Add(attachment);
        return message;
    }

    /// <summary>An empty assistant answer in <see cref="RiceAiMessageStatus.Pending"/> state, to be streamed into.</summary>
    public static RiceAiMessage StartAssistant(string? model = null) =>
        new(RiceAiRole.Assistant) { Status = RiceAiMessageStatus.Pending, Model = model };

    public RiceAiRole Role { get; init; } = RiceAiRole.Assistant;

    public ObservableCollection<RiceAiPart> Parts { get; } = [];

    /// <summary>Files and pictures of a user message, shown as chips over the text.</summary>
    public ObservableCollection<RiceAiAttachment> Attachments { get; } = [];

    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;

    public RiceAiMessageStatus Status
    {
        get => _status;
        set
        {
            if (!SetField(ref _status, value))
                return;
            OnPropertyChanged(nameof(IsPending));
            OnPropertyChanged(nameof(IsStreaming));
            OnPropertyChanged(nameof(IsError));
            OnPropertyChanged(nameof(IsCancelled));
            OnPropertyChanged(nameof(IsFinished));
        }
    }

    /// <summary>Why the answer failed (<see cref="RiceAiMessageStatus.Error"/>).</summary>
    public string? ErrorText
    {
        get => _errorText;
        set => SetField(ref _errorText, value);
    }

    /// <summary>The model that wrote the answer, shown in the info tooltip.</summary>
    public string? Model
    {
        get => _model;
        set
        {
            if (SetField(ref _model, value))
                OnPropertyChanged(nameof(InfoText));
        }
    }

    public RiceAiUsage? Usage
    {
        get => _usage;
        set
        {
            if (SetField(ref _usage, value))
                OnPropertyChanged(nameof(InfoText));
        }
    }

    /// <summary>The user's rating (👍 / 👎 buttons).</summary>
    public RiceAiFeedback Feedback
    {
        get => _feedback;
        set
        {
            if (!SetField(ref _feedback, value))
                return;
            OnPropertyChanged(nameof(IsGood));
            OnPropertyChanged(nameof(IsBad));
        }
    }

    /// <summary>The user message is being edited in place (set by the edit button of <see cref="RiceAiChat"/>).</summary>
    public bool IsEditing
    {
        get => _isEditing;
        set => SetField(ref _isEditing, value);
    }

    /// <summary>The text in the edit box while <see cref="IsEditing"/>.</summary>
    public string? EditText
    {
        get => _editText;
        set => SetField(ref _editText, value);
    }

    /// <summary>
    /// A user message waiting for the running answer to end (sent with <see cref="RiceAiChat.AllowSubmitWhileBusy"/>):
    /// its bubble is dimmed and says <see cref="RiceStrings.AiChatQueued"/>.
    /// </summary>
    public bool IsQueued
    {
        get => _isQueued;
        set => SetField(ref _isQueued, value);
    }

    /// <summary>
    /// Marks every place of <paramref name="text"/> (case ignored) in the Markdown text of the answer, like the matches of
    /// a find bar; <paramref name="current"/> (0 based, counted over the text parts in order) is marked stronger. Null
    /// text clears the marks. The number of places is <see cref="RiceAiTextPart.HighlightCount"/> summed over the parts.
    /// </summary>
    public void Highlight(string? text, int current = -1) => OnUiThread(() =>
    {
        var before = 0;
        foreach (var (part, steps) in TextParts(Parts, null))
        {
            var count = RiceAiTextPart.CountOf(part.Text, text);
            part.HighlightText = text;
            part.CurrentHighlight = current >= before && current < before + count ? current - before : -1;
            // The current match in folded steps opens them.
            if (part.CurrentHighlight >= 0 && steps is not null)
                steps.IsExpanded = true;
            before += count;
        }
    });

    /// <summary>All the text parts, e.g. for copying.</summary>
    public string Text => string.Join("\n\n", AllParts().OfType<RiceAiTextPart>().Select(p => p.Text).Where(t => t.Length > 0));

    /// <summary>The parts, with the parts in folded steps (<see cref="RiceAiStepsPart"/>) in their place.</summary>
    public IEnumerable<RiceAiPart> AllParts() => Flatten(Parts);

    private static IEnumerable<RiceAiPart> Flatten(IEnumerable<RiceAiPart> parts)
    {
        foreach (var part in parts)
        {
            if (part is RiceAiStepsPart steps)
            {
                foreach (var inner in Flatten(steps.Parts))
                    yield return inner;
            }
            else
            {
                yield return part;
            }
        }
    }

    private static IEnumerable<(RiceAiTextPart Part, RiceAiStepsPart? Steps)> TextParts(IEnumerable<RiceAiPart> parts, RiceAiStepsPart? steps)
    {
        foreach (var part in parts)
        {
            if (part is RiceAiTextPart text)
                yield return (text, steps);
            else if (part is RiceAiStepsPart inner)
                foreach (var nested in TextParts(inner.Parts, steps ?? inner))
                    yield return nested;
        }
    }

    /// <summary>
    /// Folds the work of the answer into one line: every part before its final text (tool calls, thinking, the text
    /// between them) goes into a <see cref="RiceAiStepsPart"/> in their place, closed. Nothing happens (null) when there
    /// is no tool call or thinking before the final text. Call it when the answer has ended.
    /// </summary>
    public RiceAiStepsPart? CollapseSteps(TimeSpan? duration = null, string? title = null)
    {
        var steps = new RiceAiStepsPart { Duration = duration, Title = title };
        var folded = OnUiThread(() =>
        {
            var end = Parts.Count;
            if (end > 0 && Parts[end - 1] is RiceAiTextPart)
                end--;
            if (!Parts.Take(end).Any(p => p is RiceAiToolCallPart or RiceAiThinkingPart or RiceAiPermissionPart or RiceAiStepsPart))
                return false;
            var moved = Parts.Take(end).ToList();
            for (var i = 0; i < end; i++)
                Parts.RemoveAt(0);
            foreach (var part in moved)
                steps.Parts.Add(part);
            Parts.Insert(0, steps);
            OnPropertyChanged(nameof(Text));
            return true;
        });
        return !folded.IsCompleted || folded.Result ? steps : null;
    }

    public bool IsUser => Role == RiceAiRole.User;
    public bool IsAssistant => Role == RiceAiRole.Assistant;
    public bool IsSystem => Role == RiceAiRole.System;
    public bool IsPending => Status == RiceAiMessageStatus.Pending;
    public bool IsStreaming => Status is RiceAiMessageStatus.Pending or RiceAiMessageStatus.Streaming;
    public bool IsError => Status == RiceAiMessageStatus.Error;
    public bool IsCancelled => Status == RiceAiMessageStatus.Cancelled;
    public bool IsFinished => !IsStreaming;
    public bool IsGood => Feedback == RiceAiFeedback.Good;
    public bool IsBad => Feedback == RiceAiFeedback.Bad;

    /// <summary>Model, tokens and cost in one line ("Rice Large · 1,204 in · 356 out · $0.0123"); null when unknown.</summary>
    public string? InfoText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(Model))
                parts.Add(Model);
            if (Usage is { } usage)
            {
                parts.Add(string.Format(CultureInfo.CurrentCulture, RiceStrings.AiChatTokensIn, usage.InputTokens));
                parts.Add(string.Format(CultureInfo.CurrentCulture, RiceStrings.AiChatTokensOut, usage.OutputTokens));
                if (usage.Cost is { } cost)
                    parts.Add(usage.Currency == "USD"
                        ? "$" + cost.ToString("0.####", CultureInfo.InvariantCulture)
                        : $"{cost.ToString("0.####", CultureInfo.CurrentCulture)} {usage.Currency}");
            }
            return parts.Count > 0 ? string.Join(" · ", parts) : null;
        }
    }

    /// <summary>Adds streamed answer text: to the last text part, or a new one after a tool call or thinking.</summary>
    public void AppendText(string delta) => OnUiThread(() =>
    {
        Started();
        EndThinkingCore();
        if (Parts.LastOrDefault() is not RiceAiTextPart part)
        {
            part = new RiceAiTextPart();
            Parts.Add(part);
        }
        part.Append(delta);
    });

    /// <summary>Adds streamed reasoning: to the running thinking part, or a new one.</summary>
    public void AppendThinking(string delta) => OnUiThread(() =>
    {
        Started();
        if (Parts.LastOrDefault() is not RiceAiThinkingPart { IsActive: true } part)
        {
            FlushText();
            part = new RiceAiThinkingPart();
            Parts.Add(part);
        }
        part.Append(delta);
    });

    /// <summary>Ends the running thinking part (also done by the next text, tool call or <see cref="Complete"/>).</summary>
    public void EndThinking(TimeSpan? duration = null) => OnUiThread(() => EndThinkingCore(duration));

    /// <summary>Adds a running tool call card; complete it with <see cref="RiceAiToolCallPart.Complete"/>.</summary>
    public RiceAiToolCallPart AddToolCall(string name, string? title = null, string? input = null, object? icon = null)
    {
        var part = new RiceAiToolCallPart { Name = name, Icon = icon };
        part.Title = title ?? "";
        part.Input = input;
        OnUiThread(() =>
        {
            Started();
            EndThinkingCore();
            FlushText();
            Parts.Add(part);
        });
        return part;
    }

    /// <summary>
    /// Asks the user for permission with a card in the answer and waits for the click. With <paramref name="toolCall"/> a
    /// "Deny" marks the tool call denied. Canceling the token drops the question (the task is canceled).
    /// </summary>
    public async Task<RiceAiPermissionOption> RequestPermissionAsync(string title, string? description = null,
        IReadOnlyList<RiceAiPermissionOption>? options = null, RiceAiToolCallPart? toolCall = null,
        CancellationToken cancellationToken = default)
    {
        // Created on the UI thread: the default options read RiceStrings, the bindings read the part.
        var part = await OnUiThread(() =>
        {
            Started();
            EndThinkingCore();
            FlushText();
            var created = new RiceAiPermissionPart(title, description, options) { ToolCall = toolCall };
            Parts.Add(created);
            return created;
        });
        await using var registration = cancellationToken.Register(() => OnUiThread(part.Cancel));
        return await part.Response;
    }

    /// <summary>Ends the answer: the last text is shown, thinking ends, the message actions appear.</summary>
    public void Complete(RiceAiUsage? usage = null) => Finish(RiceAiMessageStatus.Complete, usage: usage);

    /// <summary>Marks the answer stopped by the user; open permission questions are dropped.</summary>
    public void Cancel() => Finish(RiceAiMessageStatus.Cancelled);

    /// <summary>Marks the answer failed: <paramref name="errorText"/> is shown with a retry button.</summary>
    public void Fail(string errorText) => Finish(RiceAiMessageStatus.Error, errorText);

    private void Finish(RiceAiMessageStatus status, string? errorText = null, RiceAiUsage? usage = null) => OnUiThread(() =>
    {
        EndThinkingCore();
        FlushText();
        foreach (var permission in AllParts().OfType<RiceAiPermissionPart>())
            permission.Cancel();
        foreach (var tool in AllParts().OfType<RiceAiToolCallPart>().Where(t => t.IsRunning))
            tool.Status = status == RiceAiMessageStatus.Complete ? RiceAiToolCallStatus.Succeeded : RiceAiToolCallStatus.Failed;
        if (errorText is not null)
            ErrorText = errorText;
        if (usage is not null)
            Usage = usage;
        Status = status;
        OnPropertyChanged(nameof(Text));
    });

    private void Started()
    {
        if (Status == RiceAiMessageStatus.Pending)
            Status = RiceAiMessageStatus.Streaming;
    }

    private void EndThinkingCore(TimeSpan? duration = null)
    {
        foreach (var thinking in AllParts().OfType<RiceAiThinkingPart>().Where(t => t.IsActive))
            thinking.End(duration);
    }

    private void FlushText()
    {
        if (Parts.LastOrDefault() is RiceAiTextPart text)
            text.Flush();
    }
}
