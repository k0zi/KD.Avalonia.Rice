using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace KD.Avalonia.Rice.Controls.AiChat;

/// <summary>
/// Chat with an AI assistant, like the desktop apps of the big AI services: the conversation (<see cref="ItemsSource"/>,
/// <see cref="RiceAiMessage"/>s with streamed Markdown, thinking, tool calls and permission questions) and the prompt box
/// with attachments and selectors for the model, the effort and the permission mode. "/" offers
/// <see cref="SlashCommands"/>, "@" the suggestions of <see cref="MentionProvider"/>. The control is only the user interface:
/// <see cref="PromptSubmitted"/> / <see cref="SubmitCommand"/> hand the prompt to the application, which calls its model
/// and streams the answer into a <see cref="RiceAiMessage"/>.
/// </summary>
public class RiceAiChat : TemplatedControl
{
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<RiceAiChat, string?>(nameof(Text), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> PlaceholderTextProperty =
        AvaloniaProperty.Register<RiceAiChat, string?>(nameof(PlaceholderText));

    public static readonly StyledProperty<bool> IsBusyProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(IsBusy));

    public static readonly DirectProperty<RiceAiChat, ObservableCollection<RiceAiAttachment>> AttachmentsProperty =
        AvaloniaProperty.RegisterDirect<RiceAiChat, ObservableCollection<RiceAiAttachment>>(nameof(Attachments), o => o.Attachments);

    public static readonly StyledProperty<IEnumerable<RiceAiChoice>?> ModelsProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable<RiceAiChoice>?>(nameof(Models));

    public static readonly StyledProperty<RiceAiChoice?> SelectedModelProperty =
        AvaloniaProperty.Register<RiceAiChat, RiceAiChoice?>(nameof(SelectedModel), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IEnumerable<RiceAiChoice>?> EffortLevelsProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable<RiceAiChoice>?>(nameof(EffortLevels));

    public static readonly StyledProperty<RiceAiChoice?> SelectedEffortProperty =
        AvaloniaProperty.Register<RiceAiChat, RiceAiChoice?>(nameof(SelectedEffort), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IEnumerable<RiceAiChoice>?> PermissionModesProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable<RiceAiChoice>?>(nameof(PermissionModes));

    public static readonly StyledProperty<RiceAiChoice?> SelectedPermissionModeProperty =
        AvaloniaProperty.Register<RiceAiChat, RiceAiChoice?>(nameof(SelectedPermissionMode), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> ContextUsageProperty =
        AvaloniaProperty.Register<RiceAiChat, double>(nameof(ContextUsage), double.NaN);

    public static readonly StyledProperty<string?> ContextUsageTextProperty =
        AvaloniaProperty.Register<RiceAiChat, string?>(nameof(ContextUsageText));

    public static readonly StyledProperty<IEnumerable<RiceAiSlashCommand>?> SlashCommandsProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable<RiceAiSlashCommand>?>(nameof(SlashCommands));

    public static readonly StyledProperty<Func<string, CancellationToken, Task<IEnumerable<RiceAiMention>>>?> MentionProviderProperty =
        AvaloniaProperty.Register<RiceAiChat, Func<string, CancellationToken, Task<IEnumerable<RiceAiMention>>>?>(nameof(MentionProvider));

    public static readonly StyledProperty<IEnumerable<string>?> SuggestionsProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable<string>?>(nameof(Suggestions));

    public static readonly StyledProperty<string?> WelcomeTitleProperty =
        AvaloniaProperty.Register<RiceAiChat, string?>(nameof(WelcomeTitle));

    public static readonly StyledProperty<string?> WelcomeDescriptionProperty =
        AvaloniaProperty.Register<RiceAiChat, string?>(nameof(WelcomeDescription));

    public static readonly StyledProperty<object?> WelcomeIconProperty =
        AvaloniaProperty.Register<RiceAiChat, object?>(nameof(WelcomeIcon));

    public static readonly StyledProperty<bool> AllowAttachmentsProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(AllowAttachments), true);

    public static readonly StyledProperty<bool> ShowMessageActionsProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(ShowMessageActions), true);

    public static readonly StyledProperty<object?> ComposerToolbarContentProperty =
        AvaloniaProperty.Register<RiceAiChat, object?>(nameof(ComposerToolbarContent));

    public static readonly StyledProperty<double> ContentMaxWidthProperty =
        AvaloniaProperty.Register<RiceAiChat, double>(nameof(ContentMaxWidth), 800);

    public static readonly StyledProperty<ICommand?> SubmitCommandProperty =
        AvaloniaProperty.Register<RiceAiChat, ICommand?>(nameof(SubmitCommand));

    public static readonly StyledProperty<ICommand?> StopCommandProperty =
        AvaloniaProperty.Register<RiceAiChat, ICommand?>(nameof(StopCommand));

    public static readonly StyledProperty<bool> AutoScrollProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(AutoScroll), true);

    public static readonly StyledProperty<bool> AllowSubmitWhileBusyProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(AllowSubmitWhileBusy));

    public static readonly StyledProperty<IEnumerable<RiceAiMessageAction>?> MessageActionsProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable<RiceAiMessageAction>?>(nameof(MessageActions));

    public static readonly StyledProperty<string?> InlineSuggestionProperty =
        AvaloniaProperty.Register<RiceAiChat, string?>(nameof(InlineSuggestion));

    public static readonly StyledProperty<bool> ShowLatestButtonProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(ShowLatestButton), true);

    public static readonly StyledProperty<IEnumerable<string>?> PromptHistoryProperty =
        AvaloniaProperty.Register<RiceAiChat, IEnumerable<string>?>(nameof(PromptHistory));

    public static readonly StyledProperty<bool> AllowPromptHistoryProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(AllowPromptHistory), true);

    public static readonly StyledProperty<bool> ContinueListsProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(ContinueLists), true);

    public static readonly StyledProperty<bool> KeepReadingPositionProperty =
        AvaloniaProperty.Register<RiceAiChat, bool>(nameof(KeepReadingPosition), true);

    public static readonly RoutedEvent<RiceAiFilesEventArgs> FilesReceivedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiFilesEventArgs>(nameof(FilesReceived), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceAiAttachmentEventArgs> AttachmentClickedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiAttachmentEventArgs>(nameof(AttachmentClicked), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceAiAttachmentEventArgs> AttachmentContextRequestedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiAttachmentEventArgs>(nameof(AttachmentContextRequested), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceAiMessageActionEventArgs> MessageActionInvokedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiMessageActionEventArgs>(nameof(MessageActionInvoked), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceAiPromptEventArgs> PromptSubmittedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiPromptEventArgs>(nameof(PromptSubmitted), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RoutedEventArgs> StopRequestedEvent =
        RoutedEvent.Register<RiceAiChat, RoutedEventArgs>(nameof(StopRequested), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceAiMessageEventArgs> RegenerateRequestedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiMessageEventArgs>(nameof(RegenerateRequested), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceAiEditEventArgs> EditRequestedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiEditEventArgs>(nameof(EditRequested), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RiceAiMessageEventArgs> FeedbackChangedEvent =
        RoutedEvent.Register<RiceAiChat, RiceAiMessageEventArgs>(nameof(FeedbackChanged), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RoutedEventArgs> AttachRequestedEvent =
        RoutedEvent.Register<RiceAiChat, RoutedEventArgs>(nameof(AttachRequested), RoutingStrategies.Bubble);

    private const double BottomTolerance = 32;
    private static readonly TimeSpan MentionDelay = TimeSpan.FromMilliseconds(120);

    private readonly List<RiceAiMention> _pickedMentions = [];
    private TextBox? _textBox;
    private Button? _sendButton;
    private Button? _attachButton;
    private ScrollViewer? _scrollViewer;
    private RiceProgressRing? _contextRing;
    private Control? _suggestionPanel;
    private ListBox? _suggestionList;
    private ItemsControl? _itemsControl;
    private Button? _latestButton;
    private TextBlock? _latestText;
    private INotifyCollectionChanged? _observed;
    private bool _stickToBottom = true;
    private bool _newContent;
    private ComposerTrigger? _trigger;
    private CancellationTokenSource? _mentionSearch;
    private readonly AiPromptHistory _history = new();
    private bool _recalling;
    // Where the user reads: the message at the top of the view, how far below the view's top it starts, its height.
    private (Control Container, double Delta, double Height)? _reading;
    private double _readingWidth = double.NaN;
    private bool _restoring;

    public RiceAiChat()
    {
        // Style priority: RiceStrings is read at runtime (localization), a style or local value still wins.
        SetValue(PlaceholderTextProperty, RiceStrings.AiChatPlaceholder, BindingPriority.Style);
        SetValue(WelcomeTitleProperty, RiceStrings.AiChatWelcomeTitle, BindingPriority.Style);
        Attachments.CollectionChanged += (_, _) => UpdateComposerState();
        AddHandler(Button.ClickEvent, OnButtonClick);
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        AddHandler(TappedEvent, OnTapped);
        AddHandler(ContextRequestedEvent, OnContextRequested);
        UpdatePseudoClasses();
    }

    /// <summary>The conversation, typically an <c>ObservableCollection&lt;RiceAiMessage&gt;</c>.</summary>
    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>The prompt being typed (two-way).</summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    /// <summary>An answer is being written: the send button becomes a stop button, Esc stops, prompts are not sent.</summary>
    public bool IsBusy
    {
        get => GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    /// <summary>The files and pictures of the next prompt (chips over the prompt box); cleared on submit.</summary>
    public ObservableCollection<RiceAiAttachment> Attachments { get; } = [];

    /// <summary>The models offered in the selector; no selector without them. The first is selected when none is.</summary>
    public IEnumerable<RiceAiChoice>? Models
    {
        get => GetValue(ModelsProperty);
        set => SetValue(ModelsProperty, value);
    }

    public RiceAiChoice? SelectedModel
    {
        get => GetValue(SelectedModelProperty);
        set => SetValue(SelectedModelProperty, value);
    }

    /// <summary>Effort / reasoning levels (e.g. Low, Medium, High); no selector without them.</summary>
    public IEnumerable<RiceAiChoice>? EffortLevels
    {
        get => GetValue(EffortLevelsProperty);
        set => SetValue(EffortLevelsProperty, value);
    }

    public RiceAiChoice? SelectedEffort
    {
        get => GetValue(SelectedEffortProperty);
        set => SetValue(SelectedEffortProperty, value);
    }

    /// <summary>What the assistant may do without asking (e.g. Ask first, Accept edits, Plan only); no selector without them.</summary>
    public IEnumerable<RiceAiChoice>? PermissionModes
    {
        get => GetValue(PermissionModesProperty);
        set => SetValue(PermissionModesProperty, value);
    }

    public RiceAiChoice? SelectedPermissionMode
    {
        get => GetValue(SelectedPermissionModeProperty);
        set => SetValue(SelectedPermissionModeProperty, value);
    }

    /// <summary>Used part of the model's context window, 0–1, shown as a small ring; NaN (the default) hides it.</summary>
    public double ContextUsage
    {
        get => GetValue(ContextUsageProperty);
        set => SetValue(ContextUsageProperty, value);
    }

    /// <summary>Tooltip of the context ring, e.g. "92k / 200k tokens"; defaults to <see cref="RiceStrings.AiChatContextUsage"/>.</summary>
    public string? ContextUsageText
    {
        get => GetValue(ContextUsageTextProperty);
        set => SetValue(ContextUsageTextProperty, value);
    }

    /// <summary>Commands offered when the prompt starts with "/"; a submitted command is in <see cref="RiceAiPrompt.SlashCommand"/>.</summary>
    public IEnumerable<RiceAiSlashCommand>? SlashCommands
    {
        get => GetValue(SlashCommandsProperty);
        set => SetValue(SlashCommandsProperty, value);
    }

    /// <summary>
    /// Suggestions after "@" for the typed text (e.g. files of the project). Called on the UI thread after a short pause
    /// in typing; the token is canceled when the text changes again.
    /// </summary>
    public Func<string, CancellationToken, Task<IEnumerable<RiceAiMention>>>? MentionProvider
    {
        get => GetValue(MentionProviderProperty);
        set => SetValue(MentionProviderProperty, value);
    }

    /// <summary>Prompt starters shown in an empty conversation; a click sends the prompt.</summary>
    public IEnumerable<string>? Suggestions
    {
        get => GetValue(SuggestionsProperty);
        set => SetValue(SuggestionsProperty, value);
    }

    /// <summary>Heading of an empty conversation; defaults to <see cref="RiceStrings.AiChatWelcomeTitle"/>.</summary>
    public string? WelcomeTitle
    {
        get => GetValue(WelcomeTitleProperty);
        set => SetValue(WelcomeTitleProperty, value);
    }

    public string? WelcomeDescription
    {
        get => GetValue(WelcomeDescriptionProperty);
        set => SetValue(WelcomeDescriptionProperty, value);
    }

    /// <summary>Icon over the welcome heading: a <c>MaterialIconKind</c>, an image or any control.</summary>
    public object? WelcomeIcon
    {
        get => GetValue(WelcomeIconProperty);
        set => SetValue(WelcomeIconProperty, value);
    }

    /// <summary>Shows the attach button and accepts dropped files and pasted pictures. Default true.</summary>
    public bool AllowAttachments
    {
        get => GetValue(AllowAttachmentsProperty);
        set => SetValue(AllowAttachmentsProperty, value);
    }

    /// <summary>Copy, regenerate, edit and rating buttons under the messages. Default true.</summary>
    public bool ShowMessageActions
    {
        get => GetValue(ShowMessageActionsProperty);
        set => SetValue(ShowMessageActionsProperty, value);
    }

    /// <summary>Extra content in the toolbar of the prompt box, after the permission mode (e.g. a "web search" toggle).</summary>
    public object? ComposerToolbarContent
    {
        get => GetValue(ComposerToolbarContentProperty);
        set => SetValue(ComposerToolbarContentProperty, value);
    }

    /// <summary>Width of the centered column of the messages and the prompt box. Default 800.</summary>
    public double ContentMaxWidth
    {
        get => GetValue(ContentMaxWidthProperty);
        set => SetValue(ContentMaxWidthProperty, value);
    }

    /// <summary>Executed with the <see cref="RiceAiPrompt"/> on submit; <c>CanExecute</c> false keeps the prompt.</summary>
    public ICommand? SubmitCommand
    {
        get => GetValue(SubmitCommandProperty);
        set => SetValue(SubmitCommandProperty, value);
    }

    /// <summary>Executed when the user stops the answer (stop button, Esc).</summary>
    public ICommand? StopCommand
    {
        get => GetValue(StopCommandProperty);
        set => SetValue(StopCommandProperty, value);
    }

    /// <summary>Follows the growing answer while the view is at the bottom. Default true.</summary>
    public bool AutoScroll
    {
        get => GetValue(AutoScrollProperty);
        set => SetValue(AutoScrollProperty, value);
    }

    /// <summary>
    /// Prompts are sent while an answer is being written too (Enter, the send button), with
    /// <see cref="RiceAiPrompt.WhileBusy"/>: the application queues them or steers the answer. The send button stops the
    /// answer only while the prompt box is empty; Esc always stops. Default false: nothing is sent while busy.
    /// </summary>
    public bool AllowSubmitWhileBusy
    {
        get => GetValue(AllowSubmitWhileBusyProperty);
        set => SetValue(AllowSubmitWhileBusyProperty, value);
    }

    /// <summary>Buttons of the application under the messages, after copy, edit and the others (e.g. "Back to here").</summary>
    public IEnumerable<RiceAiMessageAction>? MessageActions
    {
        get => GetValue(MessageActionsProperty);
        set => SetValue(MessageActionsProperty, value);
    }

    /// <summary>
    /// A likely next prompt, shown in the empty prompt box instead of the placeholder; Tab takes it into the box (e.g. a
    /// follow-up question the assistant suggested). Null: the placeholder.
    /// </summary>
    public string? InlineSuggestion
    {
        get => GetValue(InlineSuggestionProperty);
        set => SetValue(InlineSuggestionProperty, value);
    }

    /// <summary>
    /// A "Back to latest" button over the bottom of the conversation while it is scrolled up; it says "New content" when
    /// more came meanwhile. Default true.
    /// </summary>
    public bool ShowLatestButton
    {
        get => GetValue(ShowLatestButtonProperty);
        set => SetValue(ShowLatestButtonProperty, value);
    }

    /// <summary>A button of <see cref="MessageActions"/> was clicked (after its command ran).</summary>
    public event EventHandler<RiceAiMessageActionEventArgs>? MessageActionInvoked
    {
        add => AddHandler(MessageActionInvokedEvent, value);
        remove => RemoveHandler(MessageActionInvokedEvent, value);
    }

    public event EventHandler<RiceAiPromptEventArgs>? PromptSubmitted
    {
        add => AddHandler(PromptSubmittedEvent, value);
        remove => RemoveHandler(PromptSubmittedEvent, value);
    }

    public event EventHandler<RoutedEventArgs>? StopRequested
    {
        add => AddHandler(StopRequestedEvent, value);
        remove => RemoveHandler(StopRequestedEvent, value);
    }

    /// <summary>The regenerate button of an answer, or the retry button of a failed one.</summary>
    public event EventHandler<RiceAiMessageEventArgs>? RegenerateRequested
    {
        add => AddHandler(RegenerateRequestedEvent, value);
        remove => RemoveHandler(RegenerateRequestedEvent, value);
    }

    /// <summary>A user message was edited and sent again; the application decides what happens to the answers after it.</summary>
    public event EventHandler<RiceAiEditEventArgs>? EditRequested
    {
        add => AddHandler(EditRequestedEvent, value);
        remove => RemoveHandler(EditRequestedEvent, value);
    }

    /// <summary>The 👍 / 👎 of an answer changed (<see cref="RiceAiMessage.Feedback"/>).</summary>
    public event EventHandler<RiceAiMessageEventArgs>? FeedbackChanged
    {
        add => AddHandler(FeedbackChangedEvent, value);
        remove => RemoveHandler(FeedbackChangedEvent, value);
    }

    /// <summary>Raised by the attach button before the file picker opens; set <c>Handled</c> to attach in an own way.</summary>
    public event EventHandler<RoutedEventArgs>? AttachRequested
    {
        add => AddHandler(AttachRequestedEvent, value);
        remove => RemoveHandler(AttachRequestedEvent, value);
    }

    /// <summary>
    /// What ↑ and ↓ step through in the prompt box, the newest first (e.g. the prompts of every conversation); null:
    /// the user messages of <see cref="ItemsSource"/>. Read when ↑ is first pressed after typing.
    /// </summary>
    public IEnumerable<string>? PromptHistory
    {
        get => GetValue(PromptHistoryProperty);
        set => SetValue(PromptHistoryProperty, value);
    }

    /// <summary>↑ and ↓ in the prompt box step through what was sent, as in a terminal. Default true.</summary>
    public bool AllowPromptHistory
    {
        get => GetValue(AllowPromptHistoryProperty);
        set => SetValue(AllowPromptHistoryProperty, value);
    }

    /// <summary>Shift+Enter on a list item ("- ", "1. ") starts the next item; on an empty item it ends the list. Default true.</summary>
    public bool ContinueLists
    {
        get => GetValue(ContinueListsProperty);
        set => SetValue(ContinueListsProperty, value);
    }

    /// <summary>
    /// When the conversation is laid out again (a narrower or wider window, steps opened above), the message read at the
    /// top of the view stays there. Default true.
    /// </summary>
    public bool KeepReadingPosition
    {
        get => GetValue(KeepReadingPositionProperty);
        set => SetValue(KeepReadingPositionProperty, value);
    }

    /// <summary>The caret in the prompt box (where <see cref="InsertText"/> puts its text).</summary>
    public int CaretIndex
    {
        get => _textBox?.CaretIndex ?? Text?.Length ?? 0;
        set
        {
            if (_textBox is { } box)
                box.CaretIndex = value;
        }
    }

    /// <summary>
    /// Files were dropped on the chat or pasted, before they are taken: set <c>Handled</c> to take them in an own way
    /// (e.g. a text file as a card with its content). Unhandled, they become <see cref="Attachments"/>; dropped with
    /// Shift, their paths are put in the prompt at the caret (<see cref="InsertPaths"/>).
    /// </summary>
    public event EventHandler<RiceAiFilesEventArgs>? FilesReceived
    {
        add => AddHandler(FilesReceivedEvent, value);
        remove => RemoveHandler(FilesReceivedEvent, value);
    }

    /// <summary>A file or picture of a sent message, or of the prompt box, was clicked (e.g. to open it).</summary>
    public event EventHandler<RiceAiAttachmentEventArgs>? AttachmentClicked
    {
        add => AddHandler(AttachmentClickedEvent, value);
        remove => RemoveHandler(AttachmentClickedEvent, value);
    }

    /// <summary>
    /// The context menu of a file or picture was asked for (right click, the menu key): open an own menu at
    /// <see cref="RiceAiAttachmentEventArgs.Target"/> and set <c>Handled</c>.
    /// </summary>
    public event EventHandler<RiceAiAttachmentEventArgs>? AttachmentContextRequested
    {
        add => AddHandler(AttachmentContextRequestedEvent, value);
        remove => RemoveHandler(AttachmentContextRequestedEvent, value);
    }

    protected override Type StyleKeyOverride => typeof(RiceAiChat);

    /// <summary>
    /// Sends the prompt (same as Enter): raises <see cref="PromptSubmitted"/>, executes <see cref="SubmitCommand"/>, then
    /// clears the prompt and the attachments. Nothing happens while <see cref="IsBusy"/> or without text and attachments.
    /// </summary>
    public bool Submit() => SubmitCore(queue: false);

    /// <summary>
    /// Sends the prompt to wait for the running answer (same as Ctrl+Enter): like <see cref="Submit"/>, with
    /// <see cref="RiceAiPrompt.Queue"/> set.
    /// </summary>
    public bool SubmitQueued() => SubmitCore(queue: true);

    /// <summary>Puts text in the prompt box in place of the selection, at the caret.</summary>
    public void InsertText(string text) => Insert(text, spaced: false);

    /// <summary>Puts paths in the prompt box at the caret: quoted when they have white space, spaced from the words around.</summary>
    public void InsertPaths(IEnumerable<string> paths)
    {
        var inserted = string.Join(' ', paths.Select(AiComposerText.QuotePath));
        if (inserted.Length > 0)
            Insert(inserted, spaced: true);
    }

    private void Insert(string inserted, bool spaced)
    {
        var current = Text ?? "";
        var (start, end) = _textBox is { } box ? (box.SelectionStart, box.SelectionEnd) : (current.Length, current.Length);
        var (text, caret) = AiComposerText.Insert(current, start, end, inserted, spaced);
        SetCurrentValue(TextProperty, text);
        PlaceCaret(caret);
    }

    private void PlaceCaret(int caret)
    {
        if (_textBox is not { } box)
            return;
        box.SelectionStart = caret;
        box.SelectionEnd = caret;
        box.CaretIndex = caret;
    }

    private bool SubmitCore(bool queue)
    {
        if (BuildPrompt(queue) is not { } prompt)
            return false;
        if (SubmitCommand is { } command && !command.CanExecute(prompt))
            return false;

        CloseSuggestions();
        _stickToBottom = true;
        RaiseEvent(new RiceAiPromptEventArgs(PromptSubmittedEvent, prompt));
        SubmitCommand?.Execute(prompt);
        SetCurrentValue(TextProperty, null);
        Attachments.Clear();
        _pickedMentions.Clear();
        _textBox?.Focus();
        return true;
    }

    /// <summary>Asks the application to stop the answer (same as the stop button or Esc).</summary>
    public void Stop()
    {
        RaiseEvent(new RoutedEventArgs(StopRequestedEvent));
        if (StopCommand is { } command && command.CanExecute(null))
            command.Execute(null);
    }

    /// <summary>Moves the keyboard focus into the prompt box.</summary>
    public void FocusInput() => _textBox?.Focus();

    public void ScrollToEnd()
    {
        _stickToBottom = true;
        _newContent = false;
        _scrollViewer?.ScrollToEnd();
        UpdateLatestButton();
    }

    /// <summary>Scrolls a message into view (e.g. the match of a find bar); the view stops following the answer.</summary>
    public bool ScrollIntoView(RiceAiMessage message)
    {
        if (_itemsControl?.ContainerFromItem(message) is not { } container)
            return false;
        _stickToBottom = false;
        container.BringIntoView();
        UpdateLatestButton();
        return true;
    }

    /// <summary>The "Back to latest" button is shown (for the tests).</summary>
    internal bool IsLatestButtonShown => _latestButton?.IsVisible == true;

    /// <summary>Adds files as attachments (pictures get a thumbnail). Used by the file picker and drag and drop.</summary>
    public async Task AddFilesAsync(IEnumerable<IStorageItem> items)
    {
        foreach (var file in items.OfType<IStorageFile>())
        {
            var mime = RiceAiAttachment.GuessMimeType(file.Name);
            long? size = null;
            Bitmap? thumbnail = null;
            try
            {
                size = (long?)(await file.GetBasicPropertiesAsync()).Size;
                if (mime?.StartsWith("image/", StringComparison.Ordinal) == true)
                {
                    await using var stream = await file.OpenReadAsync();
                    thumbnail = Bitmap.DecodeToHeight(stream, 96);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                // A file that cannot be read still becomes a chip; the application reports the problem when it sends it.
            }
            Attachments.Add(new RiceAiAttachment
            {
                Name = file.Name,
                Path = file.TryGetLocalPath(),
                MimeType = mime,
                Size = size,
                Thumbnail = thumbnail,
            });
        }
    }

    /// <summary>The prompt that <see cref="Submit"/> would send; null when there is nothing to send or an answer runs.</summary>
    internal RiceAiPrompt? BuildPrompt(bool queue = false)
    {
        var text = Text?.Trim() ?? "";
        if ((IsBusy && !AllowSubmitWhileBusy) || (text.Length == 0 && Attachments.Count == 0))
            return null;

        RiceAiSlashCommand? command = null;
        if (AiComposerText.ParseCommand(text, SlashCommands) is var (parsed, arguments))
        {
            command = parsed;
            text = arguments;
        }
        return new RiceAiPrompt
        {
            Text = text,
            Attachments = Attachments.ToList(),
            Model = SelectedModel,
            Effort = SelectedEffort,
            PermissionMode = SelectedPermissionMode,
            SlashCommand = command,
            Mentions = AiComposerText.MentionsIn(text, _pickedMentions),
            WhileBusy = IsBusy,
            Queue = queue,
        };
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_textBox is not null)
        {
            _textBox.RemoveHandler(KeyDownEvent, OnTextBoxKeyDown);
            _textBox.RemoveHandler(TextBox.PastingFromClipboardEvent, OnPasting);
            _textBox.PropertyChanged -= OnTextBoxPropertyChanged;
            _textBox.LostFocus -= OnTextBoxLostFocus;
        }
        _scrollViewer?.ScrollChanged -= OnScrollChanged;
        _itemsControl?.LayoutUpdated -= OnItemsLayoutUpdated;
        _suggestionList?.RemoveHandler(TappedEvent, OnSuggestionTapped);
        _latestButton?.Click -= OnLatestClick;

        _textBox = e.NameScope.Find<TextBox>("PART_TextBox");
        _sendButton = e.NameScope.Find<Button>("PART_SendButton");
        _attachButton = e.NameScope.Find<Button>("PART_AttachButton");
        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
        _contextRing = e.NameScope.Find<RiceProgressRing>("PART_ContextRing");
        _suggestionPanel = e.NameScope.Find<Control>("PART_SuggestionPanel");
        _suggestionList = e.NameScope.Find<ListBox>("PART_SuggestionList");
        _itemsControl = e.NameScope.Find<ItemsControl>("PART_ItemsControl");
        _latestButton = e.NameScope.Find<Button>("PART_LatestButton");
        _latestText = e.NameScope.Find<TextBlock>("PART_LatestText");
        _latestButton?.Click += OnLatestClick;

        if (_textBox is not null)
        {
            // Tunnel: the TextBox (AcceptsReturn) would insert a new line on Enter otherwise.
            _textBox.AddHandler(KeyDownEvent, OnTextBoxKeyDown, RoutingStrategies.Tunnel);
            _textBox.AddHandler(TextBox.PastingFromClipboardEvent, OnPasting);
            _textBox.PropertyChanged += OnTextBoxPropertyChanged;
            _textBox.LostFocus += OnTextBoxLostFocus;
        }
        _scrollViewer?.ScrollChanged += OnScrollChanged;
        _itemsControl?.LayoutUpdated += OnItemsLayoutUpdated;
        _reading = null;
        _suggestionList?.AddHandler(TappedEvent, OnSuggestionTapped);
        if (_attachButton is not null)
            ToolTip.SetTip(_attachButton, RiceStrings.AiChatAttach);

        UpdateComposerState();
        UpdateContextRing();
        UpdateEmpty();
        UpdatePlaceholder();
        UpdateLatestButton();
        Dispatcher.UIThread.Post(ScrollToEnd, DispatcherPriority.Background);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Observe(ItemsSource);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Observe(null);
        CloseSuggestions();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var property = change.Property;
        if (property == ItemsSourceProperty)
        {
            if (VisualRoot is not null)
                Observe(ItemsSource);
            UpdateEmpty();
            Dispatcher.UIThread.Post(ScrollToEnd, DispatcherPriority.Background);
        }
        else if (property == TextProperty || property == IsBusyProperty || property == AllowSubmitWhileBusyProperty)
        {
            if (property == TextProperty && !_recalling)
                _history.Reset();
            UpdateComposerState();
        }
        else if (property == PlaceholderTextProperty || property == InlineSuggestionProperty)
        {
            UpdatePlaceholder();
        }
        else if (property == ShowLatestButtonProperty)
        {
            UpdateLatestButton();
        }
        else if (property == ContextUsageProperty || property == ContextUsageTextProperty)
        {
            UpdateContextRing();
        }
        else if (property == ModelsProperty)
        {
            SelectFirst(SelectedModelProperty, Models);
        }
        else if (property == EffortLevelsProperty)
        {
            SelectFirst(SelectedEffortProperty, EffortLevels);
        }
        else if (property == PermissionModesProperty)
        {
            SelectFirst(SelectedPermissionModeProperty, PermissionModes);
        }
        if (property == ModelsProperty || property == EffortLevelsProperty || property == PermissionModesProperty
            || property == AllowAttachmentsProperty || property == ShowMessageActionsProperty)
            UpdatePseudoClasses();
    }

    private void SelectFirst(StyledProperty<RiceAiChoice?> selected, IEnumerable<RiceAiChoice>? choices)
    {
        var current = GetValue(selected);
        if (choices is null || (current is not null && choices.Contains(current)))
            return;
        SetCurrentValue(selected, choices.FirstOrDefault());
    }

    private void UpdatePseudoClasses()
    {
        PseudoClasses.Set(":models", Models?.Any() == true);
        PseudoClasses.Set(":effort", EffortLevels?.Any() == true);
        PseudoClasses.Set(":permissions", PermissionModes?.Any() == true);
        PseudoClasses.Set(":attachments", AllowAttachments);
        PseudoClasses.Set(":actions", ShowMessageActions);
    }

    private bool CanSend => !string.IsNullOrWhiteSpace(Text) || Attachments.Count > 0;

    // The send button stops the answer, unless a prompt can be sent while it is written.
    private bool SendButtonStops => IsBusy && !(AllowSubmitWhileBusy && CanSend);

    private void UpdateComposerState()
    {
        PseudoClasses.Set(":busy", IsBusy);
        PseudoClasses.Set(":stop", SendButtonStops);
        PseudoClasses.Set(":has-attachments", Attachments.Count > 0);
        if (_sendButton is null)
            return;
        _sendButton.IsEnabled = IsBusy || CanSend;
        ToolTip.SetTip(_sendButton, SendButtonStops ? RiceStrings.AiChatStop
            : IsBusy ? RiceStrings.AiChatSendWhileBusy : RiceStrings.AiChatSend);
    }

    // An inline suggestion takes the place of the placeholder; Tab takes it into the box.
    private void UpdatePlaceholder()
    {
        var suggestion = InlineSuggestion is { Length: > 0 } s ? s : null;
        PseudoClasses.Set(":inline-suggestion", suggestion is not null);
        if (_textBox is null)
            return;
        _textBox.PlaceholderText = suggestion ?? PlaceholderText;
        ToolTip.SetTip(_textBox, suggestion is null ? null : RiceStrings.AiChatAcceptSuggestion);
    }

    private void UpdateLatestButton()
    {
        if (_latestButton is null)
            return;
        var scrollable = _scrollViewer is { } sv && sv.Extent.Height > sv.Viewport.Height + BottomTolerance;
        _latestButton.IsVisible = ShowLatestButton && !_stickToBottom && scrollable;
        if (_latestText is not null)
            _latestText.Text = _newContent ? RiceStrings.AiChatNewContent : RiceStrings.AiChatBackToLatest;
        PseudoClasses.Set(":new-content", _newContent && _latestButton.IsVisible);
    }

    private void OnLatestClick(object? sender, RoutedEventArgs e)
    {
        ScrollToEnd();
        _textBox?.Focus();
        e.Handled = true;
    }

    private void UpdateContextRing()
    {
        if (_contextRing is null)
            return;
        var usage = ContextUsage;
        _contextRing.IsVisible = !double.IsNaN(usage);
        if (double.IsNaN(usage))
            return;
        _contextRing.Value = Math.Clamp(usage, 0, 1) * 100;
        ToolTip.SetTip(_contextRing, ContextUsageText
                                     ?? string.Format(CultureInfo.CurrentCulture, RiceStrings.AiChatContextUsage, Math.Clamp(usage, 0, 1)));
    }

    // ----- Conversation -----

    private void Observe(IEnumerable? items)
    {
        _observed?.CollectionChanged -= OnItemsChanged;
        _observed = items as INotifyCollectionChanged;
        _observed?.CollectionChanged += OnItemsChanged;
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateEmpty();
        // A new prompt of the user always scrolls down.
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems?.OfType<RiceAiMessage>().Any(m => m.IsUser) == true)
            _stickToBottom = true;
        if (e.Action == NotifyCollectionChangedAction.Reset)
            _stickToBottom = true;
    }

    private void UpdateEmpty()
    {
        var empty = ItemsSource is null || !ItemsSource.Cast<object>().Any();
        PseudoClasses.Set(":empty", empty);
    }

    // The user's scrolling decides whether the view follows the answer; growth of the content keeps it at the bottom.
    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_scrollViewer is not { } sv)
            return;
        var atBottom = sv.Offset.Y + sv.Viewport.Height >= sv.Extent.Height - BottomTolerance;
        if (e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0)
        {
            if (_stickToBottom && AutoScroll)
                sv.ScrollToEnd();
            else if (e.ExtentDelta.Y > 0 && !_stickToBottom)
                _newContent = true;
        }
        else if (e.OffsetDelta.Y != 0)
        {
            _stickToBottom = atBottom;
            if (atBottom)
                _newContent = false;
            if (!_restoring)
                RememberReading();
        }
        UpdateLatestButton();
    }

    // ----- Reading position -----

    private double TopOf(Control container, Visual items) => container.TranslatePoint(default, items)?.Y ?? 0;

    /// <summary>The first message whose bottom is below the top of the view, and where it is.</summary>
    private void RememberReading()
    {
        _reading = null;
        if (_itemsControl is not { } items || _scrollViewer is not { } sv)
            return;
        var y = sv.Offset.Y;
        int low = 0, high = items.ItemCount - 1, found = -1;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (items.ContainerFromIndex(middle) is not { } container)
                return;
            if (TopOf(container, items) + container.Bounds.Height > y + 4)
            {
                found = middle;
                high = middle - 1;
            }
            else
            {
                low = middle + 1;
            }
        }
        if (found >= 0 && items.ContainerFromIndex(found) is { } top)
            _reading = (top, TopOf(top, items) - y, top.Bounds.Height);
    }

    // After the conversation is laid out again the message read at the top stays there; in a message laid out to a
    // new width, the place in it read at the top stays there.
    private void OnItemsLayoutUpdated(object? sender, EventArgs e)
    {
        if (_itemsControl is not { } items || _scrollViewer is not { } sv)
            return;
        var widthChanged = Math.Abs(items.Bounds.Width - _readingWidth) > 0.5;
        _readingWidth = items.Bounds.Width;
        if (!KeepReadingPosition || _stickToBottom || _reading is not { } r
            || r.Container.GetVisualParent() is null || r.Container.DataContext is null)
            return;

        var top = TopOf(r.Container, items);
        var height = r.Container.Bounds.Height;
        var want = widthChanged && r.Delta < 0 && r.Height > 0 && Math.Abs(height - r.Height) > 0.5
            ? top + -r.Delta / r.Height * height
            : top - r.Delta;
        want = Math.Clamp(want, 0, Math.Max(0, sv.Extent.Height - sv.Viewport.Height));
        if (Math.Abs(want - sv.Offset.Y) > 0.5)
        {
            _restoring = true;
            sv.Offset = new Vector(sv.Offset.X, want);
            _restoring = false;
        }
        _reading = (r.Container, top - want, height);
    }

    // ----- Files and pictures of the messages -----

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (AttachmentAt(e.Source) is not { } hit)
            return;
        RaiseEvent(new RiceAiAttachmentEventArgs(AttachmentClickedEvent, hit.Attachment, hit.Message, hit.Chip));
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (AttachmentAt(e.Source) is not { } hit)
            return;
        var args = new RiceAiAttachmentEventArgs(AttachmentContextRequestedEvent, hit.Attachment, hit.Message, hit.Chip);
        RaiseEvent(args);
        e.Handled = args.Handled;
    }

    // The chip of an attachment under the pointer, and its message (null in the prompt box); a button in it (remove) is not.
    private (RiceAiAttachment Attachment, RiceAiMessage? Message, Control Chip)? AttachmentAt(object? source)
    {
        for (var visual = source as Visual; visual is not null && visual != this; visual = visual.GetVisualParent())
        {
            if (visual is Button)
                return null;
            if (visual is Control { DataContext: RiceAiAttachment attachment } chip && chip.Classes.Contains("ai-chip"))
            {
                var message = chip.GetVisualAncestors().TakeWhile(v => v != this).OfType<Control>()
                    .Select(c => c.DataContext).OfType<RiceAiMessage>().FirstOrDefault();
                return (attachment, message, chip);
            }
        }
        return null;
    }

    // ----- Buttons of the templates (message actions, chips, suggestions, permission options) -----

    private async void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button button)
            return;

        if (button == _sendButton)
        {
            if (SendButtonStops)
                Stop();
            else
                Submit();
            e.Handled = true;
            return;
        }
        if (button == _attachButton)
        {
            e.Handled = true;
            await AttachAsync();
            return;
        }

        if (button.DataContext is RiceAiPermissionOption option && button.Classes.Contains("ai-permission-option"))
        {
            button.GetVisualAncestors().OfType<Control>()
                .Select(c => c.DataContext).OfType<RiceAiPermissionPart>().FirstOrDefault()?.Choose(option);
            e.Handled = true;
            return;
        }

        switch (button.Tag as string)
        {
            case "message-action" when button.DataContext is RiceAiMessageAction action:
                if (button.GetVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<RiceAiMessage>()
                        .FirstOrDefault() is not { } owner)
                    break;
                if (action.Command is { } command)
                {
                    if (!command.CanExecute(owner))
                        break;
                    command.Execute(owner);
                }
                RaiseEvent(new RiceAiMessageActionEventArgs(MessageActionInvokedEvent, owner, action));
                break;
            case "suggestion" when button.DataContext is string suggestion:
                SetCurrentValue(TextProperty, suggestion);
                Submit();
                break;
            case "remove-attachment" when button.DataContext is RiceAiAttachment attachment:
                Attachments.Remove(attachment);
                break;
            case "copy" when button.DataContext is RiceAiMessage message:
                await CopyAsync(button, message.Text);
                break;
            case "regenerate" when button.DataContext is RiceAiMessage message:
                if (!IsBusy)
                    RaiseEvent(new RiceAiMessageEventArgs(RegenerateRequestedEvent, message));
                break;
            case "edit" when button.DataContext is RiceAiMessage message:
                if (!IsBusy)
                {
                    message.EditText = message.Text;
                    message.IsEditing = true;
                }
                break;
            case "edit-cancel" when button.DataContext is RiceAiMessage message:
                message.IsEditing = false;
                break;
            case "edit-save" when button.DataContext is RiceAiMessage message:
                var text = message.EditText?.Trim();
                if (string.IsNullOrEmpty(text) || IsBusy)
                    break;
                message.IsEditing = false;
                _stickToBottom = true;
                RaiseEvent(new RiceAiEditEventArgs(EditRequestedEvent, message, text));
                break;
            case "good" when button.DataContext is RiceAiMessage message:
                SetFeedback(message, RiceAiFeedback.Good);
                break;
            case "bad" when button.DataContext is RiceAiMessage message:
                SetFeedback(message, RiceAiFeedback.Bad);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void SetFeedback(RiceAiMessage message, RiceAiFeedback feedback)
    {
        message.Feedback = message.Feedback == feedback ? RiceAiFeedback.None : feedback;
        RaiseEvent(new RiceAiMessageEventArgs(FeedbackChangedEvent, message));
    }

    private async Task CopyAsync(Button button, string text)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            return;
        await clipboard.SetTextAsync(text);
        // A check mark for a moment.
        button.Classes.Add("copied");
        ToolTip.SetTip(button, RiceStrings.AiChatCopied);
        DispatcherTimer.RunOnce(() =>
        {
            button.Classes.Remove("copied");
            ToolTip.SetTip(button, RiceStrings.AiChatCopy);
        }, TimeSpan.FromSeconds(1.5));
    }

    // ----- Attachments -----

    private async Task AttachAsync()
    {
        var args = new RoutedEventArgs(AttachRequestedEvent);
        RaiseEvent(args);
        if (args.Handled || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, Title = RiceStrings.AiChatAttach });
        await AddFilesAsync(files);
        _textBox?.Focus();
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File) && (AllowAttachments || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        var asPaths = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if ((!AllowAttachments && !asPaths) || e.DataTransfer.TryGetFiles() is not { Length: > 0 } files)
            return;
        e.Handled = true;
        await TakeFilesAsync(files, e.KeyModifiers, pasted: false);
    }

    // FilesReceived first; unhandled, Shift puts the paths in the prompt, else the files become attachments.
    private async Task TakeFilesAsync(IReadOnlyList<IStorageItem> files, KeyModifiers modifiers, bool pasted)
    {
        var args = new RiceAiFilesEventArgs(FilesReceivedEvent, files, modifiers, pasted);
        RaiseEvent(args);
        if (!args.Handled)
        {
            if (modifiers.HasFlag(KeyModifiers.Shift))
                InsertPaths(files.Select(f => f.TryGetLocalPath()).OfType<string>());
            else if (AllowAttachments)
                await AddFilesAsync(files);
        }
        _textBox?.Focus();
    }

    // Pictures and files on the clipboard become attachments; text is pasted as usual.
    private async void OnPasting(object? sender, RoutedEventArgs e)
    {
        if (!AllowAttachments || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard || _textBox is not { } textBox)
            return;
        e.Handled = true;
        var formats = await clipboard.GetDataFormatsAsync();
        if (formats.Contains(DataFormat.File) && await clipboard.TryGetFilesAsync() is { Length: > 0 } files)
        {
            await TakeFilesAsync(files, KeyModifiers.None, pasted: true);
        }
        else if (formats.Contains(DataFormat.Bitmap) && !formats.Contains(DataFormat.Text)
                 && await clipboard.TryGetBitmapAsync() is { } bitmap)
        {
            Attachments.Add(new RiceAiAttachment
            {
                Name = $"image-{DateTime.Now:HHmmss}.png",
                MimeType = "image/png",
                Bitmap = bitmap,
                Thumbnail = bitmap,
            });
        }
        else if (await clipboard.TryGetTextAsync() is { Length: > 0 } text)
        {
            textBox.SelectedText = text;
        }
    }

    // ----- Prompt box keys, "/" and "@" suggestions -----

    private void OnTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (_suggestionPanel?.IsVisible == true && _suggestionList is { ItemCount: > 0 } list)
        {
            switch (e.Key)
            {
                case Key.Down:
                    list.SelectedIndex = (list.SelectedIndex + 1) % list.ItemCount;
                    list.ScrollIntoView(list.SelectedIndex);
                    e.Handled = true;
                    return;
                case Key.Up:
                    list.SelectedIndex = (list.SelectedIndex - 1 + list.ItemCount) % list.ItemCount;
                    list.ScrollIntoView(list.SelectedIndex);
                    e.Handled = true;
                    return;
                case Key.Enter or Key.Tab when !e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                    AcceptSuggestion();
                    e.Handled = true;
                    return;
                case Key.Escape:
                    CloseSuggestions();
                    e.Handled = true;
                    return;
            }
        }

        if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.None && string.IsNullOrEmpty(_textBox?.Text)
            && InlineSuggestion is { Length: > 0 } suggestion && _textBox is { } box)
        {
            SetCurrentValue(TextProperty, suggestion);
            box.CaretIndex = suggestion.Length;
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            // Ctrl+Enter: after the running answer; Enter: now (the application may steer the answer with it).
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
                SubmitQueued();
            else
                Submit();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Shift && ContinueLists && _textBox is { } listBox
                 && listBox.SelectionStart == listBox.SelectionEnd
                 && AiComposerText.ContinueList(listBox.Text ?? "", listBox.CaretIndex) is { } next)
        {
            var text = listBox.Text ?? "";
            SetCurrentValue(TextProperty, text[..next.Start] + next.Text + text[next.End..]);
            PlaceCaret(next.Start + next.Text.Length);
            e.Handled = true;
        }
        else if (e.Key is Key.Up or Key.Down && e.KeyModifiers == KeyModifiers.None && StepHistory(e.Key == Key.Up))
        {
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && IsBusy)
        {
            Stop();
            e.Handled = true;
        }
    }

    // ↑ / ↓ through what was sent; false: the key moves the caret.
    private bool StepHistory(bool older)
    {
        if (!AllowPromptHistory || _textBox is not { } box || box.SelectionStart != box.SelectionEnd)
            return false;
        var next = _history.Step(older, box.Text ?? "", box.SelectionStart, box.SelectionEnd, SentPrompts);
        if (next is null)
            return false;
        _recalling = true;
        try
        {
            SetCurrentValue(TextProperty, next);
        }
        finally
        {
            _recalling = false;
        }
        PlaceCaret(next.Length);
        return true;
    }

    private IEnumerable<string> SentPrompts() => PromptHistory
        ?? ItemsSource?.OfType<RiceAiMessage>().Where(m => m.IsUser).Select(m => m.Text).Reverse()
        ?? [];

    private void OnTextBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty || e.Property == TextBox.CaretIndexProperty)
            UpdateSuggestions();
    }

    private void OnTextBoxLostFocus(object? sender, FocusChangedEventArgs e)
    {
        _trigger = null;
        CloseSuggestions();
    }

    private void UpdateSuggestions()
    {
        if (_textBox is not { } textBox)
            return;
        var trigger = AiComposerText.FindTrigger(textBox.Text, textBox.CaretIndex);
        if (trigger == _trigger)
            return;
        _trigger = trigger;

        _mentionSearch?.Cancel();
        _mentionSearch = null;
        switch (trigger)
        {
            case { Char: '/' } slash when SlashCommands is { } commands:
                ShowSuggestions(AiComposerText.FilterCommands(commands, slash.Query)
                    .Select(m => new AiSuggestionItem(m.Command, "/" + m.Command.Name, m.Command.ArgumentHint,
                        m.Command.Description, m.Command.Icon, m.Positions.Select(p => p + 1).ToArray()))
                    .ToList());
                break;
            case { Char: '@' } mention when MentionProvider is { } provider:
                _ = SearchMentionsAsync(provider, mention.Query);
                break;
            default:
                CloseSuggestions();
                break;
        }
    }

    private async Task SearchMentionsAsync(Func<string, CancellationToken, Task<IEnumerable<RiceAiMention>>> provider, string query)
    {
        var search = new CancellationTokenSource();
        _mentionSearch = search;
        try
        {
            await Task.Delay(MentionDelay, search.Token);
            var mentions = await provider(query, search.Token);
            if (search.IsCancellationRequested)
                return;
            ShowSuggestions(mentions.Take(50)
                .Select(m => new AiSuggestionItem(m, m.Title ?? m.InsertText, null, m.Description, m.Icon, []))
                .ToList());
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ShowSuggestions(List<AiSuggestionItem> items)
    {
        if (_suggestionPanel is null || _suggestionList is null || items.Count == 0)
        {
            CloseSuggestions();
            return;
        }
        _suggestionList.ItemsSource = items;
        _suggestionList.SelectedIndex = 0;
        _suggestionPanel.IsVisible = true;
    }

    private void CloseSuggestions()
    {
        _mentionSearch?.Cancel();
        _mentionSearch = null;
        if (_suggestionPanel is not null)
            _suggestionPanel.IsVisible = false;
    }

    private void OnSuggestionTapped(object? sender, TappedEventArgs e)
    {
        AcceptSuggestion();
        _textBox?.Focus();
    }

    private void AcceptSuggestion()
    {
        if (_textBox is not { } textBox || _trigger is not { } trigger
            || _suggestionList?.SelectedItem is not AiSuggestionItem item)
        {
            CloseSuggestions();
            return;
        }
        var value = item.Source switch
        {
            RiceAiSlashCommand command => command.Name,
            RiceAiMention mention => mention.InsertText,
            _ => item.Title,
        };
        if (item.Source is RiceAiMention picked)
            _pickedMentions.Add(picked);

        var (text, caret) = AiComposerText.Apply(textBox.Text ?? "", trigger, value);
        CloseSuggestions();
        // A command without arguments is sent at once, like in the desktop AI apps.
        var sendNow = item.Source is RiceAiSlashCommand { ArgumentHint: null or "" } && text.Trim() == "/" + value;
        _trigger = null;
        SetCurrentValue(TextProperty, text);
        textBox.CaretIndex = caret;
        if (sendNow)
            Submit();
    }
}

/// <summary>An entry of the "/" or "@" suggestion list.</summary>
internal sealed record AiSuggestionItem(object Source, string Title, string? Hint, string? Description, object? Icon,
    IReadOnlyList<int> Highlights);

public class RiceAiPromptEventArgs(RoutedEvent routedEvent, RiceAiPrompt prompt) : RoutedEventArgs(routedEvent)
{
    public RiceAiPrompt Prompt { get; } = prompt;
}

public class RiceAiMessageActionEventArgs(RoutedEvent routedEvent, RiceAiMessage message, RiceAiMessageAction action)
    : RoutedEventArgs(routedEvent)
{
    public RiceAiMessage Message { get; } = message;

    public RiceAiMessageAction Action { get; } = action;
}

/// <summary>The <see cref="RiceAiChat.MessageActions"/> a message gets (for the buttons under it).</summary>
internal sealed class AiMessageActionsConverter : global::Avalonia.Data.Converters.IMultiValueConverter
{
    public static readonly AiMessageActionsConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [IEnumerable<RiceAiMessageAction> actions, RiceAiMessage message]
            ? actions.Where(a => a.IsFor(message)).ToList()
            : null;
}

/// <summary>Files dropped on a <see cref="RiceAiChat"/> or pasted into it (<see cref="RiceAiChat.FilesReceived"/>).</summary>
public class RiceAiFilesEventArgs(RoutedEvent routedEvent, IReadOnlyList<IStorageItem> files, KeyModifiers keyModifiers, bool isPasted)
    : RoutedEventArgs(routedEvent)
{
    /// <summary>The files and folders.</summary>
    public IReadOnlyList<IStorageItem> Files { get; } = files;

    /// <summary>The keys held at the drop (Shift: as paths).</summary>
    public KeyModifiers KeyModifiers { get; } = keyModifiers;

    /// <summary>Pasted from the clipboard, not dropped.</summary>
    public bool IsPasted { get; } = isPasted;
}

/// <summary>A file or picture of a message or of the prompt box (<see cref="RiceAiChat.AttachmentClicked"/>).</summary>
public class RiceAiAttachmentEventArgs(RoutedEvent routedEvent, RiceAiAttachment attachment, RiceAiMessage? message, Control target)
    : RoutedEventArgs(routedEvent)
{
    public RiceAiAttachment Attachment { get; } = attachment;

    /// <summary>The sent message of the attachment; null in the prompt box.</summary>
    public RiceAiMessage? Message { get; } = message;

    /// <summary>The chip on screen, e.g. to open a context menu at it.</summary>
    public Control Target { get; } = target;
}

public class RiceAiMessageEventArgs(RoutedEvent routedEvent, RiceAiMessage message) : RoutedEventArgs(routedEvent)
{
    public RiceAiMessage Message { get; } = message;
}

public class RiceAiEditEventArgs(RoutedEvent routedEvent, RiceAiMessage message, string newText) : RoutedEventArgs(routedEvent)
{
    /// <summary>The edited user message (its text is not changed by the control).</summary>
    public RiceAiMessage Message { get; } = message;

    public string NewText { get; } = newText;
}
