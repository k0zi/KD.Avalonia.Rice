# RiceStatusBar

The status bar at the foot of a window, as in an IDE: a path or a message on the left, small items on the right – the
branch, the problems, the caret, the line ending, the encoding, the language. Items are flat buttons with an optional
icon; when the window is narrow, the least important ones leave the bar for a "…" menu.

```xml
<rice:RiceStatusBar DockPanel.Dock="Bottom" IsHighlighted="{Binding IsDebugging}">
  <rice:RiceStatusBar.Content>
    <rice:RiceBreadcrumb IsSingleLine="True" ItemsSource="{Binding FilePath}" />
  </rice:RiceStatusBar.Content>
  <rice:RiceStatusBarItem Icon="{x:Static icons:MaterialIconKind.SourceBranch}" Content="{Binding Branch}"
                          Priority="2" Click="OnBranchClick" />
  <rice:RiceStatusBarItem Content="{Binding ProblemsText}" Kind="Error" Priority="3" Command="{Binding ShowProblems}" />
  <rice:RiceStatusBarItem Content="{Binding Caret}" Priority="5" ToolTip.Tip="Go to line" />
  <rice:RiceStatusBarItem Content="LF" Priority="1" />
  <rice:RiceStatusBarItem Content="UTF-8" Priority="1" IsHitTestVisible="False" />
  <rice:RiceStatusBarItem Content="C#" Priority="4" />
</rice:RiceStatusBar>
```

- **Left side**: `Content` – a [`RiceBreadcrumb`](rice-breadcrumb.md) with `IsSingleLine`, a `TextBlock`, any control. It
  gives way first: the items keep their room and the content is cut.
- **Items**: `RiceStatusBarItem` is a `Button` – `Click`, `Command`, `Flyout` (a menu such as the branches) – with
  `Icon` and `Kind` (`Normal`, `Accent`, `Warning`, `Error`: the text color). Only shown: `IsHitTestVisible="False"`.
  Data items (`ItemsSource`) get a `RiceStatusBarItem` each.
- **Short of room**: the items of the lowest `Priority` (among equals the later ones) leave the bar; a "…" button at
  the right lists them by their `Title` (the text content or the tool tip when not set), and a pick acts as a click.
  `OverflowItems` tells which are out now.
- **Highlighted**: `IsHighlighted` paints the bar in the accent color, e.g. while a program is debugged.

## Properties

`RiceStatusBar` (an `ItemsControl`):

| Property | Default | Description |
|----------|---------|-------------|
| `Content` | `null` | The left side. |
| `IsHighlighted` | `false` | Accent background (`:highlighted`). |
| `OverflowItems` | | Read only: the items without room, in the "…" menu. |

`RiceStatusBarItem` (a `Button`):

| Property | Default | Description |
|----------|---------|-------------|
| `Icon` | `null` | `MaterialIconKind`, `IImage`, string or control before the text. |
| `Kind` | `Normal` | `Accent`, `Warning`, `Error`: the text color (`:accent`, `:warning`, `:error`). |
| `Priority` | `0` | Higher stays longer when the bar is short of room. |
| `Title` | text / tool tip | Name in the "…" menu. |
| `PerformClick()` | | Acts as a click. |

Text: `RiceStrings.StatusBarMore` (the "…" button's tool tip).
