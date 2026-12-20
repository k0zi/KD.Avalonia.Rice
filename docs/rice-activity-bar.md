# RiceActivityBar

A narrow strip of icon buttons on the side of a window. Every icon opens a view in the main area, typically a panel next
to the bar. Unlike [`RiceSideMenu`](rice-side-menu.md) it has no text and does not expand: the name of an item is its
tool tip.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/activity-bar-dark.png" />
  <img src="images/activity-bar.png" alt="RiceActivityBar on both sides of an IDE like layout" width="800" />
</picture>

Which one? `RiceSideMenu` is for the pages of an app, with sub items; with
[`IsIconOnly`](rice-side-menu.md#icon-only) it shows only icons too. `RiceActivityBar` is for views that open and close
next to the content: a click on the open one can close it, items have badges, and the bar can be on the right side.

`RiceActivityBar` is a `ListBox` and its items (`RiceActivityBarItem`) are `ListBoxItem`s, so `SelectedItem`,
`SelectionChanged`, keyboard navigation and `ItemsSource` work as usual.

## Basic usage

```xml
<DockPanel>
  <rice:RiceActivityBar Name="ActivityBar" DockPanel.Dock="Left" SelectionMode="Single,Toggle"
                        SelectionChanged="OnActivityChanged">
    <rice:RiceActivityBarItem Icon="{x:Static icons:MaterialIconKind.FileMultipleOutline}" Header="Explorer"
                              IsSelected="True" />
    <rice:RiceActivityBarItem Icon="{x:Static icons:MaterialIconKind.Magnify}" Header="Search" />
    <rice:RiceActivityBarItem Icon="{x:Static icons:MaterialIconKind.SourceBranch}" Header="Source control"
                              Badge="{Binding ChangeCount}" />

    <rice:RiceActivityBar.Footer>
      <StackPanel>
        <rice:RiceActivityBarItem Icon="{x:Static icons:MaterialIconKind.CogOutline}" Header="Settings"
                                  Command="{Binding OpenSettingsCommand}" />
      </StackPanel>
    </rice:RiceActivityBar.Footer>
  </rice:RiceActivityBar>

  <ContentControl Name="SidePanel" DockPanel.Dock="Left" Width="240" />
  <ContentControl Name="Editor" />
</DockPanel>
```

```csharp
private void OnActivityChanged(object? sender, SelectionChangedEventArgs e)
{
    // With SelectionMode="Single,Toggle" a click on the open item clears the selection: hide the panel.
    SidePanel.IsVisible = ActivityBar.SelectedItem is not null;
    SidePanel.Content = ...;
}
```

- **Selection**: `SelectionMode="Single,Toggle"` closes the open view when its icon is clicked again;
  with the default `Single` one item always stays selected, like tabs.
- **Footer** items (settings, account, …) are buttons, not views: `Click` / `Command` + `CommandParameter`, also with
  Enter / Space. They can be a single `RiceActivityBarItem` or several in a panel. Items in the list raise `Click` too.
- **Header**: optional content above the items, e.g. the app's logo.
- **Right side**: `Side="Right"` (dock the bar to the right) moves the border and the selection indicator to the left
  edge, toward the content.
- **Separators**: `RiceActivityBarSeparator` draws a short line between groups, in the items, the header or the footer;
  it is never selected or focused.

## Tool window stripes

An item with a `Pane` works a tool window of a [`RiceDockLayout`](rice-dock-layout.md), as the stripes of an IDE: a
click shows the pane (a closed one at its place, one behind another tab comes to the front) and closes it when it is
the tab in front. The item is lit (`:open`) while its pane is in front of its group, takes the pane's `Icon` and
`Header` unless it sets its own, and is not selected by the bar (also with Enter / Space). Panes that start closed
(`StartsClosed`) keep the editor roomy until their icon is clicked.

```xml
<rice:RiceActivityBar Side="Right" DockPanel.Dock="Right">
  <rice:RiceActivityBar.Header>
    <StackPanel>
      <rice:RiceActivityBarItem Pane="{Binding #Database}" />
      <rice:RiceActivityBarItem Pane="{Binding #Coverage}" />
      <rice:RiceActivityBarSeparator />
      <rice:RiceActivityBarItem Pane="{Binding #Requests}" />
    </StackPanel>
  </rice:RiceActivityBar.Header>
</rice:RiceActivityBar>

<rice:RiceDockLayout>
  <rice:RiceDockPane Name="Database" Header="Database" Icon="{x:Static icons:MaterialIconKind.Database}"
                     Dock="Right" Group="right" StartsClosed="True" />
  …
</rice:RiceDockLayout>
```

The left bar can hold the views (selected items) on top and the tool windows of the bottom in its `Footer`.

## Properties

`RiceActivityBar`:

| Property | Default | Description |
|----------|---------|-------------|
| `Side` | `Left` | `Left` or `Right`: which side of the window the bar is on. |
| `Header` / `HeaderTemplate` | – | Content above the items. |
| `Footer` / `FooterTemplate` | – | Content at the bottom, usually `RiceActivityBarItem`s with a `Command`. |

The bar has no background of its own (`Transparent`): the window background, solid or
[gradient](rice-window.md#gradient-background), runs on behind it. Width (48), background and border come from the
control theme and can be set as usual.

`RiceActivityBarItem`:

| Property | Description |
|----------|-------------|
| `Icon` | `MaterialIconKind`, `IImage` (bitmap, SVG), string (emoji) or any control. |
| `Header` | Name of the item: its tool tip and its title in the command palette. A tool tip set explicitly wins. |
| `Badge` | A count (`3`; above 99 `99+`, 0 hides it), any text in a pill, or `True` / `""` for a dot. Null or `False`: none. |
| `Command`, `CommandParameter`, `Click` | Run on click and Enter / Space. |
| `Pane` | A `RiceDockPane` the item shows and hides, see [Tool window stripes](#tool-window-stripes). |

Pseudo classes of the item for styling: `:selected`, `:open` (its `Pane` is in front), `:badge`, `:dot`, `:right`.

## Command palette

In a `RiceWindow` the [command palette](rice-command-palette.md) lists the items of the activity bars on screen under
"Go to" (like those of the side menu, `IncludeNavigationCommands`): an item gets selected, a header or footer item
and an item with a `Pane` clicked.
Only items with a text `Header` are listed. `GetNavigationCommands()` returns the same commands for a palette of your own.
