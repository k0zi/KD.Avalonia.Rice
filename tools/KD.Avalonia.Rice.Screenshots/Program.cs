using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Controls.AiChat;
using KD.Avalonia.Rice.Controls.OrgCharts;
using KD.Avalonia.Rice.Controls.Scheduling;
using KD.Avalonia.Rice.Demo;
using KD.Avalonia.Rice.Dialogs;
using KD.Avalonia.Rice.Notifications;
using KD.Avalonia.Rice.Options;
using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Screenshots;

/// <summary>
/// Opens the demo window headless, selects every page of the side menu and saves it as a PNG.
/// Usage: dotnet run --project tools/KD.Avalonia.Rice.Screenshots [-- output folder [file …]] (default: docs/images, all).
/// With file names (e.g. "scheduler dialog-overlay") only those of <see cref="Pages"/> and <see cref="Scenes"/> are saved.
/// </summary>
internal static class Program
{
    // Side menu item name -> file name.
    private static readonly (string Item, string File)[] Pages =
    [
        ("HomeItem", "home"),
        ("CardItem", "card"),
        ("GroupBoxItem", "group-box"),
        ("ChatItem", "chat"),
        ("ProgressItem", "progress"),
        ("UmlItem", "uml"),
        ("MarkdownItem", "markdown"),
        ("ChartsItem", "charts"),
        ("DialogsItem", "dialogs"),
        ("ToastsItem", "toasts"),
        ("FeedbackItem", "feedback"),
        ("NavigationItem", "navigation"),
        ("ActivityBarItem", "activity-bar"),
        ("RibbonItem", "ribbon"),
        ("PropertyGridItem", "property-grid"),
        ("CommandPaletteItem", "command-palette"),
        ("TimelineItem", "timeline"),
        ("KanbanItem", "kanban"),
        ("CodeEditorItem", "code-editor"),
        ("CodeViewItem", "code-view"),
        ("DockLayoutItem", "dock-layout"),
        ("SchedulerItem", "scheduler"),
        ("ResourceTimelineItem", "resource-timeline"),
        ("OrgChartItem", "org-chart"),
        ("PivotGridItem", "pivot-grid"),
        ("DiffItem", "diff"),
    ];

    // Pages after a few steps: file name, side menu item and the steps.
    private static readonly (string File, string Item, Action<MainWindow> Steps)[] Scenes =
    [
        ("dialog-overlay", "DialogsItem", window => _ = RiceDialog.ShowAsync(new DialogOptions
        {
            Title = "Delete files",
            Message = "Delete the selected files? They are moved to the trash.",
            Icon = DialogIcon.Question,
            Presentation = DialogPresentation.Overlay,
            Buttons = DialogButtons.YesNoCancel.ToButtons(),
        }, window)),
        ("scheduler-year", "SchedulerItem", window =>
        {
            var scheduler = Find<RiceScheduler>(window);
            scheduler.ViewMode = SchedulerViewMode.Year;
            scheduler.SelectedRange = new SchedulerRange(DateTime.Today.AddDays(2), DateTime.Today.AddDays(9), true);
        }),
        ("resource-timeline-quarter", "ResourceTimelineItem", window => Find<RiceResourceTimeline>(window).Scale = TimelineScale.Quarter),
        ("org-chart-horizontal", "OrgChartItem", window =>
        {
            window.GetVisualDescendants().OfType<RiceSegmentedControl>().First(c => c.Name == "OrientationSwitch").SelectedIndex = 1;
            Settle();
            Find<RiceOrgChart>(window).ZoomToFit();
        }),
    ];

    // Themes shown side by side on the home page, light and dark.
    private static readonly RiceTheme[] GalleryThemes =
        [BuiltInThemes.Ubuntu, BuiltInThemes.Fedora, BuiltInThemes.Nord, BuiltInThemes.Dracula,
         BuiltInThemes.Gruvbox, BuiltInThemes.Catppuccin, BuiltInThemes.Windows11, BuiltInThemes.HighContrast];

    public static int Main(string[] args)
    {
        var output = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(FindRepoRoot(), "docs", "images"));
        Directory.CreateDirectory(output);
        var files = args.Skip(1).ToHashSet();
        bool Wanted(string file) => files.Count == 0 || files.Contains(file);

        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont()
            .UseRice(options =>
            {
                // Own app id, so the theme saved by the demo is not used (and not overwritten).
                options.AppInfo = new RiceAppInfo { AppId = "kd-rice-screenshots", Name = "Rice Demo", Author = "k0zi" };
                options.SupportedThemes = BuiltInThemes.All;
                options.DefaultThemeId = BuiltInThemes.Ubuntu.Id;
            })
            .SetupWithoutStarting();

        var app = Application.Current!;
        ThemeManager.Instance.SetTheme(BuiltInThemes.Ubuntu);

        var window = Open("HomeItem");
        var menu = window.FindControl<RiceSideMenu>("SideMenu")!;
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            app.RequestedThemeVariant = variant;
            var suffix = variant == ThemeVariant.Dark ? "-dark" : "";
            foreach (var (item, file) in Pages.Where(p => Wanted(p.File)))
            {
                menu.SelectedItem = window.FindControl<RiceSideMenuItem>(item);
                Settle();
                Save(window, Path.Combine(output, file + suffix + ".png"));
            }
            foreach (var (file, item, steps) in Scenes.Where(s => Wanted(s.File)))
            {
                var scene = Open(item);
                steps(scene);
                Settle();
                Save(scene, Path.Combine(output, file + suffix + ".png"));
                scene.Close();
            }
            if (files.Count > 0)
                continue;
            CaptureOverlays(output, suffix);
            CaptureAiChat(output, suffix);
        }

        if (files.Count > 0)
        {
            window.Close();
            return 0;
        }

        menu.SelectedItem = window.FindControl<RiceSideMenuItem>("HomeItem");
        foreach (var theme in GalleryThemes)
        {
            ThemeManager.Instance.SetTheme(theme);
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                app.RequestedThemeVariant = variant;
                Settle();
                Save(window, Path.Combine(output, $"theme-{theme.Id}-{(variant == ThemeVariant.Dark ? "dark" : "light")}.png"));
            }
        }

        window.Close();
        return 0;
    }

    // Things that only show up on a click or further down a page: toasts, the command palette, dialogs, the splash
    // screen, the collapsed and the icon only menu, the loading overlay and the skeleton. Each gets a fresh window.
    private static void CaptureOverlays(string output, string suffix)
    {
        var window = Open("ToastsItem");
        RiceToast.ShowInfo("3 files were moved to the trash.", "Deleted", new ToastAction("Undo", () => { }), window);
        RiceToast.ShowSuccess("report.md was saved.", owner: window);
        RiceToast.ShowWarning("Less than 1 GB is free on /home.", "Low disk space", owner: window);
        RiceToast.ShowError("The server did not respond.", "Upload failed", owner: window);
        Settle();
        Save(window, Path.Combine(output, "toasts-shown" + suffix + ".png"));
        window.Close();

        window = Open("CommandPaletteItem");
        window.ShowCommandPalette();
        Settle();
        Save(window, Path.Combine(output, "command-palette-open" + suffix + ".png"));
        window.Close();

        window = Open("DialogsItem");
        _ = RiceDialog.ShowAsync("Delete the selected files? They are moved to the trash.", DialogIcon.Question,
            DialogButtons.YesNoCancel, "Delete files", window);
        Settle();
        var dialog = window.OwnedWindows.FirstOrDefault() ?? throw new InvalidOperationException("The dialog did not open.");
        Save(dialog, Path.Combine(output, "dialog" + suffix + ".png"));
        dialog.Close();
        window.Close();

        window = Open("HomeItem");
        _ = window.ShowThemeDialog();
        Settle();
        dialog = window.OwnedWindows.FirstOrDefault() ?? throw new InvalidOperationException("The theme dialog did not open.");
        Save(dialog, Path.Combine(output, "theme-dialog" + suffix + ".png"));
        dialog.Close();
        window.Close();

        var splash = new RiceSplashScreen
        {
            AppInfo = new RiceAppInfo
            {
                AppId = "kd-rice-screenshots", Name = "Rice Demo", Version = "26.12.42",
                IconUri = "avares://KD.Avalonia.Rice.Demo/Assets/icon.png",
            },
        };
        splash.Show();
        splash.Report("Loading charts…", 40);
        Settle();
        Save(splash, Path.Combine(output, "splash-screen" + suffix + ".png"));
        splash.Close();

        window = Open("HomeItem");
        window.FindControl<RiceSideMenu>("SideMenu")!.IsCollapsed = true;
        Settle();
        Save(window, Path.Combine(output, "side-menu-collapsed" + suffix + ".png"));
        window.Close();

        CaptureIconOnlyMenu(output, suffix);

        // Further down on their pages: scrolled into view.
        window = Open("ProgressItem");
        window.GetVisualDescendants().OfType<RiceLoadingOverlay>().First().IsActive = true;
        ScrollTo(window, "Loading overlay");
        Save(window, Path.Combine(output, "loading-overlay" + suffix + ".png"));
        window.Close();

        window = Open("FeedbackItem");
        ScrollTo(window, "Skeleton");
        Save(window, Path.Combine(output, "skeleton" + suffix + ".png"));
        window.Close();
    }

    // The icon only side menu with the sub items of "Containers" open in their flyout.
    private static void CaptureIconOnlyMenu(string output, string suffix)
    {
        var window = Open("CardItem");
        EnablePopups(window);
        var menu = window.FindControl<RiceSideMenu>("SideMenu")!;
        menu.IsIconOnly = true;
        Settle();
        var parent = menu.Items.OfType<RiceSideMenuItem>().First(i => Equals(i.Header, "Containers"));
        var point = parent.TranslatePoint(new Point(20, 20), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Settle();
        Save(window, Path.Combine(output, "side-menu-icon-only" + suffix + ".png"));
        window.Close();
    }

    // The headless platform has no popup windows, popups go to a layer of the window's VisualLayerManager. Only
    // Avalonia's own windows turn that layer on; the property is internal, RiceWindow does not need it on a desktop.
    private static void EnablePopups(Window window)
    {
        var property = typeof(VisualLayerManager).GetProperty("EnablePopupOverlayLayer",
                           BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                       ?? throw new InvalidOperationException("VisualLayerManager.EnablePopupOverlayLayer is gone.");
        foreach (var manager in window.GetVisualDescendants().OfType<VisualLayerManager>())
            property.SetValue(manager, true);
    }

    // The AI chat: the welcome screen, a conversation with an open permission question, and the "/" list.
    private static void CaptureAiChat(string output, string suffix)
    {
        var window = Open("AiChatItem");
        Save(window, Path.Combine(output, "ai-chat-welcome" + suffix + ".png"));

        var chat = window.GetVisualDescendants().OfType<RiceAiChat>().First();
        var messages = new System.Collections.ObjectModel.ObservableCollection<RiceAiMessage>();
        chat.ItemsSource = messages;

        messages.Add(new RiceAiMessage(RiceAiRole.User, "What does RiceDiffView use to compare two texts?"));
        var first = RiceAiMessage.StartAssistant("Rice Large");
        messages.Add(first);
        first.AppendThinking("They ask about the diff view; it uses the Myers algorithm.");
        first.EndThinking(TimeSpan.FromSeconds(3));
        first.AppendText("""
            It uses the **Myers diff algorithm** (the one of `git diff`): the shortest edit script between the lines,
            then a second pass that marks the changed *words* inside the changed lines.
            """);
        first.Complete(new RiceAiUsage(1840, 96, 0.0042m));
        first.Feedback = RiceAiFeedback.Good;

        var prompt = new RiceAiMessage(RiceAiRole.User, "Add a splash screen to @src/App.axaml.cs");
        prompt.Attachments.Add(new RiceAiAttachment { Name = "splash-mockup.png", MimeType = "image/png" });
        messages.Add(prompt);
        var answer = RiceAiMessage.StartAssistant("Rice Large");
        messages.Add(answer);
        answer.AppendThinking("Open the file, replace the main window assignment with RiceSplashScreen.Run.");
        answer.EndThinking(TimeSpan.FromSeconds(8));
        answer.AppendText("I'll look at `src/App.axaml.cs` first.");
        var read = answer.AddToolCall("read_file", "Read src/App.axaml.cs", """{ "path": "src/App.axaml.cs" }""",
            Material.Icons.MaterialIconKind.FileEyeOutline);
        read.Complete("public override void OnFrameworkInitializationCompleted() { … }");
        answer.AppendText("The window is opened directly. I'll show a splash screen while the app loads.");
        var edit = answer.AddToolCall("edit_file", "Edit src/App.axaml.cs", null, Material.Icons.MaterialIconKind.FileEditOutline);
        edit.SetDiff("src/App.axaml.cs",
            "if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)\n    desktop.MainWindow = new MainWindow();\n",
            "if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)\n    RiceSplashScreen.Run(desktop, () => new MainWindow(), LoadAsync);\n");
        edit.IsExpanded = true;
        _ = answer.RequestPermissionAsync("Edit src/App.axaml.cs?", "Replace lines 14-15 (1 line changed)", toolCall: edit);
        chat.IsBusy = true;
        chat.ContextUsage = 0.34;
        Settle();
        chat.ScrollToEnd();
        Settle();
        Save(window, Path.Combine(output, "ai-chat" + suffix + ".png"));

        // The "/" list over the prompt box.
        answer.Cancel();
        chat.IsBusy = false;
        var box = chat.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "PART_TextBox");
        box.Focus();
        chat.Text = "/";
        box.CaretIndex = 1;
        Settle();
        Save(window, Path.Combine(output, "ai-chat-commands" + suffix + ".png"));
        window.Close();
    }

    private static void ScrollTo(Window window, string groupBoxHeader)
    {
        window.GetVisualDescendants().OfType<RiceGroupBox>().First(g => Equals(g.Header, groupBoxHeader)).BringIntoView();
        Settle();
    }

    private static T Find<T>(Window window) where T : Control => window.GetVisualDescendants().OfType<T>().First();

    private static MainWindow Open(string item)
    {
        var window = new MainWindow { Width = 1200, Height = 760 };
        window.Show();
        window.FindControl<RiceSideMenu>("SideMenu")!.SelectedItem = window.FindControl<RiceSideMenuItem>(item);
        Settle();
        return window;
    }

    // Lets layout, bindings and load animations finish (the render timer drives the animations).
    private static void Settle()
    {
        var end = DateTime.UtcNow.AddSeconds(1.5);
        while (DateTime.UtcNow < end)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(16);
        }
        Dispatcher.UIThread.RunJobs();
    }

    private static void Save(Window window, string path)
    {
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        frame.Save(path, PngBitmapEncoderOptions.Default);
        Console.WriteLine(path);
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "KD.Avalonia.Rice.slnx")))
                return dir.FullName;
        return Directory.GetCurrentDirectory();
    }
}
