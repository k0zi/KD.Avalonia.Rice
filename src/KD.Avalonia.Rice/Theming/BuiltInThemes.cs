using Avalonia.Media;

namespace KD.Avalonia.Rice.Theming;

/// <summary>Themes inspired by Linux distributions, Windows 11 and popular color schemes.</summary>
// Palette sources, retained upstream terms and the trademarks of the theme names: THIRD_PARTY_NOTICES.md and licenses/.
public static class BuiltInThemes
{
    public static RiceTheme Ubuntu { get; } = new("ubuntu", "Ubuntu",
        Light: new(C("#E95420"), C("#FAFAFA"), C("#FFFFFF"), C("#3D3D3D"))
        {
            TitleBarBackground = C("#EBEBEB"),
            Danger = C("#C7162B"),
            Success = C("#0E8420"),
            Warning = C("#F99B11"),
        },
        Dark: new(C("#E95420"), C("#2C2C2C"), C("#3D3D3D"), C("#F7F7F7"))
        {
            TitleBarBackground = C("#300A24"),
            Danger = C("#C7162B"),
            Success = C("#0E8420"),
            Warning = C("#F99B11"),
        });

    public static RiceTheme Fedora { get; } = new("fedora", "Fedora",
        Light: new(C("#3C6EB4"), C("#F5F7FA"), C("#FFFFFF"), C("#1E2A3A"))
        {
            TitleBarBackground = C("#E4EAF2"),
        },
        Dark: new(C("#51A2DA"), C("#1A2433"), C("#22314A"), C("#E8EEF6"))
        {
            TitleBarBackground = C("#294172"),
        });

    public static RiceTheme Manjaro { get; } = new("manjaro", "Manjaro",
        Light: new(C("#16A085"), C("#F2F5F4"), C("#FFFFFF"), C("#222D32"))
        {
            TitleBarBackground = C("#E3EBE8"),
        },
        Dark: new(C("#35BF5C"), C("#222D32"), C("#2B3A40"), C("#E7EFEC"))
        {
            TitleBarBackground = C("#1B2428"),
        });

    public static RiceTheme OpenSuse { get; } = new("opensuse", "openSUSE",
        Light: new(C("#5E9C1B"), C("#F4F8F0"), C("#FFFFFF"), C("#173F4F"))
        {
            TitleBarBackground = C("#E6EFDC"),
        },
        Dark: new(C("#73BA25"), C("#12313D"), C("#173F4F"), C("#EAF2E0"))
        {
            TitleBarBackground = C("#0E2731"),
        });

    public static RiceTheme Nord { get; } = new("nord", "Nord",
        Light: new(C("#5E81AC"), C("#ECEFF4"), C("#E5E9F0"), C("#2E3440"))
        {
            TitleBarBackground = C("#D8DEE9"),
            Danger = C("#BF616A"),
            Success = C("#A3BE8C"),
            Warning = C("#EBCB8B"),
        },
        Dark: new(C("#88C0D0"), C("#2E3440"), C("#3B4252"), C("#ECEFF4"))
        {
            TitleBarBackground = C("#272C36"),
            Danger = C("#BF616A"),
            Success = C("#A3BE8C"),
            Warning = C("#EBCB8B"),
        });

    public static RiceTheme Solarized { get; } = new("solarized", "Solarized",
        Light: new(C("#268BD2"), C("#FDF6E3"), C("#EEE8D5"), C("#586E75"))
        {
            TitleBarBackground = C("#EEE8D5"),
            Danger = C("#DC322F"),
            Success = C("#859900"),
            Warning = C("#B58900"),
        },
        Dark: new(C("#268BD2"), C("#002B36"), C("#073642"), C("#93A1A1"))
        {
            TitleBarBackground = C("#073642"),
            Danger = C("#DC322F"),
            Success = C("#859900"),
            Warning = C("#B58900"),
        });

    public static RiceTheme Dracula { get; } = new("dracula", "Dracula",
        Light: new(C("#644AC9"), C("#FFFBEB"), C("#F5F1DC"), C("#1F1F1F"))
        {
            TitleBarBackground = C("#ECE7CF"),
            Danger = C("#CB3A2A"),
            Success = C("#14710A"),
            Warning = C("#846E15"),
        },
        Dark: new(C("#BD93F9"), C("#282A36"), C("#44475A"), C("#F8F8F2"))
        {
            TitleBarBackground = C("#21222C"),
            Danger = C("#FF5555"),
            Success = C("#50FA7B"),
            Warning = C("#F1FA8C"),
        });

    public static RiceTheme Gruvbox { get; } = new("gruvbox", "Gruvbox",
        Light: new(C("#AF3A03"), C("#FBF1C7"), C("#F2E5BC"), C("#3C3836"))
        {
            TitleBarBackground = C("#EBDBB2"),
            Danger = C("#CC241D"),
            Success = C("#98971A"),
            Warning = C("#D79921"),
        },
        Dark: new(C("#FE8019"), C("#282828"), C("#3C3836"), C("#EBDBB2"))
        {
            TitleBarBackground = C("#1D2021"),
            Danger = C("#FB4934"),
            Success = C("#B8BB26"),
            Warning = C("#FABD2F"),
        });

    public static RiceTheme Catppuccin { get; } = new("catppuccin", "Catppuccin",
        Light: new(C("#8839EF"), C("#EFF1F5"), C("#E6E9EF"), C("#4C4F69"))
        {
            TitleBarBackground = C("#DCE0E8"),
            Danger = C("#D20F39"),
            Success = C("#40A02B"),
            Warning = C("#DF8E1D"),
        },
        Dark: new(C("#CBA6F7"), C("#1E1E2E"), C("#313244"), C("#CDD6F4"))
        {
            TitleBarBackground = C("#181825"),
            Danger = C("#F38BA8"),
            Success = C("#A6E3A1"),
            Warning = C("#F9E2AF"),
        });

    // Fluent 2 colors: default accent, Mica window background, card surface.
    public static RiceTheme Windows11 { get; } = new("windows11", "Windows 11",
        Light: new(C("#005FB8"), C("#F3F3F3"), C("#FBFBFB"), C("#1A1A1A"))
        {
            TitleBarBackground = C("#F3F3F3"),
            Border = C("#E5E5E5"),
            Danger = C("#C42B1C"),
            Success = C("#0F7B0F"),
        },
        Dark: new(C("#60CDFF"), C("#202020"), C("#2B2B2B"), C("#FFFFFF"))
        {
            TitleBarBackground = C("#202020"),
            Border = C("#3A3A3A"),
            Danger = C("#C42B1C"),
            Success = C("#6CCB5F"),
            Warning = C("#FCE100"),
        });

    /// <summary>
    /// High contrast, light and dark: black on white and white on black, every text color at least 7:1 against its
    /// ground (WCAG 2.2 AAA), strong borders and no color blobs behind the windows. Shown while the operating system
    /// asks for high contrast (<see cref="Options.RiceOptions.FollowSystemHighContrast"/>).
    /// </summary>
    public static RiceTheme HighContrast { get; } = new("high-contrast", "High Contrast",
        Light: new(C("#00009F"), C("#FFFFFF"), C("#FFFFFF"), C("#000000"))
        {
            IsHighContrast = true,
            AccentForeground = C("#FFFFFF"),
            SurfaceAlt = C("#F0F0F0"),
            ForegroundMuted = C("#333333"),
            Border = C("#000000"),
            TitleBarBackground = C("#FFFFFF"),
            TitleBarForeground = C("#000000"),
            Danger = C("#A30000"),
            DangerForeground = C("#FFFFFF"),
            Success = C("#005C00"),
            SuccessForeground = C("#FFFFFF"),
            Warning = C("#6A4700"),
            WarningForeground = C("#FFFFFF"),
            Gradient1 = C("#FFFFFF"),
            Gradient2 = C("#FFFFFF"),
            Gradient3 = C("#FFFFFF"),
        },
        Dark: new(C("#1AEBFF"), C("#000000"), C("#000000"), C("#FFFFFF"))
        {
            IsHighContrast = true,
            AccentForeground = C("#000000"),
            SurfaceAlt = C("#1A1A1A"),
            ForegroundMuted = C("#C8C8C8"),
            Border = C("#FFFFFF"),
            TitleBarBackground = C("#000000"),
            TitleBarForeground = C("#FFFFFF"),
            Danger = C("#FF7A7A"),
            DangerForeground = C("#000000"),
            Success = C("#3FF23F"),
            SuccessForeground = C("#000000"),
            Warning = C("#FFFF00"),
            WarningForeground = C("#000000"),
            Gradient1 = C("#000000"),
            Gradient2 = C("#000000"),
            Gradient3 = C("#000000"),
        });

    public static IReadOnlyList<RiceTheme> All { get; } =
        [Ubuntu, Fedora, Manjaro, OpenSuse, Nord, Solarized, Dracula, Gruvbox, Catppuccin, Windows11, HighContrast];

    private static Color C(string hex) => Color.Parse(hex);
}
