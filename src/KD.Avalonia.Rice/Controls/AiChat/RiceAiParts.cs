using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using Avalonia.Threading;

namespace KD.Avalonia.Rice.Controls.AiChat;

/// <summary>
/// A piece of an answer in <see cref="RiceAiMessage.Parts"/>. Built in: <see cref="RiceAiTextPart"/>,
/// <see cref="RiceAiThinkingPart"/>, <see cref="RiceAiToolCallPart"/>, <see cref="RiceAiPermissionPart"/>. Own part types are
/// shown with a <c>DataTemplate</c> in <c>RiceAiChat.DataTemplates</c>.
/// </summary>
public abstract class RiceAiPart : RiceAiObservable
{
}

/// <summary>
/// Markdown text of an answer. While it grows (<see cref="Append"/>) the view is updated at most every 50 ms, so long
/// answers stay smooth; <see cref="Flush"/> shows the rest at once.
/// </summary>
public class RiceAiTextPart : RiceAiPart
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(50);

    private readonly StringBuilder _text = new();
    private string? _cached;
    private bool _refreshPending;
    private long _lastRefresh;

    public RiceAiTextPart()
    {
    }

    public RiceAiTextPart(string text) => _text.Append(text);

    /// <summary>The Markdown text. Setting it replaces the text and refreshes the view at once.</summary>
    public string Text
    {
        get => _cached ??= _text.ToString();
        set
        {
            _text.Clear().Append(value);
            _cached = null;
            OnPropertyChanged();
        }
    }

    private string? _highlightText;
    private int _currentHighlight = -1;

    /// <summary>Marks every place of this text (case ignored) in the Markdown view of the part (<see cref="RiceAiMessage.Highlight"/>).</summary>
    public string? HighlightText
    {
        get => _highlightText;
        set => SetField(ref _highlightText, value);
    }

    /// <summary>The place of <see cref="HighlightText"/> marked as the current one (0 based), scrolled into view; -1: none.</summary>
    public int CurrentHighlight
    {
        get => _currentHighlight;
        set => SetField(ref _currentHighlight, value);
    }

    /// <summary>The number of places of <see cref="HighlightText"/> in the text (in the source text, case ignored).</summary>
    public int HighlightCount => CountOf(Text, HighlightText);

    internal static int CountOf(string text, string? find)
    {
        if (string.IsNullOrEmpty(find))
            return 0;
        var count = 0;
        for (var i = text.IndexOf(find, StringComparison.OrdinalIgnoreCase); i >= 0;
             i = text.IndexOf(find, i + find.Length, StringComparison.OrdinalIgnoreCase))
            count++;
        return count;
    }

    /// <summary>Adds <paramref name="delta"/> to the end (UI thread; <see cref="RiceAiMessage.AppendText"/> moves there).</summary>
    public void Append(string delta)
    {
        if (string.IsNullOrEmpty(delta))
            return;
        _text.Append(delta);
        _cached = null;
        if (!RiceAiObservable.MarshalToUiThread)
        {
            OnPropertyChanged(nameof(Text));
            return;
        }
        var elapsed = Stopwatch.GetElapsedTime(_lastRefresh);
        if (elapsed >= RefreshInterval)
            Refresh();
        else if (!_refreshPending)
        {
            _refreshPending = true;
            DispatcherTimer.RunOnce(Refresh, RefreshInterval - elapsed);
        }
    }

    /// <summary>Shows the text appended since the last refresh.</summary>
    public void Flush()
    {
        if (_refreshPending || !RiceAiObservable.MarshalToUiThread)
            Refresh();
    }

    private void Refresh()
    {
        _refreshPending = false;
        _lastRefresh = Stopwatch.GetTimestamp();
        OnPropertyChanged(nameof(Text));
    }
}

/// <summary>
/// The model's reasoning: collapsed under "Thinking…" while it runs (with a spinner), then "Thought for 8 s";
/// a click opens the text.
/// </summary>
public class RiceAiThinkingPart : RiceAiPart
{
    private readonly StringBuilder _text = new();
    private readonly long _started = Stopwatch.GetTimestamp();
    private bool _isActive = true;
    private bool _isExpanded;
    private TimeSpan? _duration;

    public string Text => _text.ToString();

    /// <summary>True while the model is still thinking.</summary>
    public bool IsActive
    {
        get => _isActive;
        private set => SetField(ref _isActive, value);
    }

    /// <summary>How long the thinking took; null while it runs.</summary>
    public TimeSpan? Duration
    {
        get => _duration;
        set
        {
            if (SetField(ref _duration, value))
                OnPropertyChanged(nameof(Header));
        }
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetField(ref _isExpanded, value);
    }

    /// <summary>"Thinking…" or "Thought for 8 s" (<see cref="RiceStrings.AiChatThinking"/>, <see cref="RiceStrings.AiChatThoughtFor"/>).</summary>
    public string Header => IsActive
        ? RiceStrings.AiChatThinking
        : string.Format(RiceStrings.AiChatThoughtFor, FormatDuration(Duration ?? TimeSpan.Zero));

    public void Append(string delta)
    {
        _text.Append(delta);
        OnPropertyChanged(nameof(Text));
    }

    /// <summary>Ends the thinking; the duration is measured from the creation of the part unless given.</summary>
    public void End(TimeSpan? duration = null)
    {
        if (!IsActive)
            return;
        Duration = duration ?? Stopwatch.GetElapsedTime(_started);
        IsActive = false;
        OnPropertyChanged(nameof(Header));
    }

    internal static string FormatDuration(TimeSpan duration) => duration.TotalSeconds < 60
        ? $"{Math.Max(1, (int)Math.Round(duration.TotalSeconds))} s"
        : $"{(int)duration.TotalMinutes} min {duration.Seconds} s";
}

/// <summary>
/// The steps of a finished answer folded into one line ("Worked for 12 s · 3 tools"), as the desktop AI apps show the
/// work before the final answer; a click opens them. Made by <see cref="RiceAiMessage.CollapseSteps"/>, or filled by the
/// application. Its <see cref="Parts"/> are shown with the same templates as the parts of a message.
/// </summary>
public class RiceAiStepsPart : RiceAiPart
{
    private bool _isExpanded;
    private TimeSpan? _duration;
    private string? _title;

    public RiceAiStepsPart()
    {
        Parts.CollectionChanged += (_, _) => Changed();
    }

    /// <summary>The folded parts: tool calls, thinking, the text between them.</summary>
    public ObservableCollection<RiceAiPart> Parts { get; } = [];

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetField(ref _isExpanded, value);
    }

    /// <summary>How long the steps took; shown in the <see cref="Header"/>.</summary>
    public TimeSpan? Duration
    {
        get => _duration;
        set
        {
            if (SetField(ref _duration, value))
                OnPropertyChanged(nameof(Header));
        }
    }

    /// <summary>The application's own header in place of the made one; null: the made one.</summary>
    public string? Title
    {
        get => _title;
        set
        {
            if (SetField(ref _title, value))
                OnPropertyChanged(nameof(Header));
        }
    }

    /// <summary>The tool calls among the <see cref="Parts"/>.</summary>
    public int ToolCallCount => Parts.OfType<RiceAiToolCallPart>().Count();

    /// <summary>A tool call among the <see cref="Parts"/> failed or was denied.</summary>
    public bool HasProblem => Parts.OfType<RiceAiToolCallPart>().Any(t => t.IsFailed || t.IsDenied);

    /// <summary>
    /// <see cref="Title"/>, or "Worked for 12 s · 3 tools" (<see cref="RiceStrings.AiChatWorkedFor"/>,
    /// <see cref="RiceStrings.AiChatToolCount"/>, <see cref="RiceStrings.AiChatSteps"/>).
    /// </summary>
    public string Header
    {
        get
        {
            if (!string.IsNullOrEmpty(Title))
                return Title;
            var pieces = new List<string>();
            if (Duration is { } duration)
                pieces.Add(string.Format(RiceStrings.AiChatWorkedFor, RiceAiThinkingPart.FormatDuration(duration)));
            if (ToolCallCount is var tools and > 0)
                pieces.Add(tools == 1 ? RiceStrings.AiChatToolCountOne : string.Format(RiceStrings.AiChatToolCount, tools));
            return pieces.Count > 0 ? string.Join(" · ", pieces) : RiceStrings.AiChatSteps;
        }
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(ToolCallCount));
        OnPropertyChanged(nameof(HasProblem));
        OnPropertyChanged(nameof(Header));
    }
}

/// <summary>State of a <see cref="RiceAiToolCallPart"/>.</summary>
public enum RiceAiToolCallStatus
{
    Running,
    Succeeded,
    Failed,

    /// <summary>The user refused the permission (<see cref="RiceAiPermissionPart"/>).</summary>
    Denied,
}

/// <summary>
/// A tool the model called (read a file, run a command, search the web…): a collapsible card with the state, the input
/// and the output, or a diff of an edited file (<see cref="OldText"/> / <see cref="NewText"/>).
/// </summary>
public class RiceAiToolCallPart : RiceAiPart
{
    private string _title = "";
    private string? _input;
    private string? _output;
    private RiceAiToolCallStatus _status = RiceAiToolCallStatus.Running;
    private bool _isExpanded;
    private string? _diffPath;
    private string? _oldText;
    private string? _newText;

    /// <summary>Tool name, e.g. <c>read_file</c>.</summary>
    public string Name { get; init; } = "";

    /// <summary>The line on the card, e.g. "Read src/App.cs"; defaults to <see cref="Name"/>.</summary>
    public string Title
    {
        get => string.IsNullOrEmpty(_title) ? Name : _title;
        set => SetField(ref _title, value);
    }

    /// <summary>Optional icon: a <c>MaterialIconKind</c> or any control; a wrench by default.</summary>
    public object? Icon { get; init; }

    /// <summary>The arguments, shown in a monospace block (e.g. JSON or a command line).</summary>
    public string? Input
    {
        get => _input;
        set
        {
            if (SetField(ref _input, value))
                OnPropertyChanged(nameof(HasInput));
        }
    }

    /// <summary>The result, shown in a monospace block.</summary>
    public string? Output
    {
        get => _output;
        set
        {
            if (SetField(ref _output, value))
                OnPropertyChanged(nameof(HasOutput));
        }
    }

    public RiceAiToolCallStatus Status
    {
        get => _status;
        set
        {
            if (!SetField(ref _status, value))
                return;
            OnPropertyChanged(nameof(IsRunning));
            OnPropertyChanged(nameof(IsSucceeded));
            OnPropertyChanged(nameof(IsFailed));
            OnPropertyChanged(nameof(IsDenied));
        }
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetField(ref _isExpanded, value);
    }

    /// <summary>File name shown over the diff.</summary>
    public string? DiffPath
    {
        get => _diffPath;
        set => SetField(ref _diffPath, value);
    }

    /// <summary>The file before the edit; with <see cref="NewText"/> the card shows a diff instead of the output.</summary>
    public string? OldText
    {
        get => _oldText;
        set
        {
            if (SetField(ref _oldText, value))
                OnPropertyChanged(nameof(HasDiff));
        }
    }

    public string? NewText
    {
        get => _newText;
        set
        {
            if (SetField(ref _newText, value))
                OnPropertyChanged(nameof(HasDiff));
        }
    }

    public bool IsRunning => Status == RiceAiToolCallStatus.Running;
    public bool IsSucceeded => Status == RiceAiToolCallStatus.Succeeded;
    public bool IsFailed => Status == RiceAiToolCallStatus.Failed;
    public bool IsDenied => Status == RiceAiToolCallStatus.Denied;
    public bool HasInput => !string.IsNullOrEmpty(Input);
    public bool HasOutput => !string.IsNullOrEmpty(Output) && !HasDiff;
    public bool HasDiff => OldText is not null && NewText is not null;

    /// <summary>Sets the output and the state (any thread).</summary>
    public void Complete(string? output = null, bool succeeded = true) => OnUiThread(() =>
    {
        if (output is not null)
            Output = output;
        Status = succeeded ? RiceAiToolCallStatus.Succeeded : RiceAiToolCallStatus.Failed;
    });

    /// <summary>Shows a diff of an edited file on the card (any thread).</summary>
    public void SetDiff(string? path, string oldText, string newText) => OnUiThread(() =>
    {
        DiffPath = path;
        OldText = oldText;
        NewText = newText;
    });
}

/// <summary>Meaning of a <see cref="RiceAiPermissionOption"/>.</summary>
public enum RiceAiPermissionKind
{
    AllowOnce,

    /// <summary>Allow this and similar actions from now on (the application remembers it).</summary>
    AllowAlways,

    Deny,
}

/// <summary>A button of a <see cref="RiceAiPermissionPart"/>.</summary>
public class RiceAiPermissionOption
{
    public RiceAiPermissionOption()
    {
    }

    public RiceAiPermissionOption(string id, string label, RiceAiPermissionKind kind)
    {
        Id = id;
        Label = label;
        Kind = kind;
    }

    public string Id { get; init; } = "";

    public string Label { get; init; } = "";

    public RiceAiPermissionKind Kind { get; init; }

    /// <summary>The accented button; Enter picks it.</summary>
    public bool IsDefault { get; init; }

    public bool IsAllow => Kind != RiceAiPermissionKind.Deny;

    /// <summary>"Allow once", "Always allow", "Deny" (from <see cref="RiceStrings"/>).</summary>
    public static IReadOnlyList<RiceAiPermissionOption> CreateDefaults() =>
    [
        new("allow-once", RiceStrings.AiChatAllowOnce, RiceAiPermissionKind.AllowOnce) { IsDefault = true },
        new("allow-always", RiceStrings.AiChatAllowAlways, RiceAiPermissionKind.AllowAlways),
        new("deny", RiceStrings.AiChatDeny, RiceAiPermissionKind.Deny),
    ];

    public override string ToString() => Label;
}

/// <summary>
/// A question in the answer before the model does something (edit a file, run a command): a card with buttons. The
/// answer comes back as <see cref="Response"/>; after it the card shrinks to one line with the choice.
/// </summary>
public class RiceAiPermissionPart : RiceAiPart
{
    private readonly TaskCompletionSource<RiceAiPermissionOption> _response =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private RiceAiPermissionOption? _selectedOption;
    private bool _isCancelled;

    public RiceAiPermissionPart(string title, string? description = null, IReadOnlyList<RiceAiPermissionOption>? options = null)
    {
        Title = title;
        Description = description;
        Options = options is { Count: > 0 } ? options : RiceAiPermissionOption.CreateDefaults();
    }

    /// <summary>The question, e.g. "Edit src/App.cs?".</summary>
    public string Title { get; }

    /// <summary>Details in a monospace block, e.g. the command line.</summary>
    public string? Description { get; }

    public bool HasDescription => !string.IsNullOrEmpty(Description);

    public IReadOnlyList<RiceAiPermissionOption> Options { get; }

    /// <summary>The tool call the permission is for: a "Deny" marks it <see cref="RiceAiToolCallStatus.Denied"/>.</summary>
    public RiceAiToolCallPart? ToolCall { get; init; }

    /// <summary>The user's choice; null while the question is open.</summary>
    public RiceAiPermissionOption? SelectedOption
    {
        get => _selectedOption;
        private set
        {
            if (!SetField(ref _selectedOption, value))
                return;
            OnPropertyChanged(nameof(IsPending));
            OnPropertyChanged(nameof(IsAllowed));
            OnPropertyChanged(nameof(IsDenied));
        }
    }

    /// <summary>The question was dropped (the answer was stopped); no button can be clicked any more.</summary>
    public bool IsCancelled
    {
        get => _isCancelled;
        private set
        {
            if (SetField(ref _isCancelled, value))
                OnPropertyChanged(nameof(IsPending));
        }
    }

    public bool IsPending => SelectedOption is null && !IsCancelled;
    public bool IsAllowed => SelectedOption?.IsAllow == true;
    public bool IsDenied => SelectedOption is { IsAllow: false };

    /// <summary>Completes with the clicked option; canceled when the question is dropped.</summary>
    public Task<RiceAiPermissionOption> Response => _response.Task;

    /// <summary>Answers the question, as a click on <paramref name="option"/> would (UI thread).</summary>
    public void Choose(RiceAiPermissionOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        if (!IsPending)
            return;
        SelectedOption = option;
        if (!option.IsAllow && ToolCall is { } toolCall)
            toolCall.Status = RiceAiToolCallStatus.Denied;
        _response.TrySetResult(option);
    }

    internal void Cancel()
    {
        if (!IsPending)
            return;
        IsCancelled = true;
        _response.TrySetCanceled();
    }
}
