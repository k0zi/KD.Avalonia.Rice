# RiceWindow

Frameless window with a custom title bar: the app icon and title on the left, then optional custom content, the
light / dark toggle, the theme settings and about buttons and the window controls (minimize, maximize, close) on the
right. Corners are rounded, the background is a soft [gradient](#gradient-background) in the shades of the accent, the
window can be moved by the title bar (double click maximizes) and resized at the edges.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/home-dark.png" />
  <img src="images/home.png" alt="RiceWindow with its title bar" width="800" />
</picture>

```xml
<rice:RiceWindow xmlns="https://github.com/avaloniaui"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                 xmlns:rice="clr-namespace:KD.Avalonia.Rice.Controls;assembly=KD.Avalonia.Rice"
                 x:Class="MyApp.MainWindow"
                 Width="980" Height="600"
                 ShowThemeSettingsButton="True" ShowAboutButton="True">
  <DockPanel>
    ...
  </DockPanel>
</rice:RiceWindow>
```

```csharp
public partial class MainWindow : RiceWindow
{
    public MainWindow() => InitializeComponent();
}
```

`Title` and the title bar icon come from `RiceOptions.AppInfo` (see [Getting started](getting-started.md)). `Title`
can be set per window; the title bar icon is `AppInfo.Icon`, so set `AppInfo` to change it for one window.

## Properties

| Property | Default | Description |
|----------|---------|-------------|
| `ShowTitleBar` | `true` | `false` hides the whole title bar (the window keeps its frame), as in the [dialogs](rice-dialog.md). |
| `ShowThemeToggle` | `true` | Light bulb button that switches light / dark for the session. |
| `ShowThemeSettingsButton` | `false` | Gear button that opens the [`ThemeDialog`](theme-selector.md). |
| `ShowAboutButton` | `false` | Info button that opens the about dialog. |
| `TitleBarContent` | `null` | Extra content in the title bar, between the title and the buttons; cut when the bar is narrow. |
| `TitleBarRightContent` | `null` | Content at the right of the title bar, right before its buttons (a toolbar); keeps its width. |
| `ShowTitle` | `true` | `false` hides the title text in the title bar (the icon stays); the task bar still shows `Title`. |
| `AppInfo` | `RiceOptions.AppInfo` | Metadata shown by the about dialog. |
| `CornerRadius` | `RiceOptions.WindowCornerRadius` (15) | Window corners; `0` = square. |
| `Material` | `RiceOptions.WindowMaterial` (`Gradient`) | `Gradient` puts soft accent colors behind the content, `Solid` keeps the plain theme background, see [Gradient background](#gradient-background). |
| `IsBackgroundAnimated` | `RiceOptions.AnimateWindowBackground` (`false`) | Lets the colors of the `Gradient` material drift slowly. |
| `ToastPosition` | `BottomRight` | Corner of the built-in host of the [toasts](rice-toast.md), below the title bar. |
| `Commands` | empty | Entries of the [command palette](rice-command-palette.md); their `Gesture`s work in the whole window. |
| `CommandPaletteGesture` | `Ctrl+Shift+P` | Opens / closes the command palette; `null` turns the shortcut off. |
| `IncludeNavigationCommands` | `true` | Lists the items of the window's `RiceSideMenu` and `RiceActivityBar`s in the command palette too. |
| `CommandProviders` | empty | Extra [modes](rice-command-palette.md#modes-prefixes) of the palette (`>` commands and `@` pages are built in). |

Inherited `Window` properties (`CanResize`, `CanMinimize`, `CanMaximize`, `WindowState`, `MinWidth`, …) work as usual:
a non-resizable window has no resize grips, `CanMinimize="False"` / `CanMaximize="False"` hide the matching title bar
button (the latter also disables the double click maximize).

## Methods and events

| Member | Description |
|--------|-------------|
| `ShowThemeDialog()` | Opens the theme dialog modally (same as the gear button). Use it from your own settings page. |
| `RequestAbout()` | Opens the about dialog (same as the info button). |
| `ToggleMaximized()` | Maximizes / restores the window. |
| `ShowCommandPalette(query)` | Opens the [command palette](rice-command-palette.md) over the window, optionally with a search text. |
| `AboutRequested` event | Raised before the built-in about dialog opens; set `e.Handled = true` to show your own. |

```csharp
public MainWindow()
{
    InitializeComponent();
    AboutRequested += (_, e) =>
    {
        e.Handled = true;
        new MyAboutWindow().ShowDialog(this);
    };
}
```

## Title bar content

```xml
<rice:RiceWindow.TitleBarContent>
  <TextBox Width="240" PlaceholderText="Search…" VerticalAlignment="Center" />
</rice:RiceWindow.TitleBarContent>
```

The empty part of the title bar stays draggable; interactive controls placed there (buttons, text boxes) receive the
clicks themselves.

An IDE-like title bar – the project and branch on the left, the run toolbar on the right, no title text:

```xml
<rice:RiceWindow Title="{Binding WindowTitle}" ShowTitle="False">
  <rice:RiceWindow.TitleBarContent>
    <StackPanel Orientation="Horizontal">
      <Button Classes="subtle" Content="MyProject ▾" />
      <Button Classes="subtle" Content="main ▾" />
    </StackPanel>
  </rice:RiceWindow.TitleBarContent>
  <rice:RiceWindow.TitleBarRightContent>
    <StackPanel Orientation="Horizontal">
      <ComboBox Classes="rice-titlebar" ItemsSource="{Binding Configurations}" />
      <Button Classes="rice-titlebar-tool success"><icons:MaterialIcon Kind="Play" /></Button>
    </StackPanel>
  </rice:RiceWindow.TitleBarRightContent>
</rice:RiceWindow>
```

When the window gets narrow, `TitleBarContent` is cut and `TitleBarRightContent` keeps its place before the buttons.

Classes for title bar toolbars: `Button.rice-titlebar-tool` is a flat, rounded icon button the height of the bar's
content (`.success` / `.danger` color its icon – Run, Stop); `ComboBox.rice-titlebar` is a borderless drop-down that
highlights under the pointer ("Debug ▾"). `Button.rice-titlebar` stays the square window button.

## Rounded corners

- All windows: `options.WindowCornerRadius = new CornerRadius(12)` (or `0` for square corners).
- One window: `CornerRadius="0"` on the `RiceWindow`.
- Corners are square while maximized or full screen, and when the platform cannot draw transparent windows (e.g. X11
  without a compositor) – the window falls back automatically.

## Gradient background

The title bar has no band of its own: it blends into the window background, as do the side menu and the activity
bar. By default (`Material="Gradient"`) three large, soft pastel
blobs in the accent and a lighter and a darker shade of it melt into the window background. It is drawn by the window
itself, so it looks the same on every platform. With `IsBackgroundAnimated="True"` the blobs drift slowly (one cycle a
minute).

The large surfaces of the Rice controls (cards, tab views, property grid, ribbon, scheduler, dock panes,
diagrams) turn translucent, so the colors show through them. Inputs, buttons and popups stay solid, so they remain
readable.

- All windows: `options.WindowMaterial = RiceWindowMaterial.Solid` for the plain theme background, and
  `options.AnimateWindowBackground = true` for the drifting gradient.
- One window: `Material="Solid"` and `IsBackgroundAnimated` on the `RiceWindow` (both can be switched at run time).

The `:gradient` pseudo class is set while the gradient is in effect. Your own styles can follow it:

```xml
<Style Selector="rice|RiceWindow:gradient Border.my-panel">
  <Setter Property="Background" Value="{DynamicResource RiceGradientSurfaceBrush}" />
</Style>
```

Brushes: `RiceGradientChromeBrush` (`RicePalette.TitleBarBackground`, for bars of your own), `RiceGradientSurfaceBrush` (cards, panels), `RiceGradientBorderBrush`
(window outline). Colors: `RiceGradient1Color`, `RiceGradient2Color`,
`RiceGradient3Color` (the blobs, translucent). They come from `RicePalette.Gradient1`–`Gradient3`, by default pastels
(saturation capped, drawn towards the background) of the accent and its shades 12% lighter and darker (same hue); a theme can set its own (the [theme editor](../tools/KD.Avalonia.Rice.ThemeEditor/README.md)
has them among the derived colors).

The gradient is a control of its own, `RiceGradientBackground`, so it can be used anywhere, e.g. behind a dialog's
content (`Color1`–`Color3` override the theme's colors):

```xml
<Panel Background="{DynamicResource RiceBackgroundBrush}">
  <rice:RiceGradientBackground IsAnimated="True" />
  <!-- content -->
</Panel>
```

## Blurred background (acrylic, mica)

`TransparencyLevelHint` set on the window is kept – the corner radius no longer overrides it. The platform picks the
first level of the list it supports, so give fallbacks; any non-opaque level keeps the rounded corners too:

```xml
<rice:RiceWindow TransparencyLevelHint="Mica, AcrylicBlur, Blur, Transparent"
                 Background="{DynamicResource RiceWindowTranslucentBackgroundBrush}">
```

- The blur only shows through a translucent `Background` (and content without its own opaque background); with the
  default theme background the window looks the same as before. `RiceWindowTranslucentBackgroundBrush` is the theme
  background, translucent, and follows theme switches; a fixed color (e.g. `#B0202020`) works too but does not.
- `ClearValue(TransparencyLevelHintProperty)` gives the hint back to the window (transparent for rounded corners).
- Support: Windows 10/11 (`AcrylicBlur`, `Mica` on 11), macOS (`AcrylicBlur`), Linux only `Transparent` with a
  compositor (`Blur` on KDE). GNOME has no blur protocol: there the window only becomes see-through, without blur.
  `ActualTransparencyLevel` tells which one was applied.

## AboutDialog

The built-in about dialog shows the icon, name, description, author and version from `RiceAppInfo`. It is a
`RiceWindow` itself, so it can also be opened directly:

```csharp
await new AboutDialog(ThemeManager.Instance.Options.AppInfo).ShowDialog(owner);
```

Its texts (`About`, `Author`, `Version`, `OK`) come from `RiceStrings`.

## Tips

- Subclasses keep the `RiceWindow` look automatically (the control theme is looked up for `RiceWindow`).
- Your own dialogs can derive from `RiceWindow` too; hide the buttons they do not need
  (`ShowThemeToggle="False"`, `CanResize="False"`).
