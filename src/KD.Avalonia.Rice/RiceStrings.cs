namespace KD.Avalonia.Rice;

/// <summary>User visible texts of the library; assign them at startup to localize.</summary>
public static class RiceStrings
{
    public static string ToggleTheme { get; set; } = "Light / Dark";
    public static string ThemeSettings { get; set; } = "Theme settings";
    public static string Theme { get; set; } = "Theme";
    public static string Font { get; set; } = "Font";
    /// <summary>The font selector's first item, the app's default font; {0} is its family name.</summary>
    public static string DefaultFont { get; set; } = "Default ({0})";
    public static string About { get; set; } = "About";
    public static string Minimize { get; set; } = "Minimize";
    public static string Maximize { get; set; } = "Maximize";
    public static string Restore { get; set; } = "Restore";
    public static string Close { get; set; } = "Close";
    public static string Author { get; set; } = "Author";
    public static string Version { get; set; } = "Version";
    /// <summary>Version line of the splash screen; {0} is the version.</summary>
    public static string SplashVersion { get; set; } = "Version {0}";
    /// <summary>Error dialog of the splash screen when loading fails; {0} is the exception's message.</summary>
    public static string SplashLoadFailed { get; set; } = "The application could not be started.\n\n{0}";
    public static string Ok { get; set; } = "OK";
    public static string Cancel { get; set; } = "Cancel";
    public static string Yes { get; set; } = "Yes";
    public static string No { get; set; } = "No";
    public static string Retry { get; set; } = "Retry";
    public static string Abort { get; set; } = "Abort";
    public static string Ignore { get; set; } = "Ignore";
    public static string LightVariant { get; set; } = "Light";
    public static string DarkVariant { get; set; } = "Dark";
    public static string CollapseMenu { get; set; } = "Collapse menu";
    public static string ExpandMenu { get; set; } = "Expand menu";
    public static string ChatPlaceholder { get; set; } = "Type a message…";
    public static string Send { get; set; } = "Send";
    public static string UmlZoomIn { get; set; } = "Zoom in";
    public static string UmlZoomOut { get; set; } = "Zoom out";
    public static string UmlZoomToFit { get; set; } = "Fit to view";
    public static string UmlResetZoom { get; set; } = "Actual size (100 %)";
    /// <summary>Diagram reading problem; {0} is the line number, {1} the message.</summary>
    public static string UmlParseError { get; set; } = "Line {0}: {1}";
    public static string MarkdownCopy { get; set; } = "Copy";
    public static string MarkdownCopied { get; set; } = "Copied";
    public static string MarkdownWrapLines { get; set; } = "Wrap long lines";
    public static string MarkdownExpandDiagram { get; set; } = "Open the diagram";
    public static string MarkdownCloseDiagram { get; set; } = "Close";
    /// <summary>Shown instead of an image that cannot be loaded; {0} is the alt text.</summary>
    public static string MarkdownImageFailed { get; set; } = "{0}";
    public static string MarkdownFootnotes { get; set; } = "Footnotes";
    public static string MarkdownBackToReference { get; set; } = "Back to the reference";
    /// <summary>Mermaid reading problem; {0} is the line number, {1} the message.</summary>
    public static string MermaidParseError { get; set; } = "Line {0}: {1}";
    /// <summary>Shown by a chart without data.</summary>
    public static string ChartNoData { get; set; } = "No data";
    /// <summary>Label under the total in the middle of a donut chart.</summary>
    public static string ChartTotal { get; set; } = "Total";
    /// <summary>Chart reading problem (Markdown <c>chart</c> blocks); {0} is the line number, {1} the message.</summary>
    public static string ChartParseError { get; set; } = "Line {0}: {1}";
    /// <summary>Tooltip of the close button of a toast.</summary>
    public static string ToastClose { get; set; } = "Close notification";
    /// <summary>Tooltip of the close button of an info bar.</summary>
    public static string InfoBarClose { get; set; } = "Close";
    public static string CommandPalettePlaceholder { get; set; } = "Type a command…";
    /// <summary>Placeholder of a palette with modes (prefixes).</summary>
    public static string CommandPalettePlaceholderWithModes { get; set; } = "Type a command, or ? for the modes…";
    /// <summary>Mode of the window's own commands in the command palette (prefix "&gt;").</summary>
    public static string CommandPaletteCommandsMode { get; set; } = "Commands";
    /// <summary>Mode of the side menu items in the command palette (prefix "@").</summary>
    public static string CommandPaletteNavigationMode { get; set; } = "Go to a page";
    public static string CommandPaletteNoResults { get; set; } = "No matching commands";
    /// <summary>Category of the side menu items in the command palette.</summary>
    public static string CommandPaletteNavigation { get; set; } = "Go to";
    public static string TabClose { get; set; } = "Close tab";
    public static string TabAdd { get; set; } = "New tab";
    public static string PropertyGridSearch { get; set; } = "Search properties…";
    /// <summary>Category of the properties without a <c>[Category]</c>.</summary>
    public static string PropertyGridMisc { get; set; } = "Misc";
    public static string PropertyGridCategorized { get; set; } = "Categorized";
    public static string PropertyGridAlphabetical { get; set; } = "Alphabetical";
    /// <summary>Tooltip of the chevron that minimizes the ribbon to its tabs.</summary>
    public static string RibbonCollapse { get; set; } = "Collapse the ribbon (Ctrl+F1)";
    /// <summary>Tooltip of the chevron of a minimized ribbon.</summary>
    public static string RibbonExpand { get; set; } = "Pin the ribbon (Ctrl+F1)";
    /// <summary>Tooltip of the launcher button in the corner of a ribbon group.</summary>
    public static string RibbonGroupLauncher { get; set; } = "More options";
    /// <summary>Day header of today's items in a timeline.</summary>
    public static string TimelineToday { get; set; } = "Today";
    public static string TimelineYesterday { get; set; } = "Yesterday";
    /// <summary>Button at the bottom of a kanban column.</summary>
    public static string KanbanAddCard { get; set; } = "Add card";
    /// <summary>Shown in a kanban column without cards.</summary>
    public static string KanbanEmptyColumn { get; set; } = "No cards";
    public static string DockClose { get; set; } = "Close";
    /// <summary>The pin button of a docked tool window: hides it to a strip at the edge.</summary>
    public static string DockAutoHide { get; set; } = "Auto hide";
    /// <summary>The pin button of a slid out tool window: docks it again.</summary>
    public static string DockPin { get; set; } = "Dock";
    /// <summary>Tooltip of the menu button in the title bar of a dock pane.</summary>
    public static string DockOptions { get; set; } = "Window position";
    /// <summary>Tooltip of the "…" button of a status bar that lists the items without room.</summary>
    public static string StatusBarMore { get; set; } = "More";
    public static string DockFloat { get; set; } = "Float";
    public static string DockDock { get; set; } = "Dock";
    public static string DockAsDocument { get; set; } = "Dock as tabbed document";
    /// <summary>The button at the end of a row of tabs that lists the tabs out of sight.</summary>
    public static string DockHiddenTabs { get; set; } = "Hidden tabs";
    /// <summary>The filter field of the hidden tabs list.</summary>
    public static string DockHiddenTabsFilter { get; set; } = "Type to filter";
    /// <summary>Shown by the hidden tabs list when the filter leaves none.</summary>
    public static string DockNoTabsFound { get; set; } = "No tabs match";
    /// <summary>A pane's group fills the whole layout.</summary>
    public static string DockMaximize { get; set; } = "Maximize";
    /// <summary>Gives the other groups of a maximized layout their room back.</summary>
    public static string DockRestore { get; set; } = "Restore";
    /// <summary>Menu item that shows a closed pane again; {0} is its header.</summary>
    public static string DockShowPane { get; set; } = "Show {0}";
    /// <summary>Heading of the closed panes in a strip's or a group's menu.</summary>
    public static string DockClosedPanes { get; set; } = "Closed windows";
    /// <summary>Name of the spinner of a busy pane (<c>RiceDockPane.IsBusy</c>).</summary>
    public static string DockBusy { get; set; } = "Working";
    /// <summary>Screen reader name of a row of tabs.</summary>
    public static string DockTabs { get; set; } = "Tabs";
    /// <summary>Screen reader names of the strips at the edges; {0}: left, top, right or bottom.</summary>
    public static string DockStrip { get; set; } = "Hidden tool windows, {0}";
    public static string DockSideLeft { get; set; } = "left";
    public static string DockSideTop { get; set; } = "top";
    public static string DockSideRight { get; set; } = "right";
    public static string DockSideBottom { get; set; } = "bottom";
    public static string DiffOriginal { get; set; } = "Original";
    public static string DiffModified { get; set; } = "Modified";
    public static string DiffPreviousChange { get; set; } = "Previous change (Shift+F7)";
    public static string DiffNextChange { get; set; } = "Next change (F7)";
    /// <summary>Shown by a diff of two equal texts.</summary>
    public static string DiffIdentical { get; set; } = "The texts are identical";
    /// <summary>A folded run of unchanged lines in a diff; {0} is their number.</summary>
    public static string DiffHiddenLines { get; set; } = "{0} unchanged lines";

    public static string DiffRevertChange { get; set; } = "Revert this change";
    public static string SchedulerToday { get; set; } = "Today";
    public static string SchedulerPrevious { get; set; } = "Previous";
    public static string SchedulerNext { get; set; } = "Next";
    /// <summary>Pivot grid: the totals, and the group of the items without a value.</summary>
    public static string PivotTotal { get; set; } = "Total";
    public static string PivotEmpty { get; set; } = "(blank)";
    public static string PivotNoData { get; set; } = "No data";

    /// <summary>The button of an organization chart's card that shows or hides the cards below it.</summary>
    public static string OrgChartExpand { get; set; } = "Show {0} below";
    public static string OrgChartCollapse { get; set; } = "Hide the cards below";

    public static string TimelineQuarter { get; set; } = "Quarter";

    /// <summary>Name of a quarter: its number and the year.</summary>
    public static string TimelineQuarterName { get; set; } = "Q{0} {1}";
    public static string SchedulerYear { get; set; } = "Year";
    public static string SchedulerMonth { get; set; } = "Month";
    public static string SchedulerWeek { get; set; } = "Week";
    public static string SchedulerDay { get; set; } = "Day";
    /// <summary>Label of the strip of all day events in the week and day views.</summary>
    public static string SchedulerAllDay { get; set; } = "all-day";
    /// <summary>A day of the month view with more events than fit; {0} is the number of hidden events.</summary>
    public static string SchedulerMore { get; set; } = "+{0} more";
    public static string AiChatPlaceholder { get; set; } = "Ask anything… (/ for commands, @ to mention)";
    public static string AiChatSend { get; set; } = "Send (Enter)";
    public static string AiChatStop { get; set; } = "Stop (Esc)";
    public static string AiChatAttach { get; set; } = "Attach files";
    public static string AiChatRemoveAttachment { get; set; } = "Remove";
    public static string AiChatModel { get; set; } = "Model";
    public static string AiChatEffort { get; set; } = "Effort";
    public static string AiChatPermissionMode { get; set; } = "Permission mode";
    /// <summary>Tooltip of the context usage ring; {0} is the used part (0–1), formatted as a percentage.</summary>
    public static string AiChatContextUsage { get; set; } = "{0:P0} of the context used";
    public static string AiChatThinking { get; set; } = "Thinking…";
    /// <summary>Header of a finished thinking block; {0} is the duration, e.g. "8 s".</summary>
    public static string AiChatThoughtFor { get; set; } = "Thought for {0}";
    public static string AiChatInput { get; set; } = "Input";
    public static string AiChatOutput { get; set; } = "Output";
    public static string AiChatCopy { get; set; } = "Copy";
    public static string AiChatCopied { get; set; } = "Copied";
    public static string AiChatRegenerate { get; set; } = "Regenerate";
    public static string AiChatRetry { get; set; } = "Retry";
    public static string AiChatEdit { get; set; } = "Edit";
    public static string AiChatSave { get; set; } = "Send";
    public static string AiChatCancel { get; set; } = "Cancel";
    public static string AiChatGoodResponse { get; set; } = "Good response";
    public static string AiChatBadResponse { get; set; } = "Bad response";
    /// <summary>Shown under an answer stopped by the user.</summary>
    public static string AiChatStopped { get; set; } = "Stopped";
    /// <summary>On a user message sent while an answer was being written (<c>RiceAiMessage.IsQueued</c>).</summary>
    public static string AiChatQueued { get; set; } = "Queued";
    /// <summary>Tooltip of the send button while an answer is being written (<c>RiceAiChat.AllowSubmitWhileBusy</c>).</summary>
    public static string AiChatSendWhileBusy { get; set; } = "Send after this answer (Enter)";
    /// <summary>The button over the bottom of a conversation scrolled up.</summary>
    public static string AiChatBackToLatest { get; set; } = "Back to latest";
    /// <summary>The same button when more came while the conversation was scrolled up.</summary>
    public static string AiChatNewContent { get; set; } = "New content";
    /// <summary>Tooltip of the prompt box with an inline suggestion (<c>RiceAiChat.InlineSuggestion</c>).</summary>
    public static string AiChatAcceptSuggestion { get; set; } = "Tab takes the suggestion";
    /// <summary>Header of folded steps without a duration or tool calls (<c>RiceAiStepsPart</c>).</summary>
    public static string AiChatSteps { get; set; } = "Steps";
    /// <summary>"Worked for 12 s" in the header of folded steps.</summary>
    public static string AiChatWorkedFor { get; set; } = "Worked for {0}";
    public static string AiChatToolCount { get; set; } = "{0} tools";
    public static string AiChatToolCountOne { get; set; } = "1 tool";
    public static string AiChatAllowOnce { get; set; } = "Allow once";
    public static string AiChatAllowAlways { get; set; } = "Always allow";
    public static string AiChatDeny { get; set; } = "Deny";
    /// <summary>A permission question dropped because the answer was stopped.</summary>
    public static string AiChatPermissionCancelled { get; set; } = "Not answered";
    /// <summary>Message info: input tokens; {0} is the number.</summary>
    public static string AiChatTokensIn { get; set; } = "{0:N0} in";
    /// <summary>Message info: output tokens; {0} is the number.</summary>
    public static string AiChatTokensOut { get; set; } = "{0:N0} out";
    public static string AiChatWelcomeTitle { get; set; } = "How can I help?";
}
