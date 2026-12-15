# RiceActivityBar

A narrow strip of icon buttons on the side of a window, like the activity bar of VS Code or the tool window bar of
JetBrains IDEs. Every icon opens a view in the main area, typically a panel next to the bar. Unlike
[`RiceSideMenu`](rice-side-menu.md) it has no text and does not expand: the name of an item is its tool tip.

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

- **Selection**: `SelectionMode="Single,Toggle"` closes the open view when its icon is clicked again (as in VS Code);
  with the default `Single` one item always stays selected, like tabs.
- **Footer** items (settings, account, …) are buttons, not views: `Click` / `Command` + `CommandParameter`, also with
  Enter / Space. They can be a single `RiceActivityBarItem` or several in a panel. Items in the list raise `Click` too.
- **Header**: optional content above the items, e.g. the app's logo.
- **Right side**: `Side="Right"` (dock the bar to the right) moves the border and the selection indicator to the left
  edge, toward the content.

## Properties

`RiceActivityBar`:

| Property | Default | Description |
|----------|---------|-------------|
| `Side` | `Left` | `Left` or `Right`: which side of the window the bar is on. |
| `Header` / `HeaderTemplate` | – | Content above the items. |
| `Footer` / `FooterTemplate` | – | Content at the bottom, usually `RiceActivityBarItem`s with a `Command`. |

Width (48), background (`RiceTitleBarBackgroundBrush`, translucent on gradient windows) and border come from the
control theme and can be set as usual.

`RiceActivityBarItem`:

| Property | Description |
|----------|-------------|
| `Icon` | `MaterialIconKind`, `IImage` (bitmap, SVG), string (emoji) or any control. |
| `Header` | Name of the item: its tool tip and its title in the command palette. A tool tip set explicitly wins. |
| `Badge` | A count (`3`; above 99 `99+`, 0 hides it), any text in a pill, or `True` / `""` for a dot. Null or `False`: none. |
| `Command`, `CommandParameter`, `Click` | Run on click and Enter / Space. |

Pseudo classes of the item for styling: `:selected`, `:badge`, `:dot`, `:right`.

## Command palette

In a `RiceWindow` the [command palette](rice-command-palette.md) lists the items of the activity bars on screen under
"Go to" (like those of the side menu, `IncludeNavigationCommands`): an item gets selected, a footer item clicked.
Only items with a text `Header` are listed. `GetNavigationCommands()` returns the same commands for a palette of your own.
