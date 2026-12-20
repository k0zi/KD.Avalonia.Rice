# KD.Avalonia.Rice

[![Build](https://github.com/k0zi/KD.Avalonia.Rice/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/k0zi/KD.Avalonia.Rice/actions/workflows/build.yml)
[![NuGet](https://img.shields.io/nuget/v/KD.Avalonia.Rice.svg)](https://www.nuget.org/packages/KD.Avalonia.Rice)
[![NuGet downloads](https://img.shields.io/nuget/dt/KD.Avalonia.Rice.svg)](https://www.nuget.org/packages/KD.Avalonia.Rice)

<img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/src/KD.Avalonia.Rice/Assets/icon.png" alt="KD.Avalonia.Rice icon" width="96" />

Avalonia 12 library: frameless `RiceWindow` with a custom title bar and a soft gradient background in the shades of the
accent, and Linux distro inspired themes (Ubuntu, Fedora, Manjaro, openSUSE, Nord, Solarized, Dracula, Gruvbox,
Catppuccin) plus a Windows 11 theme and a High Contrast theme (WCAG AAA, shown while the system asks for high
contrast) – each with light and dark variants.

Controls that follow the theme: side menu with sub items (`RiceSideMenu`), an icon-only
activity bar (`RiceActivityBar`), card (`RiceCard`), group box
(`RiceGroupBox`), chat (`RiceChat`), an AI assistant chat with streamed answers, tool calls, permission questions and model / effort / permission mode selectors (`RiceAiChat`), progress ring and bar (`RiceProgressRing`, `RiceProgressBar`), busy spinner (`RiceSpinner`), loading overlay (`RiceLoadingOverlay`), a startup splash screen with name, version and loading progress (`RiceSplashScreen`), a theme
selector (`ThemeSelector`, `ThemeDialog`), font selector (`FontSelector`), info bar (`RiceInfoBar`), empty state (`RiceEmptyState`), skeleton
placeholders (`RiceSkeleton`), breadcrumb (`RiceBreadcrumb`), status bar (`RiceStatusBar`), segmented control (`RiceSegmentedControl`), tabs with close
buttons and drag to reorder (`RiceTabView`), an Office like ribbon (`RiceRibbon`), a Ctrl+Shift+P command palette (`RiceCommandPalette`), a property grid
(`RicePropertyGrid`), an activity timeline (`RiceTimeline`), a kanban board with drag and drop (`RiceKanbanBoard`), a light
code editor with syntax colors and line numbers (`RiceCodeEditor`), a read only code view with squiggles, search hits and
tool tips (`RiceCodeView`, colored by code decorators of your own or the built in ones), Visual Studio like docking of tool windows and
documents with drag and drop, floating windows, auto hide, maximize, busy panes and a list of the tabs out of sight (`RiceDockLayout`), a calendar with month, week, day and year views (`RiceScheduler`), a timeline of absences and bookings per person (`RiceResourceTimeline`), an organization chart with drag and drop (`RiceOrgChart`), a pivot grid (`RicePivotGrid`), a diff view of two
texts with resizable halves, hover, Ctrl+click navigation and an editable new side (`RiceDiffView`), UML diagrams of all 14 types (`UmlDiagramView`, read from and written to
PlantUML), dialogs with the system icons (`RiceDialog`), toast notifications (`RiceToast`), a Markdown view with syntax colored code and Mermaid diagrams (`MarkdownView`, `MermaidView`) and 23 chart
controls (column, bar, line, area, pie, donut, radar, scatter, bubble, heatmap, funnel, treemap, waterfall, gantt, gauge, …).

Targets .NET 10 and .NET 11, and works in trimmed and [native AOT](docs/getting-started.md#trimming-and-native-aot) apps.

## Screenshots

All screenshots come from the [demo app](samples/KD.Avalonia.Rice.Demo) (window 1200×760, click for full size). Every page
is also in `docs/images` in the dark variant (`<page>-dark.png`); regenerate them with the
[screenshot tool](#screenshots-tool).

### Themes

The same page (standard Avalonia controls) in a few of the built-in themes, light and dark.

| Theme | Light | Dark |
|-------|-------|------|
| Ubuntu | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-ubuntu-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-ubuntu-light.png" alt="Ubuntu light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-ubuntu-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-ubuntu-dark.png" alt="Ubuntu dark" width="360" /></a> |
| Fedora | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-fedora-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-fedora-light.png" alt="Fedora light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-fedora-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-fedora-dark.png" alt="Fedora dark" width="360" /></a> |
| Nord | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-nord-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-nord-light.png" alt="Nord light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-nord-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-nord-dark.png" alt="Nord dark" width="360" /></a> |
| Dracula | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-dracula-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-dracula-light.png" alt="Dracula light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-dracula-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-dracula-dark.png" alt="Dracula dark" width="360" /></a> |
| Gruvbox | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-gruvbox-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-gruvbox-light.png" alt="Gruvbox light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-gruvbox-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-gruvbox-dark.png" alt="Gruvbox dark" width="360" /></a> |
| Catppuccin | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-catppuccin-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-catppuccin-light.png" alt="Catppuccin light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-catppuccin-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-catppuccin-dark.png" alt="Catppuccin dark" width="360" /></a> |
| Windows 11 | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-windows11-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-windows11-light.png" alt="Windows 11 light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-windows11-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-windows11-dark.png" alt="Windows 11 dark" width="360" /></a> |
| High Contrast | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-high-contrast-light.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-high-contrast-light.png" alt="High Contrast light" width="360" /></a> | <a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-high-contrast-dark.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/theme-high-contrast-dark.png" alt="High Contrast dark" width="360" /></a> |

### Controls

The side menu (`RiceSideMenu`) and the title bar of `RiceWindow` are on every screenshot.

<table>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-card.md">Card</a></b><br /><code>RiceCard</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/card.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/card.png" alt="Card" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-group-box.md">Group box</a></b><br /><code>RiceGroupBox</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/group-box.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/group-box.png" alt="Group box" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-chat.md">Chat</a></b><br /><code>RiceChat</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/chat.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/chat.png" alt="Chat" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-progress-ring.md">Progress</a></b><br /><code>RiceProgressRing</code>, <code>RiceProgressBar</code>, <code>RiceSpinner</code>, <code>RiceLoadingOverlay</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/progress.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/progress.png" alt="Progress" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-dialog.md">Dialog</a></b><br /><code>RiceDialog</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/dialog.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/dialog.png" alt="Dialog" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-toast.md">Toasts</a></b><br /><code>RiceToast</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/toasts-shown.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/toasts-shown.png" alt="Toasts" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-info-bar.md">Feedback</a></b><br /><code>RiceInfoBar</code>, <code>RiceEmptyState</code>, <code>RiceSkeleton</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/feedback.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/feedback.png" alt="Feedback" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-tab-view.md">Navigation</a></b><br /><code>RiceBreadcrumb</code>, <code>RiceSegmentedControl</code>, <code>RiceTabView</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/navigation.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/navigation.png" alt="Navigation" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-ribbon.md">Ribbon</a></b><br /><code>RiceRibbon</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/ribbon.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/ribbon.png" alt="Ribbon" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-command-palette.md">Command palette</a></b><br /><code>RiceCommandPalette</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/command-palette-open.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/command-palette-open.png" alt="Command palette" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-property-grid.md">Property grid</a></b><br /><code>RicePropertyGrid</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/property-grid.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/property-grid.png" alt="Property grid" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-timeline.md">Timeline</a></b><br /><code>RiceTimeline</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/timeline.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/timeline.png" alt="Timeline" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-kanban-board.md">Kanban board</a></b><br /><code>RiceKanbanBoard</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/kanban.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/kanban.png" alt="Kanban board" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-code-editor.md">Code editor</a></b><br /><code>RiceCodeEditor</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/code-editor.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/code-editor.png" alt="Code editor" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-dock-layout.md">Dock layout</a></b><br /><code>RiceDockLayout</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/dock-layout.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/dock-layout.png" alt="Dock layout" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-scheduler.md">Calendar</a></b><br /><code>RiceScheduler</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/scheduler.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/scheduler.png" alt="Calendar" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-diff.md">Diff</a></b><br /><code>RiceDiffView</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/diff.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/diff.png" alt="Diff" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-uml.md">UML diagrams</a></b><br /><code>UmlDiagramView</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/uml.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/uml.png" alt="UML diagrams" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-markdown.md">Markdown</a></b><br /><code>MarkdownView</code>, <code>MermaidView</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/markdown.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/markdown.png" alt="Markdown" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-charts.md">Charts</a></b><br />23 chart controls<br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/charts.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/charts.png" alt="Charts" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-ai-chat.md">AI chat</a></b><br /><code>RiceAiChat</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/ai-chat.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/ai-chat.png" alt="AI chat" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-ai-chat.md">AI chat commands</a></b><br />"/" commands and "@" mentions<br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/ai-chat-commands.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/ai-chat-commands.png" alt="AI chat commands" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-code-view.md">Code view</a></b><br /><code>RiceCodeView</code>, code decorators<br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/code-view.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/code-view.png" alt="Code view" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-resource-timeline.md">Resource timeline</a></b><br /><code>RiceResourceTimeline</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/resource-timeline.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/resource-timeline.png" alt="Resource timeline" width="400" /></a></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><b><a href="docs/rice-org-chart.md">Organization chart</a></b><br /><code>RiceOrgChart</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/org-chart.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/org-chart.png" alt="Organization chart" width="400" /></a></td>
    <td width="50%" valign="top"><b><a href="docs/rice-pivot-grid.md">Pivot grid</a></b><br /><code>RicePivotGrid</code><br /><a href="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/pivot-grid.png"><img src="https://raw.githubusercontent.com/k0zi/KD.Avalonia.Rice/main/docs/images/pivot-grid.png" alt="Pivot grid" width="400" /></a></td>
  </tr>
</table>

## Documentation

Usage guides for every control are in the [docs](docs/README.md) folder.

## Usage

```csharp
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .UseRice(o =>
    {
        o.AppInfo = new RiceAppInfo { AppId = "my-app", Name = "My App", Author = "me",
                                      IconUri = "avares://MyApp/Assets/icon.png" };
        o.SupportedThemes = [BuiltInThemes.Ubuntu, BuiltInThemes.Nord, BuiltInThemes.Dracula];
        o.DefaultThemeId = "ubuntu";
    });
```

```xml
<!-- App.axaml: replaces FluentTheme -->
<Application.Styles>
  <rice:RiceStyles />
</Application.Styles>

<!-- MainWindow.axaml -->
<rice:RiceWindow ShowThemeSettingsButton="True" ShowAboutButton="True">
  ...
</rice:RiceWindow>

<!-- or embed the selector in your own settings view -->
<rice:ThemeSelector />
```

- **Light/Dark** follows the system on startup; the title bar button switches it for the session only (not saved).
- **Theme** (`ThemeManager.Instance.CurrentTheme`) is saved to `~/.config/<AppId>/rice.json` when the app supports more than one theme.
- **Font**: `RiceOptions.FontFamily` sets the font of the whole UI (a system font or one the app ships; Avalonia's
  default when it is not available). Users can replace it with any installed font in the `ThemeDialog` or a
  `FontSelector` (saved like the theme), unless `RiceOptions.AllowFontChoice = false`. See [Font](docs/theme-selector.md#font).
- Window corners are rounded (15 px) by default: set `RiceOptions.WindowCornerRadius` for every window
  (`new CornerRadius(0)` = square), or `CornerRadius` on a single `RiceWindow`. Corners are square when maximized
  and when the platform cannot draw transparent windows (e.g. X11 without a compositor).
- Windows have a gradient background by default: soft blobs of the accent and a lighter and a darker shade of it, the
  cards and panels are translucent over it. `RiceOptions.WindowMaterial = RiceWindowMaterial.Solid` (or
  `Material="Solid"` on a single window) gives the plain theme background, `AnimateWindowBackground` lets the blobs
  drift, see [Gradient background](docs/rice-window.md#gradient-background).
- Buttons are a bit rounder (`RiceButtonCornerRadius`, 8 px) than the inputs (`ControlCornerRadius`, 6 px).
- The theme settings button (`ShowThemeSettingsButton`) handles the theme only: it opens the built-in `ThemeDialog`.
  Your app's own settings belong elsewhere (e.g. a settings page); open the same dialog from there with
  `window.ShowThemeDialog()`.
- The about button opens a built-in dialog (name, author, version); handle `AboutRequested` to replace it.
- UML diagrams: `<uml:UmlDiagramView Source="{Binding PlantUml}" />` (namespace `KD.Avalonia.Rice.Controls.Uml`),
  see [UML diagrams](docs/rice-uml.md).
- Markdown: `<md:MarkdownView Markdown="{Binding Text}" />` (namespace `KD.Avalonia.Rice.Controls.Markdowns`): CommonMark
  with tables, task lists and footnotes, colored code, `mermaid` and `plantuml` blocks as diagrams, see
  [Markdown and Mermaid](docs/rice-markdown.md).
- Charts: `<charts:RiceLineChart Data="{Binding Traffic}" />` and 21 more (namespace `KD.Avalonia.Rice.Controls.Charts`)
  with tooltips, legend toggles, selection and load animation; also as `chart` blocks in Markdown, see
  [Charts](docs/rice-charts.md).
- Brushes for your own controls: `RiceAccentBrush`, `RiceBackgroundBrush`, `RiceSurfaceBrush`, `RiceForegroundBrush`, `RiceForegroundMutedBrush`, `RiceBorderBrush`, … (use `DynamicResource`).
- Custom themes: `new RiceTheme("id", "Name", Light: new RicePalette(accent, bg, surface, fg), Dark: ...)`.
- Texts can be localized via `RiceStrings`.

### Side menu

```xml
<!-- xmlns:icons="clr-namespace:Material.Icons;assembly=Material.Icons" -->
<rice:RiceSideMenu DockPanel.Dock="Left" IsCollapsed="{Binding MenuCollapsed}">
  <rice:RiceSideMenu.Header>
    <TextBlock FontWeight="SemiBold" Text="My App" />
  </rice:RiceSideMenu.Header>
  <rice:RiceSideMenuItem Icon="{x:Static icons:MaterialIconKind.HomeOutline}" Header="Home" IsSelected="True" />
  <rice:RiceSideMenuItem Header="Photos">
    <rice:RiceSideMenuItem.Icon><Image Source="/Assets/photos.png" /></rice:RiceSideMenuItem.Icon>
  </rice:RiceSideMenuItem>
  <rice:RiceSideMenuItem Icon="{x:Static icons:MaterialIconKind.FolderOutline}" Header="Library" IsExpanded="True">
    <rice:RiceSideMenuItem Icon="{x:Static icons:MaterialIconKind.MusicNote}" Header="Music" />
    <rice:RiceSideMenuItem Icon="{x:Static icons:MaterialIconKind.Video}" Header="Videos" />
  </rice:RiceSideMenuItem>
  <rice:RiceSideMenu.Footer>
    <rice:RiceSideMenuItem Icon="{x:Static icons:MaterialIconKind.CogOutline}" Header="Settings"
                           Command="{Binding OpenSettingsCommand}" />
  </rice:RiceSideMenu.Footer>
</rice:RiceSideMenu>
```

- `RiceSideMenu` is a `TreeView`: use `SelectedItem` / `SelectionChanged` (`IsSelected` on an item), or `ItemsSource`
  with a `TreeDataTemplate` (sub items) or a `RiceSideMenuItem` style that binds `Icon`, `Header` and `ItemsSource`.
- Sub items: nest `RiceSideMenuItem`s to any depth. A parent shows a chevron and expands / collapses on click
  (`IsExpanded`, also ←/→ keys) instead of being selected; sub items are indented by `Indent` (default 16) per level.
  Selecting a sub item expands its parents; a closed parent shows the selection indicator while a sub item is selected.
- `Icon` takes an `IImage` (bitmap), a `MaterialIconKind`, a string (e.g. emoji) or any control.
- The hamburger button (`ShowCollapseButton`) toggles `IsCollapsed`: only the icons stay visible (width animates from
  `ExpandedWidth` to `CollapsedWidth`), the items keep working and show their text as tool tip. Sub items are hidden
  then; clicking a parent opens the menu with that parent expanded.
- `IsIconOnly` keeps the menu collapsed to its icons: it cannot be opened, sub items are listed in a flyout.
- The menu has no background of its own, the window background runs on behind it.
- `Header` and `Footer` are optional. Items in the footer are not selectable; they raise `Click` / run `Command`.
- `IsCollapsed` is inherited, so custom header/footer content can react to it as well.

### Card

```xml
<rice:RiceCard Header="Downloads" Subtitle="3 files" Icon="{x:Static icons:MaterialIconKind.DownloadOutline}">
  <rice:RiceCard.HeaderActions>
    <Button Content="⋮" />
  </rice:RiceCard.HeaderActions>
  <TextBlock TextWrapping="Wrap" Text="The ISO image is ready." />
  <rice:RiceCard.Footer>
    <StackPanel Orientation="Horizontal" Spacing="8">
      <Button Content="Cancel" />
      <Button Classes="accent" Content="Save" />
    </StackPanel>
  </rice:RiceCard.Footer>
</rice:RiceCard>
```

- Every part is optional: the header (`Header` as title, `Subtitle`, `Icon`, `HeaderActions` on the right) shows when
  any of them is set; the `Footer` bar (right aligned, separated by a line) when it is set.
- `Elevation` 0–3 (default 1) sets the shadow depth, 0 is flat. The shadows are the `RiceCardShadow1..3` resources
  (stronger in dark variants). Leave some space around the card (margin/spacing), a clipping parent cuts the shadow.
- `Background` (default `RiceSurfaceBrush`), `BorderBrush`, `CornerRadius` (default 12), `Padding` (default 16).

### Group box

```xml
<rice:RiceGroupBox Header="Network" Icon="{x:Static icons:MaterialIconKind.Tune}">
  <StackPanel Spacing="8">
    <CheckBox Content="Use DHCP" />
    <TextBox Text="192.168.1.10" />
  </StackPanel>
</rice:RiceGroupBox>
```

- Like the WinForms GroupBox: the title (`Header` + optional `Icon`) sits on the top line and cuts it.
  The line is drawn with a gap, so it works on any background (no need to paint the title background).
- `Icon` takes the same kinds as the side menu (`IImage`, `MaterialIconKind`, string, control). Without `Header`
  and `Icon` the frame is closed.
- `BorderBrush` (default `RiceBorderBrush`), `BorderThickness`, `CornerRadius` (default 8), `Background`, `Padding`.

### Chat

```xml
<rice:RiceChat ItemsSource="{Binding Messages}" ChatStyle="Bubbles" MessageSent="OnMessageSent" />
```

```csharp
public ObservableCollection<RiceChatMessage> Messages { get; } = [];

private void OnMessageSent(object? sender, RiceChatMessageSentEventArgs e) =>
    Messages.Add(new RiceChatMessage { Author = "me", Text = e.Text, IsOwn = true });
```

- Messages on top, input box at the bottom: Enter sends, Shift+Enter starts a new line, empty text is not sent.
- `ChatStyle="Bubbles"` (default): modern bubbles, own messages (`IsOwn`) on the right in accent color.
  `ChatStyle="Classic"`: IRC like log, `[12:34] <author> text` in a monospace font.
- The control does not add the sent message: handle `MessageSent` or bind `SendCommand` (gets the text as parameter)
  and add it to your collection. `Text` holds the draft (two-way), `Send()` sends it from code.
- `TimestampFormat` (default `HH:mm`, local time), `PlaceholderText`, `ShowInput="False"` for a read-only log,
  `AutoScroll` (follows new messages while scrolled to the bottom).
- Brushes: `RiceChatBubbleBrush`, `RiceChatOwnBubbleBrush`; texts: `RiceStrings.ChatPlaceholder`, `RiceStrings.Send`.

### AI chat

```xml
<ai:RiceAiChat ItemsSource="{Binding Messages}" Models="{Binding Models}" EffortLevels="{Binding Efforts}"
               PermissionModes="{Binding PermissionModes}" SlashCommands="{Binding Commands}"
               PromptSubmitted="OnPromptSubmitted" StopRequested="OnStopRequested" />
```

```csharp
private async void OnPromptSubmitted(object? sender, RiceAiPromptEventArgs e)
{
    Messages.Add(RiceAiMessage.FromPrompt(e.Prompt));
    var answer = RiceAiMessage.StartAssistant(e.Prompt.Model?.Name);
    Messages.Add(answer);
    Chat.IsBusy = true;
    await foreach (var delta in client.StreamAsync(e.Prompt.Text, token))   // any AI service
        answer.AppendText(delta);                                            // from any thread
    answer.Complete(new RiceAiUsage(inputTokens, outputTokens));
    Chat.IsBusy = false;
}
```

- AI assistant chat like the desktop apps of the AI services; only the user interface, the application calls its model.
- Answers are streamed Markdown with thinking blocks, tool call cards (input, output, diff) and permission questions
  (`await answer.RequestPermissionAsync(...)`: allow once / always allow / deny).
- Prompt box with attachments (picker, drop, paste), model / effort / permission mode selectors, a context usage ring
  and a stop button; "/" lists `SlashCommands`, "@" asks `MentionProvider`.
- Copy, regenerate, edit and rating buttons and buttons of your own under the messages, an empty state with suggested prompts.
- Prompts sent while an answer runs (Enter steers, Ctrl+Enter queues), ↑ / ↓ through what was sent, list continuation
  on Shift+Enter, files dropped with Shift as paths, clickable sent files, the work of an answer folded into one line,
  an inline next-prompt suggestion taken with Tab, a "Back to latest" button that keeps the place read, and find marks
  in the answers. See [docs/rice-ai-chat.md](docs/rice-ai-chat.md).

### Progress ring, progress bar, spinner and loading overlay

```xml
<rice:RiceProgressRing Value="{Binding Percent}" Width="64" Height="64" Thickness="6" ShowValue="True" />
<rice:RiceProgressRing IsIndeterminate="True" />
<rice:RiceProgressBar Value="{Binding Percent}" ShowValue="True" />
<rice:RiceProgressBar IsIndeterminate="True" />

<Button Classes="accent">
  <StackPanel Orientation="Horizontal" Spacing="8">
    <rice:RiceSpinner IsActive="{Binding IsSaving}" />
    <TextBlock Text="Save" />
  </StackPanel>
</Button>

<rice:RiceLoadingOverlay IsActive="{Binding IsLoading}" Message="Loading profile…">
  <local:ProfileForm />
</rice:RiceLoadingOverlay>
```

- Same API for both: determinate fills by `Value` between `Minimum` and `Maximum` (0–100), `ShowValue` shows the
  percentage (`ValueStringFormat`); indeterminate moves (ring: spins, bar: slides) until `IsIndeterminate` is
  switched off.
- `Thickness` (ring: stroke width, bar: height), `Foreground` (accent), `Background` (track).
  See the [ring](docs/rice-progress-ring.md) and [bar](docs/rice-progress-bar.md) docs.
- `RiceSpinner`: 16 px spinning arc in the current text color (white in an accent button), `IsActive="False"` hides it.
  See the [spinner docs](docs/rice-spinner.md).
- `RiceLoadingOverlay`: while `IsActive`, covers its content with a translucent layer, a ring (indeterminate or
  `Value`) and a `Message`, and blocks pointer and keyboard input to it. See the [overlay docs](docs/rice-loading-overlay.md).

### Splash screen

```csharp
// App.OnFrameworkInitializationCompleted, instead of desktop.MainWindow = new MainWindow():
RiceSplashScreen.Run(desktop, () => new MainWindow(), async splash =>
{
    splash.Report("Reading settings…");          // sliding bar
    await LoadSettingsAsync();
    splash.Report("Loading plugins…", 60);       // 60 %
    await LoadPluginsAsync();
});
```

- Shows the app icon, name and version (`RiceOptions.AppInfo`); with a loading task, the current step in small letters
  over a progress bar at the bottom. `Report` can be called from any thread.
- Stays at least `MinimumDuration` (1.5 s), then opens the main window and closes; a failed load shows an error dialog
  and exits. See the [splash screen docs](docs/rice-splash-screen.md).

### Dialogs

```csharp
using KD.Avalonia.Rice.Dialogs;

await RiceDialog.ShowErrorAsync("Could not open the file.");
if (await RiceDialog.AskAsync("Delete the selected files?"))
    DeleteFiles();
var result = await RiceDialog.ShowAsync<RenameView>(viewModel,
    [new DialogButton("Rename", "ok") { IsAccent = true, IsDefault = true }, DialogButton.For(DialogResult.Cancel)]);
```

- Frameless, without a title bar; the icon comes from the OS (Windows stock icons, Linux icon theme PNGs, else
  Material icons), `DialogIcon.None` hides it.
- Standard button sets (`DialogButtons.YesNoCancel`, …) or custom `DialogButton`s with caption, `ICommand` and result.
- Custom view + view model; `IDialogContent` lets the view model close the dialog. See the [dialog docs](docs/rice-dialog.md).

### Toasts

```csharp
using KD.Avalonia.Rice.Notifications;

RiceToast.ShowSuccess("report.md was saved.");
RiceToast.ShowError("The server did not respond.", "Upload failed");
RiceToast.ShowInfo("3 files were moved to the trash.", "Deleted", new ToastAction("Undo", RestoreFiles));
```

- Info (accent color), success (green), warning (amber) and error (red) toasts in the theme's own colors.
- Close themselves (5 s, errors 8 s, or never) with a countdown bar that pauses on hover; close and action buttons.
- Stacked in a corner of the window (`RiceWindow.ToastPosition`), at most 5. See the [toast docs](docs/rice-toast.md).

## Demo

```sh
dotnet run --project samples/KD.Avalonia.Rice.Demo
```

## Theme editor

A development tool (not part of the package): pick the colors of a theme with live preview, save it under a name and
copy it as C#. See [tools/KD.Avalonia.Rice.ThemeEditor](tools/KD.Avalonia.Rice.ThemeEditor/README.md).

```sh
dotnet run --project tools/KD.Avalonia.Rice.ThemeEditor
```

## Screenshots tool

A development tool (not part of the package): opens the demo window headless (Skia), selects every page of the side
menu, also shows the toasts, the command palette, the dialogs, the splash screen, the AI chat (with its "/" list), the collapsed menu, the loading overlay and the skeleton,
and saves them light and dark as PNG files, plus the theme gallery. Run it after a visual change and commit the images.

```sh
dotnet run --project tools/KD.Avalonia.Rice.Screenshots              # into docs/images
dotnet run --project tools/KD.Avalonia.Rice.Screenshots -- out/shots # into another folder
```

## Target frameworks and native AOT

The library and its tests build for .NET 10 and .NET 11, so building the repository needs the .NET 11 SDK (and the
.NET 10 runtime to run the tests of both). The demo and the tools build for .NET 10; `-p:AppTargetFramework=net11.0`
builds them for .NET 11.

```sh
# The demo as a native executable (needs clang or gcc; on Windows the C++ build tools):
dotnet publish samples/KD.Avalonia.Rice.Demo -c Release -r linux-x64 -p:PublishAot=true
```

CI publishes it for both frameworks and fails on any trim or AOT warning.

## Versioning & NuGet package

Every build of `src/KD.Avalonia.Rice` produces `artifacts/packages/KD.Avalonia.Rice.<version>.nupkg` (+ `.snupkg`).
The version comes from [Nerdbank.GitVersioning](https://github.com/dotnet/Nerdbank.GitVersioning):
the version is `<yy>.<month>.<git height>` (e.g. `26.10.5`): `version.json` holds year.month, the patch is the number
of commits since it was set. The build warns when `version.json` is not the current month – bump it by editing the file
(not with `nbgv set-version`, which drops the other settings).
Builds on `main`/`master` or `v*` tags get a clean version; other branches get a `-g<commit>` suffix.

```sh
dotnet pack -c Release src/KD.Avalonia.Rice   # release package
```

## License and third-party material

The library's own source is [MIT licensed](LICENSE). External dependencies,
icons and adapted specification examples retain their respective licenses; see
[third-party notices](THIRD_PARTY_NOTICES.md). The NuGet package includes LICENSE,
THIRD_PARTY_NOTICES.md and the applicable license texts. The demo also copies its
font and native dependency notices to build and publish output.

The CommonMark/GFM test data is separately licensed under CC-BY-SA-4.0; see
[the test data attribution](tests/KD.Avalonia.Rice.Tests/TestData/README.md).
These test fixtures are not included in the library package.

Ubuntu, Fedora, Manjaro, openSUSE, Windows 11 and the other product names used
for the themes and in the documentation are trademarks of their respective
owners (Canonical, Red Hat, Manjaro GmbH & Co. KG, SUSE, Microsoft, …). They
only name the inspiration of a palette or control; this project is not
affiliated with or endorsed by them, and it ships no logos of these products. See
[Trademarks](THIRD_PARTY_NOTICES.md#trademarks).

## Icon

The package icon (`src/KD.Avalonia.Rice/Assets/icon.png`) is based on the
[Linux icon](https://www.iconarchive.com/show/material-icons-by-pictogrammers/linux-icon.html)
from the Material Icons set by Pictogrammers, licensed under the
[Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).

The full Apache-2.0 text is included in `licenses/Apache-2.0.txt`; this icon is a
modified project composition. The demo uses a separate rice-bowl illustration
generated specifically for this project; its prompt and provenance are recorded
in `samples/KD.Avalonia.Rice.Demo/Assets/icon.provenance.md`.

To check notices after building or publishing:

```sh
python3 scripts/verify_license_packaging.py --demo-output samples/KD.Avalonia.Rice.Demo/bin/Release/net10.0
# For a published demo, pass its publish directory as --demo-output instead.
```
