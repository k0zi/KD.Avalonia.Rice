using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Demo;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // The splash screen shows the name and version while the (simulated) loading runs, then opens the main window.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            RiceSplashScreen.Run(desktop, () => new MainWindow(), LoadAsync);
        base.OnFrameworkInitializationCompleted();
    }

    private static async Task LoadAsync(RiceSplashScreen splash)
    {
        // Steps of unknown length: sliding bar.
        splash.Report("Reading settings…");
        await Task.Delay(600);

        // Steps that can be counted: 0–100 %.
        string[] modules = ["charts", "diagrams", "markdown", "scheduler", "dock layout"];
        for (var i = 0; i < modules.Length; i++)
        {
            splash.Report($"Loading {modules[i]}…", i * 100.0 / modules.Length);
            await Task.Delay(250);
        }
        splash.Report("Ready", 100);
    }
}
