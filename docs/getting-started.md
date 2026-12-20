# Getting started

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/home-dark.png" />
  <img src="images/home.png" alt="The demo app in the Ubuntu theme" width="800" />
</picture>

## Setup

1. Install the package:

   ```sh
   dotnet add package KD.Avalonia.Rice
   ```

2. Configure Rice in `Program.cs`:

   ```csharp
   public static AppBuilder BuildAvaloniaApp() =>
       AppBuilder.Configure<App>()
           .UsePlatformDetect()
           .UseRice(options =>
           {
               options.AppInfo = new RiceAppInfo
               {
                   AppId = "my-app",
                   Name = "My App",
                   Author = "me",
                   Description = "What the app does.",
                   IconUri = "avares://MyApp/Assets/icon.png",
               };
               options.SupportedThemes = [BuiltInThemes.Ubuntu, BuiltInThemes.Nord, BuiltInThemes.Dracula];
               options.DefaultThemeId = "ubuntu";
           });
   ```

3. Add `RiceStyles` to `App.axaml`. It **replaces** `FluentTheme` (it includes it), so remove `<FluentTheme />`:

   ```xml
   <Application xmlns="https://github.com/avaloniaui"
                xmlns:rice="clr-namespace:KD.Avalonia.Rice;assembly=KD.Avalonia.Rice"
                RequestedThemeVariant="Default">
     <Application.Styles>
       <rice:RiceStyles />
     </Application.Styles>
   </Application>
   ```

4. Use [`RiceWindow`](rice-window.md) as the base of your windows.

The package has builds for .NET 10 and .NET 11.

## Trimming and native AOT

The library is trimmable and works in native AOT apps (`<PublishAot>true</PublishAot>`) without warnings. Two controls
use reflection on your own types and behave differently there:

- [`RicePropertyGrid`](rice-property-grid.md#trimming-and-native-aot) shows only the properties the compiler kept:
  register the types it shows with `RicePropertyGrid.RegisterType<T>()`.
- [`RiceTabView`](rice-tab-view.md#tearing-tabs-off) may give a torn off view an `ObservableCollection<object?>`
  instead of a collection of the type of your `ItemsSource`.

In your own XAML use compiled bindings (`x:DataType`); a reflection binding (`new Binding("Name")`,
`{ReflectionBinding}`) has the same limit as the property grid.

## Options (`RiceOptions`)

| Property | Default | Description |
|----------|---------|-------------|
| `AppInfo` | entry assembly name | Application metadata, see below. |
| `SupportedThemes` | `BuiltInThemes.All` | Themes the app offers. With a single theme there is no theme choice and nothing is saved. |
| `DefaultThemeId` | first supported theme | Theme used until the user picks one. |
| `WindowCornerRadius` | `15` | Corner radius of every `RiceWindow`; `new CornerRadius(0)` gives square corners. |
| `WindowMaterial` | `Gradient` | Background of every `RiceWindow`: [soft accent colors](rice-window.md#gradient-background) behind the content; `RiceWindowMaterial.Solid` gives the plain theme background. |
| `AnimateWindowBackground` | `false` | Lets the colors of `Gradient` windows drift slowly. |
| `FontFamily` | Avalonia's default | Font of the whole UI: a system font name (`"Cantarell"`) or a font the app ships (`"avares://MyApp/Assets/Fonts#Nunito"`). Falls back to Avalonia's default when it is not available. See [Font](theme-selector.md#font). |
| `AllowFontChoice` | `true` | Lets the user replace the font with any installed font (`FontSelector`, `ThemeDialog`). `false` always uses `FontFamily`. |
| `FollowSystemHighContrast` | `true` | Shows the High Contrast theme while the operating system asks for high contrast, whatever theme is chosen; the chosen theme comes back when it stops. |
| `StorageFolder` | `<ApplicationData>/<AppId>` | Folder Rice saves to: the theme and font (`rice.json`) and the dock layouts (`layouts/`). A portable app sets a folder beside itself, so nothing is written to the user's profile. |
| `ThemeStore` | `null` | An `IThemeStore` (`Load`, `Save`) that keeps the chosen theme and font somewhere else than in `rice.json`, e.g. in the browser's storage or with the user on a server. See [Where the choice is saved](theme-selector.md#where-the-choice-is-saved). |

`RiceAppInfo`:

| Property | Description |
|----------|-------------|
| `AppId` (required) | Settings folder name: the theme and font are saved to `<ApplicationData>/<AppId>/rice.json` (`~/.config/…` on Linux, `%APPDATA%\…` on Windows), unless `RiceOptions.StorageFolder` names another folder. |
| `Name` (required) | Window title and about dialog title. |
| `Author`, `Description` | Shown in the about dialog when set. |
| `Version` | Defaults to the entry assembly's informational version (without the `+commit` part). |
| `IconUri` | Asset URI of the window / about dialog icon, e.g. `avares://MyApp/Assets/icon.png`. |

## Themes

Built-in themes (`BuiltInThemes`): Ubuntu, Fedora, Manjaro, openSUSE, Nord, Solarized, Dracula, Gruvbox, Catppuccin,
Windows 11 and High Contrast – each with a light and a dark variant.

- **Light / dark** follows the system on startup. The title bar's light bulb button switches it for the session only
  (not saved). From code: `ThemeManager.Instance.ToggleVariant()`, or set `Application.RequestedThemeVariant`.
- **Theme**: `ThemeManager.Instance.CurrentTheme` (or `SetTheme("nord")`). It is saved when the app supports more than
  one theme. Let the user choose with the [ThemeSelector / ThemeDialog](theme-selector.md).
- **High contrast**: `BuiltInThemes.HighContrast` is black on white and white on black, every text color at least 7:1
  against its ground (WCAG 2.2 AAA), with strong borders and no color blobs. While the operating system asks for high
  contrast (`IsHighContrastRequested`), its colors are shown whatever theme is chosen (`ActiveTheme`); the choice
  itself (`CurrentTheme`) is kept and saved as before, and comes back when the system stops asking. Only the colors
  change: layout and fonts stay. Turn it off with `RiceOptions.FollowSystemHighContrast = false`.
- `ThemeManager.Instance` implements `INotifyPropertyChanged`: `CurrentTheme` notifies on every change, `IsDark` when
  it is switched with `ToggleVariant()` (for system changes use `Application.ActualThemeVariantChanged`).

Custom theme: a palette needs four colors (accent, background, surface, foreground); the others are derived and can be
overridden with `init` properties.

```csharp
var ocean = new RiceTheme("ocean", "Ocean",
    Light: new RicePalette(Color.Parse("#0077B6"), Color.Parse("#F4F8FB"), Colors.White, Color.Parse("#1B263B"))
    {
        TitleBarBackground = Color.Parse("#E1ECF4"),
    },
    Dark: new RicePalette(Color.Parse("#48CAE4"), Color.Parse("#0D1B2A"), Color.Parse("#1B263B"), Color.Parse("#E0E1DD")));

options.SupportedThemes = [ocean, .. BuiltInThemes.All];
```

`RicePalette` derived colors: `AccentForeground`, `SurfaceAlt`, `ForegroundMuted`, `Border`, `TitleBarBackground`,
`TitleBarForeground`, `Danger`, `DangerForeground`, `Success`, `SuccessForeground`, `Warning`, `WarningForeground`,
`Gradient1`, `Gradient2`, `Gradient3` (the blobs of [gradient windows](rice-window.md#gradient-background)).

## Brushes for your own controls

The current theme is exposed as resources; use them with `DynamicResource` so they follow theme and variant changes:

| Resource | Use |
|----------|-----|
| `RiceAccentBrush`, `RiceAccentForegroundBrush` | Accent color and the text on it |
| `RiceBackgroundBrush` | Window background |
| `RiceSurfaceBrush`, `RiceSurfaceAltBrush` | Panels, cards, alternate rows |
| `RiceForegroundBrush`, `RiceForegroundMutedBrush` | Text, secondary text |
| `RiceBorderBrush` | Separators and frames |
| `RiceTimelineRailBrush` | Line of the [timeline](rice-timeline.md); translucent, so it shows on gradient windows too |
| `RiceTitleBarBackgroundBrush`, `RiceTitleBarForegroundBrush`, `RiceTitleBarHoverBrush` | Chrome color for bars of your own; the title bar, side menu and activity bar blend into the window background |
| `RiceDangerBrush`, `RiceDangerForegroundBrush` | Destructive actions, errors, and the text on them |
| `RiceSuccessBrush`, `RiceSuccessForegroundBrush` | Success states and the text on them |
| `RiceWarningBrush`, `RiceWarningForegroundBrush` | Warnings and the text on them |
| `RiceSuccessTextBrush`, `RiceWarningTextBrush`, `RiceDangerTextBrush` | The same states as **text** on the window background or a surface: shifted until the contrast is at least 4.5 (WCAG AA) in every theme |
| `RiceOverlayBrush` | Translucent background color for layers over content (loading overlay) |
| `RiceWindowTranslucentBackgroundBrush` | Translucent window background for blurred windows (acrylic, mica) |
| `RiceBackdropBrush` | Dark translucent layer that dims the window behind a popup (command palette) |
| `RiceTrackBrush` | Recessed strips: tab strip, segmented control, property grid description |
| `RiceHoverBrush`, `RiceSelectedRowBrush` | Row under the pointer, selected row (lists, property grid, command palette) |
| `RiceTextHighlightBrush`, `RiceTextCurrentHighlightBrush` | Found text in a [Markdown view](rice-markdown.md) (`HighlightText`) and its current place |
| `RiceHoverStrongBrush` | Pressed state of flat buttons on any background (title bar buttons) |
| `RiceGradientChromeBrush`, `RiceGradientSurfaceBrush`, `RiceGradientBorderBrush` | Translucent chrome, surface and outline colors of [gradient windows](rice-window.md#gradient-background) |
| `RiceGradient1Color`, `RiceGradient2Color`, `RiceGradient3Color` | Colors (not brushes) of the blobs of [gradient windows](rice-window.md#gradient-background) |
| `RiceSkeletonBrush`, `RiceSkeletonHighlightBrush` | Loading placeholders and the band sweeping over them |
| `RiceDiffAddedBrush`, `RiceDiffRemovedBrush`, `RiceDiffAddedWordBrush`, `RiceDiffRemovedWordBrush`, `RiceDiffAddedMarkBrush`, `RiceDiffRemovedMarkBrush`, `RiceDiffEmptyBrush` | Added / removed lines and words of the [diff view](rice-diff.md) |
| `RiceCodeKeywordBrush`, `RiceCodeTypeBrush`, `RiceCodeStringBrush`, … (`RiceCode{Classification}Brush`), `RiceCodeErrorBrush`, `RiceCodeWarningBrush`, `RiceCodeInfoBrush`, `RiceCodeMatchBrush` | Syntax colors and decorations of the [code controls](rice-code-view.md) |
| `RiceSchedulerGridBrush`, `RiceSchedulerOffHoursBrush`, `RiceSchedulerTodayBrush`, `RiceSchedulerNowBrush`, `RiceSchedulerSelectionBrush`, `RiceSchedulerHolidayBrush` | Half hour lines, hours outside the working day, today, the current time, selected days and holidays of the [scheduler](rice-scheduler.md) and the [resource timeline](rice-resource-timeline.md) |
| `RiceTimelineHeaderBrush`, `RiceTimelineRowAltBrush`, `RiceTimelineOverlapBrush` | Header, every second row and crowded days of the [resource timeline](rice-resource-timeline.md) |
| `RiceOrgChartNodeBrush`, `RiceOrgChartNodeBorderBrush`, `RiceOrgChartLineBrush`, `RiceOrgChartDropBrush` | Cards, lines and the card under a dragged one of the [organization chart](rice-org-chart.md) |

```xml
<Border Background="{DynamicResource RiceSurfaceBrush}" BorderBrush="{DynamicResource RiceBorderBrush}" BorderThickness="1">
  <TextBlock Foreground="{DynamicResource RiceForegroundMutedBrush}" Text="Secondary text" />
</Border>
```

Standard Fluent controls (buttons, text boxes, …) are themed automatically. `Classes="accent"` on a `Button` gives the
accent colored button. Corner radii: `RiceButtonCornerRadius` (8) for buttons, toggle, repeat, drop down and split
buttons, Fluent's `ControlCornerRadius` (6) for the inputs; override them in the application's resources.

## Localization

Every user visible text of the library is in `RiceStrings`. Assign them at startup, before the first window opens:

```csharp
RiceStrings.About = "Névjegy";
RiceStrings.Close = "Bezárás";
RiceStrings.CollapseMenu = "Menü összecsukása";
RiceStrings.ChatPlaceholder = "Írj egy üzenetet…";
```
