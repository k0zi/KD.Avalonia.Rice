# ThemeSelector and ThemeDialog

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/theme-dialog-dark.png" />
  <img src="images/theme-dialog.png" alt="ThemeDialog" />
</picture>

## ThemeSelector

Lists the themes the app supports (`RiceOptions.SupportedThemes`) with light and dark color previews. Selecting one
switches the theme immediately and saves it (to `<ApplicationData>/<AppId>/rice.json`, i.e. `~/.config/<AppId>/rice.json` on Linux). It follows theme changes made
elsewhere, so several selectors can be open at once.

Embed it in your own settings page:

```xml
<StackPanel Spacing="12">
  <TextBlock FontWeight="SemiBold" Text="Appearance" />
  <rice:ThemeSelector />
</StackPanel>
```

It has no properties of its own; the list comes from `ThemeManager.Instance`. With a single supported theme there is
nothing to choose, so show the selector only when `ThemeManager.Instance.HasThemeChoice` is `true`.

## ThemeDialog

A modal `RiceWindow` containing a `ThemeSelector`, a [`FontSelector`](#font) (unless the app does not allow choosing
the font) and a close button. The title bar's gear button
(`ShowThemeSettingsButton="True"` on the `RiceWindow`) opens it; from code:

```csharp
await mainWindow.ShowThemeDialog();
// or
await new ThemeDialog().ShowDialog(owner);
```

The gear button is meant for the theme only – the app's own settings belong to your own settings view, which can open
the same dialog with `ShowThemeDialog()`.

## Without the UI

```csharp
var themes = ThemeManager.Instance;
themes.SetTheme("nord");                  // or themes.CurrentTheme = BuiltInThemes.Nord;
themes.ToggleVariant();                   // light <-> dark, for this session
themes.PropertyChanged += (_, e) => { };  // CurrentTheme / IsDark changes
```

Texts: `RiceStrings.Theme` (dialog title), `RiceStrings.Font` (font label), `RiceStrings.Close`.

## Font

The font of the whole user interface: every window takes it, every control inherits it. Controls with their own font,
like the code editor's monospace font, keep theirs.

### App default

`RiceOptions.FontFamily` is the app's font: the name of a system font, or a font the app ships. When it is null, or
the font is not available (a system font that is not installed), Avalonia's default font is used (`FontFamily.Default`,
e.g. Inter with `WithInterFont()`).

```csharp
.UseRice(options =>
{
    options.FontFamily = "Cantarell";   // used where installed, elsewhere Avalonia's default
});
```

A font the app ships: add the font files as `AvaloniaResource` and name the family after `#`:

```xml
<ItemGroup>
  <AvaloniaResource Include="Assets\Fonts\**" />
</ItemGroup>
```

```csharp
.UseRice(options =>
{
    options.FontFamily = "avares://MyApp/Assets/Fonts#Nunito";
    options.AllowFontChoice = false;    // the app's font only: no font setting for the user
});
```

A font collection registered with `ConfigureFonts` (`"fonts:MyApp#Nunito"`) works too.

### User choice

Unless `RiceOptions.AllowFontChoice` is `false`, the user can replace the font with any installed font family. The
choice is saved to `rice.json` next to the theme, and if that font is uninstalled later the app's default comes back.

`FontSelector` is a drop-down of the installed font families, each shown in its own font, headed by
"Default (‹the app's font›)". It is part of the `ThemeDialog`; embed it in your own settings view as well:

```xml
<rice:FontSelector />
```

It hides itself when the app does not allow choosing the font (`ThemeManager.Instance.HasFontChoice` is `false`).

From code:

```csharp
var themes = ThemeManager.Instance;
themes.SetFont("Noto Sans");      // saved; null goes back to the app's default
themes.SelectedFontName;          // the user's choice, null = default
themes.CurrentFontFamily;         // the font in use
themes.SystemFontNames;           // installed font families, sorted
```

`PropertyChanged` reports `SelectedFontName` and `CurrentFontFamily` changes. Text: `RiceStrings.DefaultFont`
(`"Default ({0})"`, `{0}` is the app's font).

## Where the choice is saved

In `rice.json` in the storage folder, unless `RiceOptions.ThemeStore` is set. A web app has no such file, and an app whose
users sign in may want to keep the choice with the user:

```csharp
public sealed class UserThemeStore(UserSettings settings) : IThemeStore
{
    public ThemeSettings Load() => new(settings.Theme, settings.Font); // null: not chosen

    public void Save(ThemeSettings chosen) => settings.SaveLater(chosen.ThemeId, chosen.FontFamily);
}

.UseRice(o => o.ThemeStore = new UserThemeStore(settings))
```

Both run on the UI thread, so they should not wait for a server: return what is known, and call
`ThemeManager.Instance.Reload()` when the settings arrive or another user signs in.
