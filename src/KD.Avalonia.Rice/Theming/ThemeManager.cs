using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using KD.Avalonia.Rice.Options;

namespace KD.Avalonia.Rice.Theming;

/// <summary>
/// Owns the active <see cref="RiceTheme"/>, the light/dark variant and the user interface font of the application.
/// The theme choice is persisted when the app supports more than one theme, the font choice when
/// <see cref="RiceOptions.AllowFontChoice"/> is set; the light/dark choice always starts from the system default and
/// is never persisted.
/// </summary>
public sealed class ThemeManager : INotifyPropertyChanged
{
    private static readonly string[] AccentForegroundKeys =
    [
        "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed",
        "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver", "ToggleButtonForegroundCheckedPressed",
        "CheckBoxCheckGlyphForegroundChecked", "CheckBoxCheckGlyphForegroundCheckedPointerOver", "CheckBoxCheckGlyphForegroundCheckedPressed",
        "RadioButtonCheckGlyphFill", "RadioButtonCheckGlyphFillPointerOver", "RadioButtonCheckGlyphFillPressed",
        "ToggleSwitchKnobFillOn", "ToggleSwitchKnobFillOnPointerOver", "ToggleSwitchKnobFillOnPressed",
    ];

    // A resource provider can have only one owner, so every RiceStyles instance (e.g. one per Application,
    // as in headless tests) gets its own brushes and palettes. Keyed weakly by its brushes dictionary, so an
    // attachment lives exactly as long as the styles that merged it.
    private readonly ConditionalWeakTable<ResourceDictionary, Attachment> _attachments = new();
    // Fluent's (and RiceWindow's) font resource: windows take their font from it, and every control inherits it.
    internal const string FontResourceKey = "ContentControlThemeFontFamily";

    private IThemeStore? _store;
    private ThemeSettings _settings = new();
    private RiceTheme _currentTheme;
    private string? _selectedFontName;
    private FontFamily? _resolvedFont;
    private bool _isFontResolved;
    private IReadOnlyList<string>? _systemFontNames;
    private FontFamily? _fluentFont;

    public static ThemeManager Instance { get; } = new();

    private ThemeManager() => _currentTheme = Options.SupportedThemes[0];

    public event PropertyChangedEventHandler? PropertyChanged;

    public RiceOptions Options { get; private set; } = new();

    public IReadOnlyList<RiceTheme> SupportedThemes => Options.SupportedThemes;

    /// <summary>True when the user can choose between more than one theme.</summary>
    public bool HasThemeChoice => SupportedThemes.Count > 1;

    public RiceTheme CurrentTheme
    {
        get => _currentTheme;
        set => SetTheme(value);
    }

    /// <summary>True while the operating system asks for high contrast.</summary>
    public bool IsHighContrastRequested { get; private set; }

    /// <summary>
    /// The theme whose colors are shown: <see cref="BuiltInThemes.HighContrast"/> while the system asks for high
    /// contrast and <see cref="RiceOptions.FollowSystemHighContrast"/> is set, else <see cref="CurrentTheme"/>. The
    /// choice saved is always <see cref="CurrentTheme"/>.
    /// </summary>
    public RiceTheme ActiveTheme =>
        IsHighContrastRequested && Options.FollowSystemHighContrast ? BuiltInThemes.HighContrast : _currentTheme;

    public bool IsDark => Application.Current?.ActualThemeVariant == ThemeVariant.Dark;

    /// <summary>True when the user can replace the font (<see cref="RiceOptions.AllowFontChoice"/>).</summary>
    public bool HasFontChoice => Options.AllowFontChoice;

    /// <summary>The font family the user chose, or null for the app's default font.</summary>
    public string? SelectedFontName => _selectedFontName;

    /// <summary>
    /// The font of the user interface: the user's choice, else <see cref="RiceOptions.FontFamily"/>, else
    /// Avalonia's default font, whichever is available first.
    /// </summary>
    public FontFamily CurrentFontFamily => ResolvedFont ?? AvaloniaDefaultFont;

    /// <summary>The font used when the user has not chosen one: <see cref="RiceOptions.FontFamily"/> if available, else Avalonia's default.</summary>
    public FontFamily DefaultFontFamily
    {
        get
        {
            try
            {
                return ResolveFont(null) ?? AvaloniaDefaultFont;
            }
            catch (InvalidOperationException)
            {
                return AvaloniaDefaultFont;
            }
        }
    }

    // Fluent's own font (e.g. Inter with WithInterFont), which applies when Rice does not override it.
    private FontFamily AvaloniaDefaultFont => _fluentFont ?? FontFamily.Default;

    /// <summary>Names of the installed font families, sorted; empty when the platform offers none.</summary>
    public IReadOnlyList<string> SystemFontNames => _systemFontNames ??= LoadSystemFontNames() ?? [];

    /// <summary>Tells whether a font family is available. Replaceable by tests, which have no font manager.</summary>
    internal Func<string, bool> IsFontAvailable { get; set; } = CheckFontAvailable;

    /// <summary>Applies the given options and restores the saved theme and font. Called by <c>UseRice</c>.</summary>
    public void Configure(RiceOptions options) => Configure(options, options.ThemeStore ?? ThemeSettingsStore.For(options));

    internal void Configure(RiceOptions options, IThemeStore store)
    {
        if (options.SupportedThemes.Count == 0)
            throw new ArgumentException("At least one supported theme is required.", nameof(options));

        Options = options;
        _store = store;
        Reload();
    }

    /// <summary>
    /// Applies the theme and font that are saved now: for an <see cref="IThemeStore"/> whose settings arrive after the start
    /// or change with the user.
    /// </summary>
    public void Reload()
    {
        if (_store is null)
            return;
        _settings = _store.Load();

        var savedId = HasThemeChoice ? _settings.ThemeId : null;
        _currentTheme = Find(savedId) ?? Find(Options.DefaultThemeId) ?? SupportedThemes[0];
        _selectedFontName = HasFontChoice ? Normalize(_settings.FontFamily) : null;
        InvalidateFont();
        Apply();
        OnPropertyChanged(null);
    }

    public void SetTheme(string themeId) =>
        SetTheme(Find(themeId) ?? throw new ArgumentException($"Theme '{themeId}' is not supported.", nameof(themeId)));

    public void SetTheme(RiceTheme theme)
    {
        if (!SupportedThemes.Contains(theme))
            throw new ArgumentException($"Theme '{theme.Id}' is not supported.", nameof(theme));
        if (theme == _currentTheme)
            return;

        _currentTheme = theme;
        Apply();
        if (HasThemeChoice)
            Save(_settings with { ThemeId = theme.Id });
        OnPropertyChanged(nameof(CurrentTheme));
        OnPropertyChanged(nameof(ActiveTheme));
    }

    /// <summary>
    /// Replaces the font of the whole user interface with an installed font family and saves the choice;
    /// null (or a font that is not available) goes back to the app's default font.
    /// </summary>
    public void SetFont(string? fontFamilyName)
    {
        if (!HasFontChoice)
            throw new InvalidOperationException("The app does not allow choosing the font (RiceOptions.AllowFontChoice).");

        var name = Normalize(fontFamilyName);
        if (string.Equals(name, _selectedFontName, StringComparison.Ordinal))
            return;

        _selectedFontName = name;
        InvalidateFont();
        Apply();
        Save(_settings with { FontFamily = name });
        OnPropertyChanged(nameof(SelectedFontName));
        OnPropertyChanged(nameof(CurrentFontFamily));
    }

    /// <summary>Switches between light and dark for this session only.</summary>
    public void ToggleVariant()
    {
        if (Application.Current is not { } app)
            return;
        app.RequestedThemeVariant = IsDark ? ThemeVariant.Light : ThemeVariant.Dark;
        OnPropertyChanged(nameof(IsDark));
    }

    /// <summary>
    /// Follows the system's high contrast request (<see cref="RiceOptions.FollowSystemHighContrast"/>): the colors of
    /// <see cref="BuiltInThemes.HighContrast"/> while it asks, of <see cref="CurrentTheme"/> again when it stops. The
    /// platform's color values report it; tests call this directly.
    /// </summary>
    internal void SetSystemHighContrast(bool requested)
    {
        if (requested == IsHighContrastRequested)
            return;
        var before = ActiveTheme;
        IsHighContrastRequested = requested;
        if (ActiveTheme != before)
            Apply();
        OnPropertyChanged(nameof(IsHighContrastRequested));
        OnPropertyChanged(nameof(ActiveTheme));
    }

    private IPlatformSettings? _platformSettings;

    // Listens to the platform's color values once there is an application to ask.
    private void HookPlatformSettings()
    {
        if (_platformSettings is not null || Application.Current?.PlatformSettings is not { } settings)
            return;
        _platformSettings = settings;
        settings.ColorValuesChanged += (_, values) => SetSystemHighContrast(values.ContrastPreference == ColorContrastPreference.High);
        try
        {
            SetSystemHighContrast(settings.GetColorValues().ContrastPreference == ColorContrastPreference.High);
        }
        catch (NotSupportedException)
        {
            // A platform without color values (headless) asks for nothing.
        }
    }

    /// <summary>Hooks new brushes and Fluent palettes, filled with the current theme, into <see cref="RiceStyles"/>.</summary>
    internal void Attach(IResourceDictionary resources, FluentTheme fluent)
    {
        HookPlatformSettings();
        // The system font collection adds every family name it is asked for, found or not, to its list. Read the
        // list now, at startup, before the font lookups of the first layout.
        _systemFontNames ??= LoadSystemFontNames();
        if (fluent.TryGetResource(FontResourceKey, null, out var fluentFont) && fluentFont is FontFamily family)
            _fluentFont = family;
        var attachment = new Attachment();
        ApplyTo(attachment);
        resources.MergedDictionaries.Add(attachment.Brushes);
        fluent.Palettes[ThemeVariant.Light] = attachment.LightPalette;
        fluent.Palettes[ThemeVariant.Dark] = attachment.DarkPalette;
        _attachments.Add(attachment.Brushes, attachment);
    }

    private void Save(ThemeSettings settings)
    {
        _settings = settings;
        _store?.Save(settings);
    }

    private static string? Normalize(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    private FontFamily? ResolvedFont
    {
        get
        {
            if (_isFontResolved)
                return _resolvedFont;
            try
            {
                _resolvedFont = ResolveFont(_selectedFontName);
                _isFontResolved = true;
            }
            catch (InvalidOperationException)
            {
                // No font manager yet (before the platform is set up): use the default for now, resolve later.
                return null;
            }
            return _resolvedFont;
        }
    }

    // The user's choice if available, else the app's default font if available, else null (Avalonia's default).
    private FontFamily? ResolveFont(string? selected)
    {
        foreach (var name in new[] { selected, Normalize(Options.FontFamily) })
        {
            if (name is not null && IsFontAvailable(name))
                return new FontFamily(name);
        }
        return null;
    }

    private void InvalidateFont()
    {
        _resolvedFont = null;
        _isFontResolved = false;
    }

    // A family counts as available when the font manager finds a typeface of that very family: font managers
    // (fontconfig) substitute another font for a missing one, so the family name of the match is compared. (The
    // SystemFonts list is no proof: the system font collection adds the names it was asked for, found or not.)
    // Throws InvalidOperationException when there is no font manager.
    private static bool CheckFontAvailable(string name)
    {
        var family = new FontFamily(name);
        return FontManager.Current.TryGetGlyphTypeface(new Typeface(family), out var typeface)
               && (string.Equals(typeface.FamilyName, family.Name, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(typeface.TypographicFamilyName, family.Name, StringComparison.OrdinalIgnoreCase)
                   || typeface.FamilyNames.Values.Any(n => string.Equals(n, family.Name, StringComparison.OrdinalIgnoreCase)));
    }

    // Null when there is no font manager yet.
    private static IReadOnlyList<string>? LoadSystemFontNames()
    {
        try
        {
            return FontManager.Current.SystemFonts
                .Select(f => f.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private RiceTheme? Find(string? id) =>
        id is null ? null : SupportedThemes.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    private void Apply()
    {
        foreach (var (_, attachment) in _attachments)
            ApplyTo(attachment);
    }

    private void ApplyTo(Attachment attachment)
    {
        attachment.Brushes["RiceWindowCornerRadius"] = Options.WindowCornerRadius;
        if (ResolvedFont is { } font)
            attachment.Brushes[FontResourceKey] = font;
        else
            attachment.Brushes.Remove(FontResourceKey);
        var theme = ActiveTheme;
        ApplyBrushes((ResourceDictionary)attachment.Brushes.ThemeDictionaries[ThemeVariant.Light], theme.Light);
        ApplyBrushes((ResourceDictionary)attachment.Brushes.ThemeDictionaries[ThemeVariant.Dark], theme.Dark);
        ApplyFluentPalette(attachment.LightPalette, theme.Light, isDark: false);
        ApplyFluentPalette(attachment.DarkPalette, theme.Dark, isDark: true);
    }

    /// <summary>The theme resources hooked into one <see cref="RiceStyles"/> instance.</summary>
    private sealed class Attachment
    {
        public Attachment()
        {
            Brushes.ThemeDictionaries[ThemeVariant.Light] = new ResourceDictionary();
            Brushes.ThemeDictionaries[ThemeVariant.Dark] = new ResourceDictionary();
        }

        public ResourceDictionary Brushes { get; } = new();

        public ColorPaletteResources LightPalette { get; } = new();

        public ColorPaletteResources DarkPalette { get; } = new();
    }

    // Fluent's placeholder brushes, replaced by the muted foreground in a high contrast palette.
    private static readonly string[] PlaceholderKeys =
    [
        "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver",
        "TextControlPlaceholderForegroundFocused", "TextControlPlaceholderForegroundDisabled",
    ];

    internal static void ApplyBrushes(ResourceDictionary target, RicePalette p)
    {
        target["RicePlaceholderOpacity"] = p.IsHighContrast ? 1.0 : 0.5;
        foreach (var key in PlaceholderKeys)
        {
            if (p.IsHighContrast)
                target[key] = new SolidColorBrush(p.ForegroundMuted);
            else
                target.Remove(key);
        }
        target["RiceAccentBrush"] = new SolidColorBrush(p.Accent);
        target["RiceAccentForegroundBrush"] = new SolidColorBrush(p.AccentForeground);
        target["RiceBackgroundBrush"] = new SolidColorBrush(p.Background);
        target["RiceSurfaceBrush"] = new SolidColorBrush(p.Surface);
        target["RiceSurfaceAltBrush"] = new SolidColorBrush(p.SurfaceAlt);
        target["RiceForegroundBrush"] = new SolidColorBrush(p.Foreground);
        target["RiceForegroundMutedBrush"] = new SolidColorBrush(p.ForegroundMuted);
        target["RiceBorderBrush"] = new SolidColorBrush(p.Border);
        target["RiceTitleBarBackgroundBrush"] = new SolidColorBrush(p.TitleBarBackground);
        target["RiceTitleBarForegroundBrush"] = new SolidColorBrush(p.TitleBarForeground);
        target["RiceTitleBarHoverBrush"] = new SolidColorBrush(ColorMath.Blend(p.TitleBarBackground, p.TitleBarForeground, 0.12));
        target["RiceDangerBrush"] = new SolidColorBrush(p.Danger);
        target["RiceDangerForegroundBrush"] = new SolidColorBrush(p.DangerForeground);
        target["RiceSuccessBrush"] = new SolidColorBrush(p.Success);
        target["RiceSuccessForegroundBrush"] = new SolidColorBrush(p.SuccessForeground);
        target["RiceWarningBrush"] = new SolidColorBrush(p.Warning);
        target["RiceWarningForegroundBrush"] = new SolidColorBrush(p.WarningForeground);
        // Loading overlay: the background color, translucent, so the content stays recognizable but recedes.
        target["RiceOverlayBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Background, 0xB8));
        // Window background for blurred windows (AcrylicBlur, Mica): the theme background, translucent enough
        // for the blur to show through, opaque enough to keep the text readable.
        target["RiceWindowTranslucentBackgroundBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Background, 0xC0));
        // Side menu (and activity bar) states are translucent accent tints: they fit the window background, its
        // gradient and a color set on the control alike. The idle brush is the same color fully
        // transparent, so the background transition does not fade through white (Transparent is #00FFFFFF).
        Color MenuTint(double amount) => ColorMath.WithAlpha(p.Accent, (byte)Math.Round(amount * 255));
        target["RiceSideMenuItemBackgroundBrush"] = new SolidColorBrush(MenuTint(0));
        target["RiceSideMenuItemHoverBrush"] = new SolidColorBrush(MenuTint(p.IsDark ? 0.10 : 0.07));
        target["RiceSideMenuItemPressedBrush"] = new SolidColorBrush(MenuTint(p.IsDark ? 0.16 : 0.11));
        target["RiceSideMenuItemSelectedBrush"] = new SolidColorBrush(MenuTint(p.IsDark ? 0.22 : 0.15));
        target["RiceSideMenuItemSelectedHoverBrush"] = new SolidColorBrush(MenuTint(p.IsDark ? 0.27 : 0.19));

        target["RiceChatBubbleBrush"] = new SolidColorBrush(ColorMath.Blend(p.Surface, p.Foreground, p.IsDark ? 0.10 : 0.06));
        target["RiceChatOwnBubbleBrush"] = new SolidColorBrush(p.Accent);
        target["RiceChatOwnSelectionBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.AccentForeground, 0x60));

        // UML diagrams: nodes a bit lighter (dark: brighter) than the surface, headers tinted with the accent,
        // warm notes, translucent containers so nested ones get darker.
        var umlNode = p.IsDark ? ColorMath.Blend(p.Surface, p.Foreground, 0.05) : ColorMath.Blend(p.Surface, Colors.White, 0.7);
        var umlNote = p.IsDark ? ColorMath.Blend(p.Surface, Color.Parse("#E3B341"), 0.16) : ColorMath.Blend(Color.Parse("#FFF4C4"), p.Surface, 0.25);
        target["RiceUmlNodeBrush"] = new SolidColorBrush(umlNode);
        target["RiceUmlNodeHeaderBrush"] = new SolidColorBrush(ColorMath.Blend(umlNode, p.Accent, p.IsDark ? 0.20 : 0.12));
        target["RiceUmlNodeBorderBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Foreground, p.IsDark ? 0.30 : 0.24));
        target["RiceUmlLineBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Foreground, 0.62));
        target["RiceUmlNoteBrush"] = new SolidColorBrush(umlNote);
        target["RiceUmlNoteBorderBrush"] = new SolidColorBrush(ColorMath.Blend(umlNote, p.IsDark ? Color.Parse("#E3B341") : Color.Parse("#9A7B00"), 0.45));
        target["RiceUmlContainerBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x0C : (byte)0x08));
        target["RiceUmlLaneBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x0A : (byte)0x07));
        target["RiceUmlSelectionBrush"] = new SolidColorBrush(p.Accent);
        target["RiceUmlHoverBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Accent, 0x99));
        target["RiceUmlGridBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x1E : (byte)0x26));

        // Markdown: code a shade off the background, accent tinted quote bar and table header, accent links made
        // readable on the background. Syntax colors are GitHub like, pulled a bit toward the theme foreground.
        var codeBackground = ColorMath.Blend(p.Background, p.Foreground, p.IsDark ? 0.06 : 0.04);
        target["RiceMarkdownCodeBrush"] = new SolidColorBrush(codeBackground);
        target["RiceMarkdownInlineCodeBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x22 : (byte)0x14));
        target["RiceMarkdownQuoteBrush"] = new SolidColorBrush(ColorMath.Blend(p.Border, p.Accent, 0.55));
        target["RiceMarkdownTableHeaderBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Accent, p.IsDark ? 0.14 : 0.08));
        target["RiceMarkdownTableStripeBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x0A : (byte)0x06));
        target["RiceMarkdownLinkBrush"] = new SolidColorBrush(ColorMath.Blend(p.Accent, p.Foreground, p.IsDark ? 0.22 : 0.08));
        Color Syntax(string light, string dark)
        {
            var color = ColorMath.Blend(Color.Parse(p.IsDark ? dark : light), p.Foreground, 0.12);
            // High contrast: pulled further toward the foreground until it reads at 7:1 on the code background.
            for (var t = 0.2; p.IsHighContrast && t <= 1 && ColorMath.ContrastRatio(color, codeBackground) < 7; t += 0.08)
                color = ColorMath.Blend(Color.Parse(p.IsDark ? dark : light), p.Foreground, t);
            return color;
        }
        target["RiceCodeKeywordBrush"] = new SolidColorBrush(Syntax("#CF222E", "#FF7B72"));
        target["RiceCodeTypeBrush"] = new SolidColorBrush(Syntax("#8250DF", "#D2A8FF"));
        target["RiceCodeStringBrush"] = new SolidColorBrush(Syntax("#0A3069", "#A5D6FF"));
        target["RiceCodeNumberBrush"] = new SolidColorBrush(Syntax("#0550AE", "#79C0FF"));
        target["RiceCodeCommentBrush"] = new SolidColorBrush(p.IsHighContrast ? p.ForegroundMuted : ColorMath.Blend(p.ForegroundMuted, p.Background, 0.15));
        target["RiceCodeOperatorBrush"] = new SolidColorBrush(Syntax("#953800", "#FFA657"));
        target["RiceCodeTagBrush"] = new SolidColorBrush(Syntax("#116329", "#7EE787"));
        target["RiceCodeAttributeBrush"] = new SolidColorBrush(Syntax("#0550AE", "#79C0FF"));
        // The semantic kinds of a language server, for decorators that know them (CodeClassification).
        target["RiceCodePreprocessorBrush"] = new SolidColorBrush(Syntax("#A0111F", "#FFA198"));
        target["RiceCodeMethodBrush"] = new SolidColorBrush(Syntax("#8A4600", "#E3B341"));
        target["RiceCodeParameterBrush"] = new SolidColorBrush(Syntax("#0B6E83", "#76E3EA"));
        target["RiceCodeVariableBrush"] = new SolidColorBrush(p.Foreground);
        target["RiceCodeFieldBrush"] = new SolidColorBrush(Syntax("#7D4E00", "#F2CC60"));
        target["RiceCodePropertyBrush"] = new SolidColorBrush(Syntax("#0550AE", "#79C0FF"));
        target["RiceCodeNamespaceBrush"] = new SolidColorBrush(Syntax("#57606A", "#B1BAC4"));
        target["RiceCodeConstantBrush"] = new SolidColorBrush(Syntax("#0550AE", "#79C0FF"));
        target["RiceCodeExcludedBrush"] = new SolidColorBrush(p.IsHighContrast ? p.ForegroundMuted : ColorMath.Blend(p.ForegroundMuted, p.Background, 0.35));
        // Decorations of code: errors, warnings, hints and search hits (the hit behind the text, so a tint).
        target["RiceCodeErrorBrush"] = new SolidColorBrush(p.Danger);
        target["RiceCodeWarningBrush"] = new SolidColorBrush(p.Warning);
        target["RiceCodeInfoBrush"] = new SolidColorBrush(p.Accent);
        target["RiceCodeMatchBrush"] = new SolidColorBrush(p.IsHighContrast
            ? ColorMath.Blend(p.Background, p.Accent, 0.2)
            : ColorMath.WithAlpha(p.Accent, p.IsDark ? (byte)0x4C : (byte)0x38));

        // Diff: tints of the success / danger colors for whole lines, stronger ones for the changed words.
        target["RiceDiffAddedBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Success, p.IsDark ? 0.16 : 0.12));
        target["RiceDiffRemovedBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Danger, p.IsDark ? 0.16 : 0.10));
        target["RiceDiffAddedWordBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Success, p.IsDark ? 0.52 : 0.30));
        target["RiceDiffRemovedWordBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Danger, p.IsDark ? 0.46 : 0.26));
        target["RiceDiffAddedMarkBrush"] = new SolidColorBrush(p.Success);
        target["RiceDiffRemovedMarkBrush"] = new SolidColorBrush(p.Danger);
        target["RiceDiffEmptyBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x0C : (byte)0x08));

        // Scheduler: faint half hour lines, shaded hours outside the working day and weekends, a tint for today and
        // the danger color for the line of the current time.
        target["RiceSchedulerGridBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x12 : (byte)0x0E));
        target["RiceSchedulerOffHoursBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x08 : (byte)0x05));
        target["RiceSchedulerTodayBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Accent, p.IsDark ? (byte)0x14 : (byte)0x0C));
        target["RiceSchedulerNowBrush"] = new SolidColorBrush(p.Danger);
        // Selected days and hours, and public holidays.
        target["RiceSchedulerSelectionBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Accent, p.IsDark ? (byte)0x40 : (byte)0x30));
        target["RiceSchedulerHolidayBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Danger, p.IsDark ? (byte)0x24 : (byte)0x16));

        // Organization chart: the cards and the lines between them, and the card a dragged one would go below.
        target["RiceOrgChartNodeBrush"] = new SolidColorBrush(p.Surface);
        target["RiceOrgChartNodeBorderBrush"] = new SolidColorBrush(p.IsHighContrast ? p.Foreground : p.Border);
        target["RiceOrgChartLineBrush"] = new SolidColorBrush(p.IsHighContrast
            ? p.Foreground
            : ColorMath.Blend(p.Background, p.Foreground, p.IsDark ? 0.38 : 0.30));
        target["RiceOrgChartDropBrush"] = new SolidColorBrush(ColorMath.Blend(p.Surface, p.Accent, p.IsDark ? 0.30 : 0.18));

        // Resource timeline: header, every second row and the days on which too many bars run at once.
        target["RiceTimelineHeaderBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Foreground, p.IsDark ? 0.08 : 0.06));
        target["RiceTimelineRowAltBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x0A : (byte)0x06));
        target["RiceTimelineOverlapBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Warning, p.IsDark ? (byte)0x38 : (byte)0x40));

        // Chart colors (pie slices, gantt sections, mind map branches): the accent first, then fixed hues.
        string[] series = ["#4C9AFF", "#36B37E", "#FFAB00", "#FF5630", "#8B5CF6", "#00B8D9", "#E5892E"];
        target["RiceChartSeries0Brush"] = new SolidColorBrush(p.Accent);
        for (var i = 0; i < series.Length; i++)
            target[$"RiceChartSeries{i + 1}Brush"] = new SolidColorBrush(ColorMath.Blend(Color.Parse(series[i]), p.Surface, p.IsDark ? 0.18 : 0.08));
        // Chart controls: faint grid, muted axes, green / red for up and down, heatmaps from a tinted background to the accent.
        target["RiceChartGridBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x1C : (byte)0x16));
        target["RiceChartAxisBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Foreground, 0.42));
        target["RiceChartTrackBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x1A : (byte)0x12));
        target["RiceChartPositiveBrush"] = new SolidColorBrush(ColorMath.Blend(Color.Parse("#36B37E"), p.Surface, p.IsDark ? 0.18 : 0.08));
        target["RiceChartNegativeBrush"] = new SolidColorBrush(ColorMath.Blend(Color.Parse("#FF5630"), p.Surface, p.IsDark ? 0.18 : 0.08));
        target["RiceChartHeatLowBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Accent, p.IsDark ? 0.10 : 0.06));
        target["RiceChartHeatHighBrush"] = new SolidColorBrush(p.Accent);

        // Toasts: the kind's color for the stripe, icon and countdown, a tint of it as the background.
        foreach (var (kind, color) in new[] { ("Info", p.Accent), ("Success", p.Success), ("Warning", p.Warning), ("Error", p.Danger) })
        {
            target[$"RiceToast{kind}Brush"] = new SolidColorBrush(color);
            target[$"RiceToast{kind}BackgroundBrush"] = new SolidColorBrush(ColorMath.Blend(p.Surface, color, p.IsDark ? 0.16 : 0.09));
            target[$"RiceToast{kind}BorderBrush"] = new SolidColorBrush(ColorMath.Blend(p.Surface, color, p.IsDark ? 0.38 : 0.32));
        }
        target["RiceToastShadow"] = Shadow(4, 16, p.IsDark ? 0.45 : 0.14);

        // The same colors as text: the plain ones are for fills and too faint for letters on some backgrounds.
        foreach (var (kind, color) in new[] { ("Success", p.Success), ("Warning", p.Warning), ("Danger", p.Danger) })
            target[$"Rice{kind}TextBrush"] = new SolidColorBrush(ColorMath.Readable(color, p.Foreground, p.Background, p.Surface));

        // Skeleton placeholders: a faint block of the text color, a lighter band sweeping over it.
        target["RiceSkeletonBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x1C : (byte)0x14));
        target["RiceSkeletonHighlightBrush"] = new SolidColorBrush(p.IsDark
            ? ColorMath.WithAlpha(p.Foreground, 0x14)
            : ColorMath.WithAlpha(Colors.White, 0xA0));

        // Command palette: a dimmed window behind it; tab strip and segmented control tracks.
        target["RiceBackdropBrush"] = new SolidColorBrush(Color.FromArgb(p.IsDark ? (byte)0x80 : (byte)0x40, 0, 0, 0));
        target["RicePopupShadow"] = Shadow(8, 32, p.IsDark ? 0.55 : 0.22);
        // Dialogs shown over the content, higher above it than a popup.
        target["RiceDialogShadow"] = Shadow(16, 48, p.IsDark ? 0.6 : 0.28);
        target["RiceTrackBrush"] = new SolidColorBrush(ColorMath.Blend(p.Background, p.Foreground, p.IsDark ? 0.08 : 0.06));
        target["RiceHoverBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x18 : (byte)0x10));
        target["RiceSelectedRowBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Accent, p.IsDark ? (byte)0x38 : (byte)0x24));
        // Found text (MarkdownView.HighlightText): the warning color behind the letters, the current place stronger.
        target["RiceTextHighlightBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Warning, p.IsDark ? (byte)0x48 : (byte)0x40));
        target["RiceTextCurrentHighlightBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Warning, p.IsDark ? (byte)0xA0 : (byte)0x90));
        // Timeline rail: translucent text color, so it stays visible on gradient backgrounds too.
        target["RiceTimelineRailBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x50 : (byte)0x48));
        target["RiceHoverStrongBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x28 : (byte)0x1C));

        // Gradient windows: translucent versions of the chrome and surface colors, so the blobs show through them.
        target["RiceGradientChromeBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.TitleBarBackground, p.IsDark ? (byte)0x80 : (byte)0x90));
        target["RiceGradientSurfaceBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Surface, p.IsDark ? (byte)0xB0 : (byte)0xC8));
        target["RiceGradientBorderBrush"] = new SolidColorBrush(ColorMath.WithAlpha(p.Foreground, p.IsDark ? (byte)0x30 : (byte)0x26));
        // Translucent blobs (by default pastels of the accent and a lighter and a darker shade of it) fading into the background.
        target["RiceGradient1Color"] = ColorMath.WithAlpha(p.Gradient1, p.IsDark ? (byte)0x70 : (byte)0x5C);
        target["RiceGradient2Color"] = ColorMath.WithAlpha(p.Gradient2, p.IsDark ? (byte)0x58 : (byte)0x48);
        target["RiceGradient3Color"] = ColorMath.WithAlpha(p.Gradient3, p.IsDark ? (byte)0x58 : (byte)0x48);

        // Card shadows: shadows barely show on dark backgrounds, so they are much stronger there.
        target["RiceCardShadow1"] = Shadow(1, 3, p.IsDark ? 0.40 : 0.10);
        target["RiceCardShadow2"] = Shadow(3, 10, p.IsDark ? 0.45 : 0.12);
        target["RiceCardShadow3"] = Shadow(8, 24, p.IsDark ? 0.50 : 0.16);

        // Fluent control brushes that are not derived from ColorPaletteResources.
        var onAccent = new SolidColorBrush(p.AccentForeground);
        foreach (var key in AccentForegroundKeys)
            target[key] = onAccent;

        var input = p.IsDark ? ColorMath.Blend(p.Background, p.Foreground, 0.04) : ColorMath.Blend(p.Surface, Colors.White, 0.6);
        var inputHover = ColorMath.Blend(input, p.Foreground, 0.05);
        var inputFocused = p.IsDark ? ColorMath.Blend(p.Background, Colors.Black, 0.1) : Colors.White;
        SetBrushes(target, input, "TextControlBackground", "ComboBoxBackground", "ComboBoxBackgroundUnfocused");
        SetBrushes(target, inputHover, "TextControlBackgroundPointerOver", "ComboBoxBackgroundPointerOver");
        SetBrushes(target, inputFocused, "TextControlBackgroundFocused", "ComboBoxBackgroundPressed");

        SetBrushes(target, ColorMath.Blend(p.Surface, p.Foreground, 0.10), "ButtonBackground");
        SetBrushes(target, ColorMath.Blend(p.Surface, p.Foreground, 0.16), "ButtonBackgroundPointerOver");
        SetBrushes(target, ColorMath.Blend(p.Surface, p.Foreground, 0.06), "ButtonBackgroundPressed");
    }

    private static BoxShadows Shadow(double offsetY, double blur, double opacity) =>
        new(new BoxShadow { OffsetY = offsetY, Blur = blur, Color = Color.FromArgb((byte)(opacity * 255), 0, 0, 0) });

    private static void SetBrushes(ResourceDictionary target, Color color, params string[] keys)
    {
        var brush = new SolidColorBrush(color);
        foreach (var key in keys)
            target[key] = brush;
    }

    // Maps the palette onto Fluent's color slots, so stock controls follow the theme too.
    // The blend factors mirror the gray ramps of Fluent's default light and dark palettes.
    private static void ApplyFluentPalette(ColorPaletteResources target, RicePalette p, bool isDark)
    {
        Color Mix(double light, double dark) => ColorMath.Blend(p.Background, p.Foreground, isDark ? dark : light);

        target.Accent = p.Accent;
        target.RegionColor = p.Background;
        target.ErrorText = p.Danger;

        target.AltHigh = p.Background;
        target.AltMediumHigh = p.Background;
        target.AltMedium = p.Background;
        target.AltMediumLow = p.Background;
        target.AltLow = p.Background;

        target.BaseHigh = p.Foreground;
        target.BaseMediumHigh = Mix(0.64, 0.70);
        target.BaseMedium = Mix(0.46, 0.60);
        target.BaseMediumLow = Mix(0.55, 0.40);
        target.BaseLow = Mix(0.20, 0.20);

        target.ChromeAltLow = Mix(0.64, 0.70);
        target.ChromeBlackHigh = Colors.Black;
        target.ChromeBlackMedium = isDark ? Colors.Black : Mix(0.64, 0);
        target.ChromeBlackMediumLow = isDark ? Colors.Black : Mix(0.46, 0);
        target.ChromeBlackLow = Mix(0.20, 0.70);
        target.ChromeDisabledHigh = Mix(0.20, 0.20);
        target.ChromeDisabledLow = Mix(0.46, 0.60);
        target.ChromeGray = Mix(0.55, 0.50);
        target.ChromeHigh = Mix(0.20, 0.50);
        target.ChromeMedium = ColorMath.Blend(p.Surface, p.Foreground, isDark ? 0.05 : 0.08);
        target.ChromeMediumLow = p.Surface;
        target.ChromeLow = ColorMath.Blend(p.Surface, p.Foreground, isDark ? 0.03 : 0.05);
        target.ChromeWhite = Colors.White;

        target.ListLow = ColorMath.Blend(p.Surface, p.Foreground, 0.08);
        target.ListMedium = Mix(0.20, 0.20);

        // High contrast: secondary, placeholder and disabled text in the muted foreground, which reads at 7:1.
        if (p.IsHighContrast)
        {
            target.BaseMediumHigh = p.Foreground;
            target.BaseMedium = p.ForegroundMuted;
            target.BaseMediumLow = p.ForegroundMuted;
            target.ChromeDisabledLow = p.ForegroundMuted;
            target.ChromeGray = p.ForegroundMuted;
            target.ChromeAltLow = p.Foreground;
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
