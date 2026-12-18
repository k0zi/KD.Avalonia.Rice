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

## The prompt (`RiceAiPrompt`)

| Property | Description |
|----------|-------------|
| `Text` | The prompt, trimmed; with a slash command the text after the command name. |
| `Attachments` | `RiceAiAttachment`s: `Name`, `Path` (local file), `MimeType`, `Size`, `Thumbnail`, `Bitmap` (pasted picture). |
| `Model`, `Effort`, `PermissionMode` | The `RiceAiChoice`s selected at that moment (`Id`, `Name`, `Description`, `Icon`). |
| `SlashCommand` | The `RiceAiSlashCommand` when the prompt started with one of `SlashCommands`. |
| `Mentions` | The `RiceAiMention`s picked after "@" that are still in the text (with their `Tag`). |

The control clears the prompt and the attachments after submit. While `IsBusy` nothing is sent.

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

## Message actions

Under finished answers: copy, regenerate, 👍 / 👎 (`RiceAiMessage.Feedback`) and an info icon with the model, tokens
and cost (`Model`, `Usage`). Under the user's messages: copy and edit. The application decides what happens:

| Event | When |
|-------|------|
| `RegenerateRequested` (`e.Message`) | Regenerate button of an answer, or Retry of a failed one. |
| `EditRequested` (`e.Message`, `e.NewText`) | A user message was edited in place and sent again (usually: drop it and the answers after it, then answer the new text). |
| `FeedbackChanged` (`e.Message`) | 👍 / 👎 clicked (clicking it again clears it). |

`ShowMessageActions="False"` hides the buttons.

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

Methods: `Submit()`, `Stop()`, `FocusInput()`, `ScrollToEnd()`, `AddFilesAsync(files)`.

## Message model

| `RiceAiMessage` | Description |
|-----------------|-------------|
| `Role` | `User` (right, in a bubble), `Assistant` (full width, Markdown), `System` (a centered note, e.g. "Model changed"). |
| `Parts` | `RiceAiTextPart`, `RiceAiThinkingPart`, `RiceAiToolCallPart`, `RiceAiPermissionPart`, or own types. |
| `Status` | `Pending` ("…"), `Streaming`, `Complete`, `Cancelled`, `Error` (`ErrorText`). |
| `Model`, `Usage`, `Feedback`, `Timestamp`, `Attachments` | Shown in the info tooltip, the rating buttons and the chips. |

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
