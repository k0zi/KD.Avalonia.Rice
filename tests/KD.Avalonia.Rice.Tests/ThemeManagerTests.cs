using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using KD.Avalonia.Rice.Options;
using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Tests;

public class ThemeManagerTests
{
    private static ResourceDictionary Brushes(ResourceDictionary resources, ThemeVariant variant) =>
        (ResourceDictionary)((ResourceDictionary)resources.MergedDictionaries.Single()).ThemeDictionaries[variant];

    [Fact]
    public void AttachesToSeveralStyleInstances()
    {
        // E.g. a second Application in the same process (headless tests) or RiceStyles added twice:
        // resource providers can have only one owner, so every attachment needs its own dictionaries.
        var first = new ResourceDictionary();
        var second = new ResourceDictionary();
        var firstFluent = new FluentTheme();
        var secondFluent = new FluentTheme();

        ThemeManager.Instance.Attach(first, firstFluent);
        ThemeManager.Instance.Attach(second, secondFluent);

        Assert.NotSame(first.MergedDictionaries.Single(), second.MergedDictionaries.Single());
        Assert.NotSame(firstFluent.Palettes[ThemeVariant.Light], secondFluent.Palettes[ThemeVariant.Light]);
        Assert.True(Brushes(second, ThemeVariant.Light).ContainsKey("RiceAccentBrush"));
    }

    [Fact]
    public void ThemeChangesReachEveryAttachment()
    {
        var first = new ResourceDictionary();
        var second = new ResourceDictionary();
        var firstFluent = new FluentTheme();
        var secondFluent = new FluentTheme();
        ThemeManager.Instance.Attach(first, firstFluent);
        ThemeManager.Instance.Attach(second, secondFluent);

        var original = ThemeManager.Instance.CurrentTheme;
        var other = ThemeManager.Instance.SupportedThemes.First(t => t != original);
        try
        {
            ThemeManager.Instance.SetTheme(other);

            foreach (var resources in new[] { first, second })
            {
                var accent = (SolidColorBrush)Brushes(resources, ThemeVariant.Light)["RiceAccentBrush"]!;
                Assert.Equal(other.Light.Accent, accent.Color);
            }

            Assert.Equal(other.Dark.Accent, secondFluent.Palettes[ThemeVariant.Dark].Accent);
        }
        finally
        {
            ThemeManager.Instance.SetTheme(original);
        }
    }

    [Fact]
    public void ProvidesTintedToastBrushesForEveryKind()
    {
        var resources = new ResourceDictionary();
        ThemeManager.Instance.Attach(resources, new FluentTheme());
        var brushes = Brushes(resources, ThemeVariant.Light);
        var palette = ThemeManager.Instance.CurrentTheme.Light;

        foreach (var (kind, color) in new[] { ("Info", palette.Accent), ("Success", palette.Success), ("Warning", palette.Warning), ("Error", palette.Danger) })
        {
            Assert.Equal(color, ((SolidColorBrush)brushes[$"RiceToast{kind}Brush"]!).Color);
            Assert.NotEqual(color, ((SolidColorBrush)brushes[$"RiceToast{kind}BackgroundBrush"]!).Color);
            Assert.True(brushes.ContainsKey($"RiceToast{kind}BorderBrush"));
        }
        Assert.Equal(palette.Success, ((SolidColorBrush)brushes["RiceSuccessBrush"]!).Color);
        Assert.Equal(palette.Warning, ((SolidColorBrush)brushes["RiceWarningBrush"]!).Color);
    }

    [Fact]
    public void GradientColorsComeFromThePaletteAndCanBeOverridden()
    {
        var accent = Color.Parse("#E95420");
        var palette = new RicePalette(accent, Colors.White, Colors.White, Colors.Black);
        // Pastels of the accent's hue that differ only in shade: softer and lighter on a light background.
        var hue = accent.ToHsl();
        foreach (var gradient in new[] { palette.Gradient1, palette.Gradient2, palette.Gradient3 })
        {
            var hsl = gradient.ToHsl();
            Assert.InRange(Math.Abs((hsl.H - hue.H + 540) % 360 - 180), 0, 3);
            Assert.True(hsl.S < hue.S);
            Assert.True(hsl.L > hue.L);
        }
        Assert.True(palette.Gradient2.ToHsl().L > palette.Gradient1.ToHsl().L);
        Assert.True(palette.Gradient3.ToHsl().L < palette.Gradient1.ToHsl().L);

        var colors = new ResourceDictionary();
        ThemeManager.ApplyBrushes(colors, palette with { Gradient2 = Colors.Teal });

        var blob = (Color)colors["RiceGradient2Color"]!;
        Assert.Equal((Colors.Teal.R, Colors.Teal.G, Colors.Teal.B), (blob.R, blob.G, blob.B));
        Assert.InRange(blob.A, (byte)1, (byte)0xFE);
    }

    // Fonts: the tests have no font manager, so availability comes from a list, and settings go to a temp file.

    private static ResourceDictionary RiceResources(ResourceDictionary resources) => (ResourceDictionary)resources.MergedDictionaries.Single();

    private static void WithFonts(string[] available, Action<string> test)
    {
        var manager = ThemeManager.Instance;
        var (options, theme, isAvailable) = (manager.Options, manager.CurrentTheme, manager.IsFontAvailable);
        var dir = Directory.CreateTempSubdirectory("rice-tests-");
        try
        {
            manager.IsFontAvailable = name => available.Contains(name, StringComparer.OrdinalIgnoreCase);
            test(Path.Combine(dir.FullName, "rice.json"));
        }
        finally
        {
            manager.IsFontAvailable = isAvailable;
            manager.Configure(options, new ThemeSettingsStore(Path.Combine(dir.FullName, "restore.json")));
            manager.SetTheme(theme);
            dir.Delete(recursive: true);
        }
    }

    private static void Configure(string path, string? appFont, bool allowChoice = true) =>
        ThemeManager.Instance.Configure(new RiceOptions { FontFamily = appFont, AllowFontChoice = allowChoice }, new ThemeSettingsStore(path));

    [Theory]
    [InlineData(new[] { "User Font", "App Font" }, "User Font")]
    [InlineData(new[] { "App Font" }, "App Font")]
    [InlineData(new string[0], null)]
    public void FontIsTheSavedOneThenTheAppDefaultThenAvalonias(string[] available, string? expected) => WithFonts(available, path =>
    {
        new ThemeSettingsStore(path).Save(new ThemeSettings(FontFamily: "User Font"));
        Configure(path, "App Font");
        var resources = new ResourceDictionary();
        var fluent = new FluentTheme();
        ThemeManager.Instance.Attach(resources, fluent);

        Assert.Equal("User Font", ThemeManager.Instance.SelectedFontName);
        if (expected is null)
        {
            // Not overridden: Fluent's own font applies.
            Assert.False(RiceResources(resources).ContainsKey(ThemeManager.FontResourceKey));
            Assert.True(fluent.TryGetResource(ThemeManager.FontResourceKey, null, out var fluentFont));
            Assert.Equal(fluentFont, ThemeManager.Instance.CurrentFontFamily);
        }
        else
        {
            Assert.Equal(expected, ((FontFamily)RiceResources(resources)[ThemeManager.FontResourceKey]!).Name);
            Assert.Equal(expected, ThemeManager.Instance.CurrentFontFamily.Name);
        }
    });

    [Fact]
    public void ALockedFontIgnoresTheSavedChoice() => WithFonts(["User Font", "Brand"], path =>
    {
        new ThemeSettingsStore(path).Save(new ThemeSettings(FontFamily: "User Font"));
        Configure(path, "Brand", allowChoice: false);
        var resources = new ResourceDictionary();
        ThemeManager.Instance.Attach(resources, new FluentTheme());

        Assert.False(ThemeManager.Instance.HasFontChoice);
        Assert.Null(ThemeManager.Instance.SelectedFontName);
        Assert.Equal("Brand", ((FontFamily)RiceResources(resources)[ThemeManager.FontResourceKey]!).Name);
        Assert.Throws<InvalidOperationException>(() => ThemeManager.Instance.SetFont("User Font"));
    });

    [Fact]
    public void SetFontReachesEveryAttachmentAndIsSaved() => WithFonts(["Picked"], path =>
    {
        Configure(path, appFont: null);
        var first = new ResourceDictionary();
        var second = new ResourceDictionary();
        ThemeManager.Instance.Attach(first, new FluentTheme());
        ThemeManager.Instance.Attach(second, new FluentTheme());
        var changed = new List<string?>();
        void OnChanged(object? s, System.ComponentModel.PropertyChangedEventArgs e) => changed.Add(e.PropertyName);
        ThemeManager.Instance.PropertyChanged += OnChanged;
        try
        {
            ThemeManager.Instance.SetFont("Picked");

            foreach (var resources in new[] { first, second })
                Assert.Equal("Picked", ((FontFamily)RiceResources(resources)[ThemeManager.FontResourceKey]!).Name);
            Assert.Contains(nameof(ThemeManager.CurrentFontFamily), changed);
            Assert.Equal("Picked", new ThemeSettingsStore(path).Load().FontFamily);

            // Saving the theme keeps the font, and back to the default font removes the resource again.
            var other = ThemeManager.Instance.SupportedThemes.First(t => t != ThemeManager.Instance.CurrentTheme);
            ThemeManager.Instance.SetTheme(other);
            Assert.Equal(new ThemeSettings(other.Id, "Picked"), new ThemeSettingsStore(path).Load());

            ThemeManager.Instance.SetFont(null);
            Assert.False(RiceResources(first).ContainsKey(ThemeManager.FontResourceKey));
            Assert.Equal(new ThemeSettings(other.Id, null), new ThemeSettingsStore(path).Load());
        }
        finally
        {
            ThemeManager.Instance.PropertyChanged -= OnChanged;
        }
    });

    [Fact]
    public void SettingsFilesWithOnlyAThemeStillLoad()
    {
        var dir = Directory.CreateTempSubdirectory("rice-tests-");
        try
        {
            var path = Path.Combine(dir.FullName, "rice.json");
            File.WriteAllText(path, """{ "themeId": "nord" }""");
            Assert.Equal(new ThemeSettings("nord"), new ThemeSettingsStore(path).Load());
            Assert.Equal(new ThemeSettings(), new ThemeSettingsStore(Path.Combine(dir.FullName, "missing.json")).Load());
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    // High contrast: the built-in theme reads at WCAG 2.2 AAA, and the system's request switches to it for a while.

    public static TheoryData<string> Variants => ["light", "dark"];

    [Theory]
    [MemberData(nameof(Variants))]
    public void High_contrast_text_reads_at_aaa_and_borders_stand_out(string variant)
    {
        var p = variant == "dark" ? BuiltInThemes.HighContrast.Dark : BuiltInThemes.HighContrast.Light;
        var text = new (string Name, Color Fore, Color Back)[]
        {
            ("text on the background", p.Foreground, p.Background),
            ("text on a surface", p.Foreground, p.Surface),
            ("text on the alternate surface", p.Foreground, p.SurfaceAlt),
            ("muted text on the background", p.ForegroundMuted, p.Background),
            ("muted text on a surface", p.ForegroundMuted, p.Surface),
            ("text on the accent", p.AccentForeground, p.Accent),
            ("the accent as text", p.Accent, p.Background),
            ("chrome text", p.TitleBarForeground, p.TitleBarBackground),
            ("text on danger", p.DangerForeground, p.Danger),
            ("danger as text", p.Danger, p.Background),
            ("text on success", p.SuccessForeground, p.Success),
            ("success as text", p.Success, p.Background),
            ("text on warning", p.WarningForeground, p.Warning),
            ("warning as text", p.Warning, p.Background),
        };
        foreach (var (name, fore, back) in text)
            Assert.True(ColorMath.ContrastRatio(fore, back) >= 7, $"{variant}: {name} is {ColorMath.ContrastRatio(fore, back):0.00}:1");
        Assert.True(ColorMath.ContrastRatio(p.Border, p.Background) >= 3);
        // No color blobs behind the windows.
        Assert.All(new[] { p.Gradient1, p.Gradient2, p.Gradient3 }, c => Assert.Equal(p.Background, c));
        Assert.Contains(BuiltInThemes.HighContrast, BuiltInThemes.All);
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void High_contrast_code_colors_read_at_aaa_on_the_code_background(string variant)
    {
        var p = variant == "dark" ? BuiltInThemes.HighContrast.Dark : BuiltInThemes.HighContrast.Light;
        var resources = new ResourceDictionary();
        ThemeManager.ApplyBrushes(resources, p);
        var background = ((ISolidColorBrush)resources["RiceMarkdownCodeBrush"]!).Color;
        var match = ((ISolidColorBrush)resources["RiceCodeMatchBrush"]!).Color;
        var names = new[]
        {
            "Keyword", "Type", "String", "Number", "Comment", "Operator", "Tag", "Attribute", "Preprocessor", "Method",
            "Parameter", "Variable", "Field", "Property", "Namespace", "Constant", "Excluded",
        };
        foreach (var name in names)
        {
            var color = ((ISolidColorBrush)resources[$"RiceCode{name}Brush"]!).Color;
            Assert.True(ColorMath.ContrastRatio(color, background) >= 7, $"{variant}: {name} is {ColorMath.ContrastRatio(color, background):0.00}:1");
            // A search hit behind the text keeps it readable.
            Assert.True(ColorMath.ContrastRatio(color, match) >= 4.5, $"{variant}: {name} on a hit is {ColorMath.ContrastRatio(color, match):0.00}:1");
        }
        Assert.True(ColorMath.ContrastRatio(((ISolidColorBrush)resources["RiceCodeErrorBrush"]!).Color, background) >= 3);
    }

    [Fact]
    public void Contrast_ratio_follows_wcag()
    {
        Assert.Equal(21, ColorMath.ContrastRatio(Colors.Black, Colors.White), 3);
        Assert.Equal(1, ColorMath.ContrastRatio(Colors.Teal, Colors.Teal), 3);
        // #767676 on white is the classic 4.54:1.
        Assert.Equal(4.54, ColorMath.ContrastRatio(Color.Parse("#767676"), Colors.White), 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_systems_high_contrast_request_shows_the_high_contrast_colors_for_a_while(bool follow)
    {
        var manager = ThemeManager.Instance;
        var (options, theme) = (manager.Options, manager.CurrentTheme);
        var dir = Directory.CreateTempSubdirectory("rice-tests-");
        var path = Path.Combine(dir.FullName, "rice.json");
        try
        {
            manager.Configure(new RiceOptions { SupportedThemes = [BuiltInThemes.Nord, BuiltInThemes.Dracula], FollowSystemHighContrast = follow },
                new ThemeSettingsStore(path));
            manager.SetTheme(BuiltInThemes.Dracula);
            var resources = new ResourceDictionary();
            manager.Attach(resources, new FluentTheme());
            Color Accent() => ((SolidColorBrush)Brushes(resources, ThemeVariant.Dark)["RiceAccentBrush"]!).Color;

            manager.SetSystemHighContrast(true);

            Assert.True(manager.IsHighContrastRequested);
            // Shown even though the app does not list it among its themes; the choice stays the user's.
            Assert.Equal(follow ? BuiltInThemes.HighContrast : BuiltInThemes.Dracula, manager.ActiveTheme);
            Assert.Equal(follow ? BuiltInThemes.HighContrast.Dark.Accent : BuiltInThemes.Dracula.Dark.Accent, Accent());
            Assert.Equal(BuiltInThemes.Dracula, manager.CurrentTheme);
            Assert.Equal("dracula", new ThemeSettingsStore(path).Load().ThemeId);

            manager.SetSystemHighContrast(false);

            Assert.Equal(BuiltInThemes.Dracula, manager.ActiveTheme);
            Assert.Equal(BuiltInThemes.Dracula.Dark.Accent, Accent());
        }
        finally
        {
            manager.SetSystemHighContrast(false);
            manager.Configure(options, new ThemeSettingsStore(Path.Combine(dir.FullName, "restore.json")));
            manager.SetTheme(theme);
            dir.Delete(recursive: true);
        }
    }

    private sealed class MemoryStore : IThemeStore
    {
        public ThemeSettings Settings { get; set; } = new();

        public ThemeSettings Load() => Settings;

        public void Save(ThemeSettings settings) => Settings = settings;
    }

    [Fact]
    public void The_choice_is_kept_in_the_apps_own_store()
    {
        WithFonts([], _ =>
        {
            var manager = ThemeManager.Instance;
            var store = new MemoryStore { Settings = new ThemeSettings("nord") };
            var folder = Path.Combine(Path.GetTempPath(), $"rice-unused-{Guid.NewGuid():N}");
            manager.Configure(new RiceOptions { ThemeStore = store, StorageFolder = folder });
            Assert.Equal("nord", manager.CurrentTheme.Id);

            manager.SetTheme("dracula");
            Assert.Equal("dracula", store.Settings.ThemeId);
            Assert.False(Directory.Exists(folder));

            // E.g. another user signed in.
            store.Settings = new ThemeSettings("nord");
            manager.Reload();
            Assert.Equal("nord", manager.CurrentTheme.Id);
        });
    }

    [Fact]
    public void State_colors_can_be_read_as_text_in_every_theme()
    {
        foreach (var theme in BuiltInThemes.All)
            foreach (var p in new[] { theme.Light, theme.Dark })
                foreach (var color in new[] { p.Success, p.Warning, p.Danger })
                {
                    var text = ColorMath.Readable(color, p.Foreground, p.Background, p.Surface);
                    Assert.True(ColorMath.ContrastRatio(text, p.Background) >= 4.5 && ColorMath.ContrastRatio(text, p.Surface) >= 4.5, $"{theme.Id}: {color} {text}");
                }
    }
}
