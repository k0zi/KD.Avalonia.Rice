using Avalonia;
using Avalonia.Headless;
using KD.Avalonia.Rice;
using KD.Avalonia.Rice.Headless.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
// One application for the whole run: the ThemeManager is a process-wide singleton.
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]

namespace KD.Avalonia.Rice.Headless.Tests;

public sealed class TestApp : Application
{
    public override void Initialize() => Styles.Add(new RiceStyles());
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
