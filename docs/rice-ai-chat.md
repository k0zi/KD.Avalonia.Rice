# RiceAiChat

Chat with an AI assistant, in the style of the desktop apps of the AI services: the conversation with streamed Markdown
answers, thinking, tool calls and permission questions, and a prompt box with attachments, slash commands, `@` mentions
and selectors for the **model**, the **effort** and the **permission mode**.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/ai-chat-dark.png" />
  <img src="images/ai-chat.png" alt="RiceAiChat with a tool call, a diff and a permission question" width="800" />
</picture>

The control is only the user interface and works with any AI service: the application gets the prompt
(`PromptSubmitted` or `SubmitCommand`), calls its model and streams the answer into a `RiceAiMessage`. No AI SDK is
referenced by the library.

```xml
xmlns:ai="clr-namespace:KD.Avalonia.Rice.Controls.AiChat;assembly=KD.Avalonia.Rice"

<ai:RiceAiChat Name="Chat" ItemsSource="{Binding Messages}" IsBusy="{Binding IsAnswering}"
               Models="{Binding Models}" SelectedModel="{Binding Model}"
               EffortLevels="{Binding Efforts}" PermissionModes="{Binding PermissionModes}"
               PromptSubmitted="OnPromptSubmitted" StopRequested="OnStopRequested" />
```

## Answering a prompt

```csharp
private readonly ObservableCollection<RiceAiMessage> _messages = [];
private CancellationTokenSource? _answering;

private async void OnPromptSubmitted(object? sender, RiceAiPromptEventArgs e)
{
    _messages.Add(RiceAiMessage.FromPrompt(e.Prompt));            // the user's message (text + attachments)
    var answer = RiceAiMessage.StartAssistant(e.Prompt.Model?.Name);  // "…" until the first token
    _messages.Add(answer);

    _answering = new CancellationTokenSource();
    Chat.IsBusy = true;                                           // the send button becomes a stop button
    try
    {
        await foreach (var ev in _client.StreamAsync(e.Prompt.Text, e.Prompt.Model?.Id, _answering.Token))
        {
            switch (ev)
            {
                case ThinkingDelta t: answer.AppendThinking(t.Text); break;
                case TextDelta t: answer.AppendText(t.Text); break;
            }
        }
        answer.Complete(new RiceAiUsage(inputTokens, outputTokens, cost));
    }
    catch (OperationCanceledException)
    {
        answer.Cancel();                                          // "Stopped"
    }
    catch (Exception ex)
    {
        answer.Fail(ex.Message);                                  // error box with a retry button
    }
    finally
    {
        Chat.IsBusy = false;
    }
}

private void OnStopRequested(object? sender, RoutedEventArgs e) => _answering?.Cancel();
```

The streaming methods of `RiceAiMessage` can be called from any thread; they move to the UI thread themselves. Text
updates are drawn at most every 50 ms, so long answers stay smooth.

| Method | Effect |
|--------|--------|
| `AppendText(delta)` | Adds Markdown to the last text part (a new one after a tool call); ends the thinking. |
| `AppendThinking(delta)` / `EndThinking()` | "Thinking…" with a spinner, then "Thought for 8 s"; a click opens the text. |
| `AddToolCall(name, title, input, icon)` | A running tool card; `Complete(output)`, `SetDiff(path, old, new)` on the returned part. |
| `RequestPermissionAsync(title, description, options, toolCall, token)` | A question with "Allow once / Always allow / Deny"; waits for the click. |
| `Complete(usage)`, `Cancel()`, `Fail(error)` | Ends the answer; shows the message actions, "Stopped" or the error with "Retry". |

### Tool calls and permission questions

```csharp
var edit = answer.AddToolCall("edit_file", "Edit src/App.cs", input: json, icon: MaterialIconKind.FileEditOutline);
edit.SetDiff("src/App.cs", oldText, newText);        // a RiceDiffView on the card
edit.IsExpanded = true;

var choice = await answer.RequestPermissionAsync("Edit src/App.cs?", "Replace lines 12-17", toolCall: edit,
    cancellationToken: token);
if (choice.IsAllow)
{
    await ApplyEditAsync();
    edit.Complete("Edited 1 line.");
}                                                    // "Deny" marks the tool call denied by itself
```

`choice.Kind` is `AllowOnce`, `AllowAlways` (remember it) or `Deny`; own buttons can be passed as `options`
(`RiceAiPermissionOption`). Stopping the answer (`Cancel()` or the token) drops open questions.

### Folding the work of an answer

When an answer has ended, `CollapseSteps(duration)` folds everything before its final text (tool calls, thinking, the
text between them) into one line, like the desktop AI apps: "✓ Worked for 12 s · 3 tools", a click opens the steps
with their own cards. It returns the `RiceAiStepsPart` (null when there was no work to fold); its `Title` replaces the
made header, `IsExpanded` opens it, `HasProblem` (a failed or denied tool call) shows a red mark. A
`RiceAiStepsPart` can also be filled by the application. `RiceAiMessage.AllParts()` lists the parts with the folded ones
in their place; copy, find (`Highlight` opens the steps of the current place) and ending the answer reach them too.

```csharp
answer.Complete(usage);
answer.CollapseSteps(stopwatch.Elapsed);
```

## The prompt (`RiceAiPrompt`)

| Property | Description |
|----------|-------------|
| `Text` | The prompt, trimmed; with a slash command the text after the command name. |
| `Attachments` | `RiceAiAttachment`s: `Name`, `Path` (local file), `MimeType`, `Size`, `Thumbnail`, `Bitmap` (pasted picture). |
| `Model`, `Effort`, `PermissionMode` | The `RiceAiChoice`s selected at that moment (`Id`, `Name`, `Description`, `Icon`). |
| `SlashCommand` | The `RiceAiSlashCommand` when the prompt started with one of `SlashCommands`. |
| `Mentions` | The `RiceAiMention`s picked after "@" that are still in the text (with their `Tag`). |
| `WhileBusy` | Sent while an answer was being written (`AllowSubmitWhileBusy`). |
| `Queue` | Sent with Ctrl+Enter (`SubmitQueued()`): to wait for the running answer, while Enter may steer it. |

The control clears the prompt and the attachments after submit. While `IsBusy` nothing is sent, unless
`AllowSubmitWhileBusy` is set.

### Sending while an answer is written

With `AllowSubmitWhileBusy="True"` Enter and the send button send while `IsBusy` too, with `Prompt.WhileBusy`: queue the
prompt for after the answer, or steer the answer with it. The send button stops the answer only while the prompt box is
empty (its tooltip says which); Esc always stops. A queued user message shows dimmed with "Queued" over it
(`RiceAiMessage.IsQueued`, `RiceStrings.AiChatQueued`); clear it when its turn comes.

Ctrl+Enter sends with `Prompt.Queue` too, so the two can mean two things, as in coding agents: Enter steers the running
answer with the prompt, Ctrl+Enter waits for its end. Without a running answer both just send.

```csharp
chat.PromptSubmitted += (_, e) =>
{
    var message = RiceAiMessage.FromPrompt(e.Prompt);
    message.IsQueued = e.Prompt.WhileBusy;
    Messages.Add(message);
    if (!e.Prompt.WhileBusy)
        _ = AnswerAsync(e.Prompt);
    else
        _queue.Enqueue((message, e.Prompt));   // AnswerAsync takes the next one at its end: message.IsQueued = false
};
```

### Keys of the prompt box

| Key | Effect |
|-----|--------|
| Enter / Ctrl+Enter | Send / send to wait for the running answer (`Prompt.Queue`). |
| Shift+Enter | A new line; on a list item ("- ", "* ", "1. ", "2) ") the next item's marker, on an empty item the list ends (`ContinueLists`). |
| ↑ / ↓ | Through what was sent, the newest first, then back to the draft, as in a terminal (`AllowPromptHistory`). A draft is left only with the caret at its start, a recalled prompt of more lines only from its first (↑) or last (↓) line. |
| Esc | Stops the running answer. |
| Tab | Takes the inline suggestion. |

`PromptHistory` gives what ↑ steps through, the newest first, e.g. the prompts of every conversation; null takes the user
messages of `ItemsSource`. `InsertText(text)` puts text at the caret in place of the selection, `InsertPaths(paths)`
puts paths there (quoted when they have spaces, spaced from the words around), `CaretIndex` is the caret.

### Inline suggestion

`InlineSuggestion` is a likely next prompt (e.g. a follow-up question the model offered): the empty prompt box shows it
instead of the placeholder, and Tab takes it into the box to send or change. Null brings the placeholder back.

## Selectors

```csharp
Chat.Models =
[
    new RiceAiChoice("large", "Large", "Most capable, for complex work") { Icon = MaterialIconKind.Creation },
    new RiceAiChoice("fast", "Fast", "Quick everyday answers"),
];
Chat.EffortLevels = [new("low", "Low effort"), new("medium", "Medium effort"), new("high", "High effort")];
Chat.PermissionModes = [new("ask", "Ask before edits"), new("accept", "Accept edits"), new("plan", "Plan mode")];
```

A selector is shown only when its list has items; the first item is selected when nothing is. The open list shows
the description under each name. `ComposerToolbarContent` adds own controls to the toolbar (e.g. a "web search"
toggle button).

`ContextUsage` (0–1) shows a small ring of the used context window next to the send button; `ContextUsageText` is its
tooltip (e.g. `"92k / 200k tokens"`). NaN, the default, hides it.

## Slash commands and mentions

```csharp
Chat.SlashCommands =
[
    new RiceAiSlashCommand("clear", "Start a new conversation"),
    new RiceAiSlashCommand("model", "Switch the model") { ArgumentHint = "<name>" },
];
Chat.MentionProvider = async (query, token) =>
    (await _project.FindFilesAsync(query, token)).Select(f => new RiceAiMention
    {
        InsertText = f.RelativePath, Title = f.Name, Description = f.Folder, Tag = f,
    });
```

- "/" as the first character lists the commands (fuzzy search, like the command palette); "@" at the start of a word
  asks `MentionProvider` after a short pause in typing (the token is canceled when the text changes).
- Up / Down choose, Enter or Tab insert, Esc closes the list; a click inserts too.
- A command without `ArgumentHint` is sent at once; one with arguments stays in the box to type them.

## Attachments

The paperclip button opens the file picker (multiple files); files can also be dropped on the control, and pasting a
picture or files from the clipboard attaches them (text is pasted as usual). Pictures get a thumbnail on their chip.
`AllowAttachments="False"` turns all of it off; handle `AttachRequested` and set `e.Handled = true` to attach in an own
way (`AddFilesAsync` or `Attachments.Add(...)`).

Files dropped with Shift held are not attached: their paths go in the prompt at the caret (`InsertPaths`), also with
`AllowAttachments="False"`. Before dropped or pasted files are taken, `FilesReceived` is raised (`e.Files`,
`e.KeyModifiers`, `e.IsPasted`): set `e.Handled = true` to take them in an own way, e.g. a text file as an attachment
with its content in `Tag`.

The chips of the files and pictures of sent messages, and of the prompt box, raise `AttachmentClicked` (`e.Attachment`,
`e.Message`, null in the prompt box, and `e.Target`, the chip), e.g. to open a picture large; a right click raises
`AttachmentContextRequested`: open an own menu at `e.Target` and set `e.Handled`. The remove button of a chip is not a
click on it. A hand cursor on them is a style: `RiceAiChat Border.ai-chip { Cursor: Hand }`.

```csharp
chat.FilesReceived += (_, e) =>
{
    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        return;                                   // paths, as the control does
    e.Handled = true;
    foreach (var file in e.Files.OfType<IStorageFile>())
        chat.Attachments.Add(MakeCard(file));    // the application's own attachment
};
chat.AttachmentClicked += (_, e) => OpenPicture(e.Attachment);
```

## Message actions

Under finished answers: copy, regenerate, 👍 / 👎 (`RiceAiMessage.Feedback`) and an info icon with the model, tokens
and cost (`Model`, `Usage`). Under the user's messages: copy and edit. The application decides what happens:

| Event | When |
|-------|------|
| `RegenerateRequested` (`e.Message`) | Regenerate button of an answer, or Retry of a failed one. |
| `EditRequested` (`e.Message`, `e.NewText`) | A user message was edited in place and sent again (usually: drop it and the answers after it, then answer the new text). |
| `FeedbackChanged` (`e.Message`) | 👍 / 👎 clicked (clicking it again clears it). |

`ShowMessageActions="False"` hides the buttons.

`MessageActions` adds buttons of the application after these, e.g. "Back to here" (rewind the conversation to a
message) or "Branch" (a new conversation from it). A `RiceAiMessageAction` has a `Title` (the tooltip), an `Icon`, a
`Command` (executed with the message; a false `CanExecute` ignores the click), the `Role` of the messages that get it
(null: both) and `AppliesTo`, a test per message asked when the message is shown. `MessageActionInvoked` (`e.Message`,
`e.Action`) is raised after the command.

```csharp
chat.MessageActions =
[
    new RiceAiMessageAction("Back to here", MaterialIconKind.Undo, RewindCommand) { Role = RiceAiRole.User },
    new RiceAiMessageAction("Branch from here", MaterialIconKind.SourceBranch, BranchCommand) { AppliesTo = m => m.IsFinished },
];
```

## Following the answer, back to latest and find

The view follows the growing answer while it is at the bottom (`AutoScroll`). Scrolled up, a "Back to latest" button
floats over the bottom of the conversation (`ShowLatestButton`, default true); when more comes meanwhile it says "New
content" in the accent color and the place being read stays. A click scrolls to the end and follows again.

When the conversation is laid out again, e.g. the window gets narrower and the answers wrap to more lines, or steps open
above, the message read at the top of the view stays at the top, and in a message that wraps anew the same part of it
(`KeepReadingPosition`, default true). At the bottom the view stays at the bottom.

For a find bar: `RiceAiMessage.Highlight(text, current)` marks every place of the text (case ignored) in the Markdown of
an answer, the `current` one (0 based, over its text parts in order) stronger, like `MarkdownView.HighlightText`;
`Highlight(null)` clears it. `ScrollIntoView(message)` brings the message into view (and stops following the answer).
Each `RiceAiTextPart` has `HighlightText`, `CurrentHighlight` and `HighlightCount` of its own.

```csharp
foreach (var message in Messages)
    message.Highlight(query, message == match.Message ? match.Index : -1);
chat.ScrollIntoView(match.Message);
```

## Empty conversation

`WelcomeIcon`, `WelcomeTitle` (default "How can I help?") and `WelcomeDescription` are shown while `ItemsSource` is
empty, with the `Suggestions` as buttons; a click sends the suggestion.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/ai-chat-commands-dark.png" />
  <img src="images/ai-chat-commands.png" alt="The slash command list over the prompt box" width="800" />
</picture>

## Properties

| Property | Default | Description |
|----------|---------|-------------|
| `ItemsSource` | `null` | The conversation, `RiceAiMessage`s (use an `ObservableCollection`). |
| `Text` | `null` | The prompt being typed (two-way). |
| `PlaceholderText` | `RiceStrings.AiChatPlaceholder` | Watermark of the prompt box. |
| `IsBusy` | `false` | An answer is running: stop button, Esc stops, nothing is sent. |
| `Attachments` | empty | Attachments of the next prompt (read-only collection). |
| `Models`, `SelectedModel` | `null` | Model selector (two-way selection). |
| `EffortLevels`, `SelectedEffort` | `null` | Effort / reasoning selector. |
| `PermissionModes`, `SelectedPermissionMode` | `null` | Permission mode selector, left in the toolbar. |
| `ContextUsage`, `ContextUsageText` | NaN, `null` | Context ring and its tooltip. |
| `SlashCommands` | `null` | Commands after "/". |
| `MentionProvider` | `null` | Suggestions after "@". |
| `Suggestions` | `null` | Prompt starters of the empty conversation. |
| `WelcomeIcon`, `WelcomeTitle`, `WelcomeDescription` | –, "How can I help?", – | Empty conversation. |
| `AllowAttachments` | `true` | Attach button, drop and paste of files and pictures. |
| `ShowMessageActions` | `true` | Copy, regenerate, edit, rating buttons. |
| `ComposerToolbarContent` | `null` | Extra content in the toolbar of the prompt box. |
| `ContentMaxWidth` | `800` | Width of the centered column. |
| `SubmitCommand`, `StopCommand` | `null` | Executed with the `RiceAiPrompt` / on stop; `CanExecute` false keeps the prompt. |
| `AutoScroll` | `true` | Follows the growing answer while the view is at the bottom. |
| `AllowSubmitWhileBusy` | `false` | Prompts are sent while an answer runs too (`RiceAiPrompt.WhileBusy`). |
| `MessageActions` | `null` | Buttons of the application under the messages (`RiceAiMessageAction`). |
| `InlineSuggestion` | `null` | A next prompt shown in the empty box; Tab takes it. |
| `ShowLatestButton` | `true` | "Back to latest" / "New content" while the conversation is scrolled up. |
| `PromptHistory` | `null` | What ↑ / ↓ step through, the newest first; null: the user messages. |
| `AllowPromptHistory` | `true` | ↑ / ↓ in the prompt box recall what was sent. |
| `ContinueLists` | `true` | Shift+Enter on a list item starts the next item. |
| `KeepReadingPosition` | `true` | The message read at the top stays there when the conversation is laid out again. |

Methods: `Submit()`, `SubmitQueued()`, `Stop()`, `FocusInput()`, `ScrollToEnd()`, `ScrollIntoView(message)`,
`AddFilesAsync(files)`, `InsertText(text)`, `InsertPaths(paths)`.

Events besides the ones above: `PromptSubmitted`, `StopRequested`, `AttachRequested`, `FilesReceived`,
`AttachmentClicked`, `AttachmentContextRequested`.

## Message model

| `RiceAiMessage` | Description |
|-----------------|-------------|
| `Role` | `User` (right, in a bubble), `Assistant` (full width, Markdown), `System` (a centered note, e.g. "Model changed"). |
| `Parts` | `RiceAiTextPart`, `RiceAiThinkingPart`, `RiceAiToolCallPart`, `RiceAiPermissionPart`, `RiceAiStepsPart` (folded steps), or own types. |
| `Status` | `Pending` ("…"), `Streaming`, `Complete`, `Cancelled`, `Error` (`ErrorText`). |
| `Model`, `Usage`, `Feedback`, `Timestamp`, `Attachments` | Shown in the info tooltip, the rating buttons and the chips. |
| `IsQueued` | A user message waiting for the running answer: dimmed, "Queued" over it. |
| `Highlight(text, current)` | Marks the places of a find in the Markdown of the answer. |
| `CollapseSteps(duration, title)` | Folds the work before the final text into a `RiceAiStepsPart`. |
| `AllParts()` | The parts, with the parts of folded steps in their place. |

Own part types are shown with a data template in the control's `DataTemplates`:

```xml
<ai:RiceAiChat.DataTemplates>
  <DataTemplate DataType="local:WebSearchPart">
    <local:SearchResultsView />
  </DataTemplate>
</ai:RiceAiChat.DataTemplates>
```

## Styling

Pseudo classes: `:busy`, `:empty`, `:models`, `:effort`, `:permissions`, `:attachments`, `:actions`,
`:has-attachments`. Template parts: `PART_ScrollViewer`, `PART_ItemsControl`, `PART_EmptyState`, `PART_Composer`,
`PART_TextBox`, `PART_AttachButton`, `PART_SendButton`, `PART_ContextRing`, `PART_ModelSelector`, `PART_EffortSelector`,
`PART_PermissionSelector`, `PART_SuggestionPanel`, `PART_SuggestionList`. Item templates: `RiceAiMessageTemplate`,
`RiceAiAttachmentTemplate`, `RiceAiChoiceTemplate`. Answers use `MarkdownView` with the `MarkdownViewInlineTheme`
(no scroll viewer of its own) and diffs a `RiceDiffView` in inline mode.
Texts: the `RiceStrings.AiChat*` properties.
