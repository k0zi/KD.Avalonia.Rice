using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using KD.Avalonia.Rice.Dialogs;

namespace KD.Avalonia.Rice.Controls;

/// <summary>
/// Window shown while the application starts: the icon, name and version of <see cref="RiceWindow.AppInfo"/>.
/// While something loads (<see cref="Report(string?, double?)"/>, or the load task of <see cref="Run"/>) the bottom
/// shows the current step in small letters over a progress bar, indeterminate or 0–100 %.
/// </summary>
public partial class RiceSplashScreen : RiceWindow
{
    public static readonly StyledProperty<string?> StatusProperty =
        AvaloniaProperty.Register<RiceSplashScreen, string?>(nameof(Status));

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<RiceSplashScreen, double>(nameof(Progress),
            coerce: (_, value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 100));

    public static readonly StyledProperty<bool> IsIndeterminateProperty =
        AvaloniaProperty.Register<RiceSplashScreen, bool>(nameof(IsIndeterminate), true);

    public static readonly StyledProperty<bool> ShowProgressProperty =
        AvaloniaProperty.Register<RiceSplashScreen, bool>(nameof(ShowProgress));

    /// <summary>Default of <see cref="MinimumDuration"/>.</summary>
    public static readonly TimeSpan DefaultMinimumDuration = TimeSpan.FromSeconds(1.5);

    private readonly TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IClassicDesktopStyleApplicationLifetime? _lifetime;
    private bool _finished;

    public RiceSplashScreen()
    {
        InitializeComponent();
        UpdateAppInfo();
        UpdateProgress();
    }

    /// <summary>The step being loaded, shown in small letters above the progress bar.</summary>
    public string? Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    /// <summary>Progress 0–100, shown while <see cref="IsIndeterminate"/> is false.</summary>
    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    /// <summary>A sliding bar for steps of unknown length. Default true.</summary>
    public bool IsIndeterminate
    {
        get => GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    /// <summary>Shows the status text and the progress bar. <see cref="Report(string?, double?)"/> turns it on.</summary>
    public bool ShowProgress
    {
        get => GetValue(ShowProgressProperty);
        set => SetValue(ShowProgressProperty, value);
    }

    /// <summary>
    /// <see cref="Run"/> keeps the splash screen open at least this long, so a fast start does not just flash it.
    /// Default 1.5 s; <see cref="TimeSpan.Zero"/> closes it as soon as loading is done.
    /// </summary>
    public TimeSpan MinimumDuration { get; set; } = DefaultMinimumDuration;

    /// <summary>
    /// Shows <paramref name="status"/> and the progress bar: indeterminate when <paramref name="percent"/> is null,
    /// otherwise filled to <paramref name="percent"/> (0–100). Can be called from any thread.
    /// </summary>
    public void Report(string? status, double? percent = null)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Report(status, percent));
            return;
        }
        Status = status;
        IsIndeterminate = percent is null;
        if (percent is { } value)
            Progress = value;
        ShowProgress = true;
    }

    /// <summary>Changes only the filled part of the bar (0–100) and keeps the status text. Can be called from any thread.</summary>
    public void Report(double percent) => Report(Status, percent);

    /// <summary>
    /// Shows a splash screen, runs <paramref name="load"/> (if any) with it, then opens the window made by
    /// <paramref name="createMainWindow"/> as the main window of <paramref name="desktop"/> and closes the splash
    /// screen. Call it from <c>Application.OnFrameworkInitializationCompleted</c> instead of setting <c>MainWindow</c>.
    /// When loading fails, an error dialog shows the exception's message and the application shuts down with exit
    /// code 1; catch the exceptions in <paramref name="load"/> to handle them otherwise.
    /// </summary>
    /// <param name="desktop">The application lifetime; its <c>MainWindow</c> becomes the new window.</param>
    /// <param name="createMainWindow">Makes the main window once loading is done (on the UI thread).</param>
    /// <param name="load">
    /// The loading work; it reports its steps with <see cref="Report(string?, double?)"/>. Null shows only the name
    /// and version for <see cref="MinimumDuration"/>, without a progress bar. Run heavy synchronous work with
    /// <c>Task.Run</c>, so the progress bar keeps moving.
    /// </param>
    /// <param name="configure">Changes the splash screen before it is shown, e.g. <see cref="MinimumDuration"/>.</param>
    public static RiceSplashScreen Run(IClassicDesktopStyleApplicationLifetime desktop, Func<Window> createMainWindow,
        Func<RiceSplashScreen, Task>? load = null, Action<RiceSplashScreen>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(createMainWindow);
        return Start(desktop, _ => createMainWindow(),
            async splash =>
            {
                if (load is not null)
                    await load(splash);
                return true;
            },
            load is not null, configure);
    }

    /// <summary>
    /// Like <see cref="Run(IClassicDesktopStyleApplicationLifetime, Func{Window}, Func{RiceSplashScreen, Task}?, Action{RiceSplashScreen}?)"/>,
    /// but the result of <paramref name="load"/> is passed to <paramref name="createMainWindow"/> (e.g. the loaded
    /// settings or view model).
    /// </summary>
    public static RiceSplashScreen Run<T>(IClassicDesktopStyleApplicationLifetime desktop,
        Func<T, Window> createMainWindow, Func<RiceSplashScreen, Task<T>> load, Action<RiceSplashScreen>? configure = null) =>
        Start(desktop, createMainWindow, load, true, configure);

    private static RiceSplashScreen Start<T>(IClassicDesktopStyleApplicationLifetime desktop,
        Func<T, Window> createMainWindow, Func<RiceSplashScreen, Task<T>> load, bool showProgress,
        Action<RiceSplashScreen>? configure)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(createMainWindow);

        var splash = new RiceSplashScreen { ShowProgress = showProgress, _lifetime = desktop };
        configure?.Invoke(splash);
        splash.Show();
        _ = splash.RunAsync(createMainWindow, load);
        return splash;
    }

    private async Task RunAsync<T>(Func<T, Window> createMainWindow, Func<RiceSplashScreen, Task<T>> load)
    {
        var minimum = Task.Delay(MinimumDuration);
        await _opened.Task;
        // Let the splash screen draw its first frame before the loading starts.
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

        T result;
        try
        {
            result = await load(this);
            await minimum;
        }
        catch (Exception ex)
        {
            if (_finished)
                return;
            await RiceDialog.ShowErrorAsync(string.Format(CultureInfo.CurrentCulture, RiceStrings.SplashLoadFailed, ex.Message),
                AppInfo.Name, this);
            Finish();
            _lifetime?.Shutdown(1);
            return;
        }
        if (_finished)
            return;

        var window = createMainWindow(result);
        if (_lifetime is not null)
            _lifetime.MainWindow = window;
        window.Show();
        Finish();
    }

    private void Finish()
    {
        _finished = true;
        Close();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _opened.TrySetResult();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        // Closed by the user (e.g. Alt+F4) while loading: the main window will not open, so stop the application.
        if (!_finished && _lifetime is not null)
        {
            _finished = true;
            _lifetime.Shutdown();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AppInfoProperty)
            UpdateAppInfo();
        else if (change.Property == StatusProperty || change.Property == ProgressProperty
                 || change.Property == IsIndeterminateProperty || change.Property == ShowProgressProperty)
            UpdateProgress();
    }

    // AppInfo is set by the RiceWindow constructor, before the named parts exist.
    private void UpdateAppInfo()
    {
        if (NameText is null)
            return;
        var info = AppInfo;
        Title = info.Name;
        IconImage.Source = info.Icon;
        IconImage.IsVisible = info.Icon is not null;
        NameText.Text = info.Name;
        VersionText.Text = string.Format(CultureInfo.CurrentCulture, RiceStrings.SplashVersion, info.Version);
        VersionText.IsVisible = !string.IsNullOrWhiteSpace(info.Version);
    }

    private void UpdateProgress()
    {
        if (PART_ProgressPanel is null)
            return;
        PART_ProgressPanel.IsVisible = ShowProgress;
        PART_StatusText.Text = Status;
        PART_ProgressBar.IsIndeterminate = IsIndeterminate;
        PART_ProgressBar.Value = Progress;
    }
}
