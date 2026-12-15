# RiceSplashScreen

Window shown while the application starts: the app icon, name and version from `RiceOptions.AppInfo` on the
gradient background of [`RiceWindow`](rice-window.md), without a title bar. When a loading task is given, the bottom
of the window shows the current step in small letters over a [`RiceProgressBar`](rice-progress-bar.md), sliding
(indeterminate) or filled 0–100 %. When loading is done the main window opens and the splash screen closes.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/splash-screen-dark.png" />
  <img src="images/splash-screen.png" alt="RiceSplashScreen with a loading step" width="480" />
</picture>

## At startup

Call `RiceSplashScreen.Run` in `OnFrameworkInitializationCompleted` instead of setting `desktop.MainWindow`:

```csharp
using KD.Avalonia.Rice.Controls;

public override void OnFrameworkInitializationCompleted()
{
    if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        RiceSplashScreen.Run(desktop, () => new MainWindow(), LoadAsync);
    base.OnFrameworkInitializationCompleted();
}

private static async Task LoadAsync(RiceSplashScreen splash)
{
    splash.Report("Reading settings…");              // sliding bar
    await Settings.LoadAsync();

    var modules = Modules.All;
    for (var i = 0; i < modules.Count; i++)
    {
        splash.Report($"Loading {modules[i].Name}…", i * 100.0 / modules.Count);   // 0–100 %
        await modules[i].InitializeAsync();
    }
}
```

Only the name and version, without loading (the bottom stays empty, the window closes after `MinimumDuration`):

```csharp
RiceSplashScreen.Run(desktop, () => new MainWindow());
```

The loading result can be passed to the main window:

```csharp
RiceSplashScreen.Run(desktop, settings => new MainWindow(settings), async splash =>
{
    splash.Report("Reading settings…");
    return await Settings.LoadAsync();
});
```

What `Run` does:

1. Shows the splash screen at the center of the screen.
2. Waits until it has been drawn, then runs the loading task.
3. Waits until `MinimumDuration` (default 1.5 s) has passed since the start, so a fast start does not just flash it.
4. Makes the main window, sets it as `desktop.MainWindow`, shows it and closes the splash screen.

If the loading task throws, an error dialog shows the message (`RiceStrings.SplashLoadFailed`) and the application
shuts down with exit code 1. Catch the exceptions in the loading task to handle them otherwise (e.g. go on with default
settings). If the user closes the splash screen (Alt+F4) while loading, the application shuts down.

The last parameter changes the splash screen before it is shown:

```csharp
RiceSplashScreen.Run(desktop, () => new MainWindow(), LoadAsync, splash =>
{
    splash.MinimumDuration = TimeSpan.Zero;
    splash.Width = 560;
});
```

## Reporting progress

| Call | Effect |
|------|--------|
| `Report("Loading plugins…")` | Status text, sliding (indeterminate) bar. |
| `Report("Loading plugins…", 40)` | Status text, bar filled to 40 %. |
| `Report(75)` | Keeps the status text, bar filled to 75 %. |

`Report` can be called from any thread (from `Task.Run` too); it moves to the UI thread itself. The first call shows
the status line and the bar. Heavy synchronous work on the UI thread freezes the bar, so run it with `Task.Run`:

```csharp
splash.Report("Building the search index…");
await Task.Run(() => index.Build(progress: p => splash.Report(p)));
```

## Without `Run`

The splash screen is a window, so it can be shown and closed by hand too, e.g. during a long operation later:

```csharp
var splash = new RiceSplashScreen();
splash.Show();
try
{
    splash.Report("Synchronizing projects…");
    await SyncAsync();
}
finally
{
    splash.Close();
}
```

## Properties

| Property | Default | Description |
|----------|---------|-------------|
| `AppInfo` | `RiceOptions.AppInfo` | Icon (`Icon`), name (`Name`) and version (`Version`) shown; the icon is hidden when there is none. |
| `Status` | `null` | The current step, in small letters above the bar. |
| `Progress` | `0` | Filled part of the bar, 0–100. |
| `IsIndeterminate` | `true` | Sliding bar instead of `Progress`. |
| `ShowProgress` | `false` | Shows the status line and the bar. `Report` and `Run` with a loading task turn it on. |
| `MinimumDuration` | 1.5 s | Shortest time `Run` keeps the splash screen open. |
| `Width`, `Height` | 480 × 300 | Size of the window. |

The window properties of `RiceWindow` apply too (`CornerRadius`, `Material`, `IsBackgroundAnimated`).

## Localization

`RiceStrings.SplashVersion` (`"Version {0}"`) and `RiceStrings.SplashLoadFailed` (the error dialog's text, `{0}` is the
exception's message).
