using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace KD.Avalonia.Rice.Controls.AiChat;

/// <summary>Who wrote a <see cref="RiceAiMessage"/>.</summary>
public enum RiceAiRole
{
    User,
    Assistant,

    /// <summary>A note of the application in the conversation (e.g. "Conversation cleared"), centered and muted.</summary>
    System,
}

/// <summary>State of a <see cref="RiceAiMessage"/>.</summary>
public enum RiceAiMessageStatus
{
    /// <summary>Sent, the answer has not started yet ("…").</summary>
    Pending,

    /// <summary>The answer is being written; the parts still grow.</summary>
    Streaming,

    Complete,

    /// <summary>Stopped by the user before the end.</summary>
    Cancelled,

    /// <summary>Failed; <see cref="RiceAiMessage.ErrorText"/> says why, a retry button is shown.</summary>
    Error,
}

/// <summary>The user's rating of an answer.</summary>
public enum RiceAiFeedback
{
    None,
    Good,
    Bad,
}

/// <summary>
/// Base of the AI chat model classes: property change notification for the bindings. Changes may come from any thread
/// (e.g. a streaming response); the helpers move them to the UI thread.
/// </summary>
public abstract class RiceAiObservable : INotifyPropertyChanged
{
    // Tests run without a dispatcher loop: they change the model on their own thread.
    internal static bool MarshalToUiThread { get; set; } = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>Runs <paramref name="action"/> on the UI thread: at once when called there, else posted.</summary>
    protected static void OnUiThread(Action action)
    {
        if (!MarshalToUiThread || Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Post(action);
    }

    /// <summary>Like <see cref="OnUiThread(Action)"/>, with a result.</summary>
    protected static Task<T> OnUiThread<T>(Func<T> func) =>
        !MarshalToUiThread || Dispatcher.UIThread.CheckAccess()
            ? Task.FromResult(func())
            : Dispatcher.UIThread.InvokeAsync(func).GetTask();
}

/// <summary>An entry of a selector of <see cref="RiceAiChat"/>: a model, an effort level or a permission mode.</summary>
public class RiceAiChoice
{
    public RiceAiChoice()
    {
    }

    public RiceAiChoice(string id, string name, string? description = null)
    {
        Id = id;
        Name = name;
        Description = description;
    }

    /// <summary>What the application works with, e.g. the model id sent to the API.</summary>
    public string Id { get; init; } = "";

    /// <summary>Shown in the selector.</summary>
    public string Name { get; init; } = "";

    /// <summary>Second line in the open list, e.g. "Fastest for everyday tasks".</summary>
    public string? Description { get; init; }

    /// <summary>Optional icon: a <c>MaterialIconKind</c>, a geometry or any control.</summary>
    public object? Icon { get; init; }

    public override string ToString() => Name;
}

/// <summary>A file or picture attached to a prompt.</summary>
public class RiceAiAttachment
{
    public string Name { get; init; } = "";

    /// <summary>Local path of the file; null for a picture pasted from the clipboard.</summary>
    public string? Path { get; init; }

    /// <summary>E.g. <c>image/png</c>; guessed from the file extension when the control adds the file.</summary>
    public string? MimeType { get; init; }

    /// <summary>Size in bytes, if known.</summary>
    public long? Size { get; init; }

    /// <summary>Picture shown on the chip instead of the file icon (pasted or attached images).</summary>
    public Bitmap? Thumbnail { get; init; }

    /// <summary>The pasted picture itself (no <see cref="Path"/>).</summary>
    public Bitmap? Bitmap { get; init; }

    /// <summary>Anything the application wants to keep with the attachment (e.g. an upload id).</summary>
    public object? Tag { get; set; }

    public bool IsImage => MimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true;

    internal static string? GuessMimeType(string fileName) => System.IO.Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".pdf" => "application/pdf",
        ".txt" or ".log" => "text/plain",
        ".md" => "text/markdown",
        ".json" => "application/json",
        ".csv" => "text/csv",
        ".html" or ".htm" => "text/html",
        ".xml" or ".axaml" or ".xaml" or ".csproj" => "application/xml",
        ".cs" or ".py" or ".js" or ".ts" or ".java" or ".c" or ".cpp" or ".h" or ".rs" or ".go" or ".sh" => "text/plain",
        _ => null,
    };
}

/// <summary>A command offered when the prompt starts with "/" (e.g. <c>/clear</c>).</summary>
public class RiceAiSlashCommand
{
    public RiceAiSlashCommand()
    {
    }

    public RiceAiSlashCommand(string name, string? description = null)
    {
        Name = name;
        Description = description;
    }

    /// <summary>Name without the slash, e.g. <c>clear</c>.</summary>
    public string Name { get; init; } = "";

    public string? Description { get; init; }

    /// <summary>Shown after the name, e.g. <c>&lt;model&gt;</c>; a command with arguments keeps the prompt open to type them.</summary>
    public string? ArgumentHint { get; init; }

    public object? Icon { get; init; }

    public override string ToString() => "/" + Name;
}

/// <summary>A suggestion after "@" (a file, a symbol, a person…), from <see cref="RiceAiChat.MentionProvider"/>.</summary>
public class RiceAiMention
{
    /// <summary>The text put after the "@", e.g. <c>src/App.cs</c>.</summary>
    public string InsertText { get; init; } = "";

    /// <summary>Shown in the list; defaults to <see cref="InsertText"/>.</summary>
    public string? Title { get; init; }

    public string? Description { get; init; }

    public object? Icon { get; init; }

    /// <summary>Anything the application wants back in <see cref="RiceAiPrompt.Mentions"/> (e.g. a file object).</summary>
    public object? Tag { get; init; }

    public override string ToString() => "@" + InsertText;
}

/// <summary>Tokens (and cost) of an answer, shown in the message's info tooltip.</summary>
public record RiceAiUsage(long InputTokens, long OutputTokens, decimal? Cost = null, string? Currency = "USD");

/// <summary>What the user submitted, with the choices of the selectors at that moment.</summary>
public class RiceAiPrompt
{
    /// <summary>The prompt text, trimmed. With a <see cref="SlashCommand"/> the text after the command name.</summary>
    public string Text { get; init; } = "";

    public IReadOnlyList<RiceAiAttachment> Attachments { get; init; } = [];

    public RiceAiChoice? Model { get; init; }

    public RiceAiChoice? Effort { get; init; }

    public RiceAiChoice? PermissionMode { get; init; }

    /// <summary>The command when the prompt started with one of <see cref="RiceAiChat.SlashCommands"/>.</summary>
    public RiceAiSlashCommand? SlashCommand { get; init; }

    /// <summary>The suggestions picked after "@" that are still in the text.</summary>
    public IReadOnlyList<RiceAiMention> Mentions { get; init; } = [];

    /// <summary>
    /// Sent while an answer was being written (<see cref="RiceAiChat.AllowSubmitWhileBusy"/>): the application queues it
    /// for after the answer, or steers the answer with it; mark a queued message with <see cref="RiceAiMessage.IsQueued"/>.
    /// </summary>
    public bool WhileBusy { get; init; }

    /// <summary>
    /// Sent with Ctrl+Enter (<see cref="RiceAiChat.SubmitQueued"/>): to wait until the running answer ends, while Enter
    /// may steer it. Without a running answer the application sends it as usual.
    /// </summary>
    public bool Queue { get; init; }
}

/// <summary>
/// A button of the application under the messages, after the built in ones (e.g. "Back to here", "Branch from here").
/// The <see cref="Command"/> gets the message; <see cref="RiceAiChat.MessageActionInvoked"/> is raised too.
/// </summary>
public class RiceAiMessageAction
{
    public RiceAiMessageAction()
    {
    }

    public RiceAiMessageAction(string title, object? icon = null, System.Windows.Input.ICommand? command = null)
    {
        Title = title;
        Icon = icon;
        Command = command;
    }

    /// <summary>The tooltip and the accessible name of the button.</summary>
    public string Title { get; init; } = "";

    /// <summary>A <c>MaterialIconKind</c>, an image or any control.</summary>
    public object? Icon { get; init; }

    /// <summary>Executed with the <see cref="RiceAiMessage"/>; a false <c>CanExecute</c> disables the button.</summary>
    public System.Windows.Input.ICommand? Command { get; init; }

    /// <summary>The messages that get the button: user or assistant ones; null: both.</summary>
    public RiceAiRole? Role { get; init; }

    /// <summary>Decides per message whether it gets the button (asked when the message is shown); null: every one.</summary>
    public Func<RiceAiMessage, bool>? AppliesTo { get; init; }

    /// <summary>Whether a message gets the button: its role, then <see cref="AppliesTo"/>.</summary>
    public bool IsFor(RiceAiMessage message) =>
        message.Role != RiceAiRole.System && (Role is not { } role || role == message.Role) && AppliesTo?.Invoke(message) != false;

    public override string ToString() => Title;
}
