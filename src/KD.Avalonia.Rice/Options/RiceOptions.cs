using Avalonia;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Options;

public sealed class RiceOptions
{
    public RiceAppInfo AppInfo { get; set; } = RiceAppInfo.Default;

    /// <summary>Themes the application offers. Defaults to every built-in theme.</summary>
    public IReadOnlyList<RiceTheme> SupportedThemes { get; set; } = BuiltInThemes.All;

    /// <summary>Theme used when nothing has been saved yet. Defaults to the first supported theme.</summary>
    public string? DefaultThemeId { get; set; }

    /// <summary>
    /// Corner radius of every <c>RiceWindow</c> (0 = square corners). Defaults to 15.
    /// A single window can override it with its <c>CornerRadius</c> property.
    /// </summary>
    public CornerRadius WindowCornerRadius { get; set; } = new(15);

    /// <summary>
    /// Background material of every <c>RiceWindow</c>. Defaults to <see cref="RiceWindowMaterial.Gradient"/>.
    /// A single window can override it with its <c>Material</c> property.
    /// </summary>
    public RiceWindowMaterial WindowMaterial { get; set; } = RiceWindowMaterial.Gradient;

    /// <summary>
    /// Lets the color blobs of <see cref="RiceWindowMaterial.Gradient"/> windows drift slowly. Defaults to false.
    /// A single window can override it with its <c>IsBackgroundAnimated</c> property.
    /// </summary>
    public bool AnimateWindowBackground { get; set; }

    /// <summary>
    /// Default font of the whole user interface: a system font family name (e.g. <c>"Cantarell"</c>) or a font the
    /// app ships (e.g. <c>"avares://MyApp/Assets/Fonts#Nunito"</c> or <c>"fonts:MyApp#Nunito"</c>). Null, or a font
    /// that is not available, means Avalonia's default font. Controls with their own font (code editor) keep it.
    /// </summary>
    public string? FontFamily { get; set; }

    /// <summary>
    /// Lets the user replace the font with any installed system font (<c>FontSelector</c>, <c>ThemeDialog</c>).
    /// Defaults to true. When false the saved choice is ignored and <see cref="FontFamily"/> is always used.
    /// </summary>
    public bool AllowFontChoice { get; set; } = true;

    /// <summary>
    /// Shows <see cref="Theming.BuiltInThemes.HighContrast"/> while the operating system asks for high contrast, whatever
    /// theme is chosen (or supported), and the chosen theme again when it no longer does; only the colors change.
    /// Defaults to true.
    /// </summary>
    public bool FollowSystemHighContrast { get; set; } = true;

    /// <summary>
    /// Folder Rice saves to: the chosen theme and font (<c>rice.json</c>) and the dock layouts (<c>layouts/</c>).
    /// Null, the default, means <c>&lt;ApplicationData&gt;/&lt;AppId&gt;</c> (<c>~/.config/…</c> on Linux,
    /// <c>%APPDATA%\…</c> on Windows). A portable app sets a folder beside itself, so nothing is written to the profile.
    /// </summary>
    public string? StorageFolder { get; set; }

    /// <summary>
    /// Keeps the chosen theme and font somewhere else than in <c>rice.json</c>, e.g. in the browser or on a server.
    /// Null, the default, means the file in the <see cref="StorageFolder"/>.
    /// </summary>
    public IThemeStore? ThemeStore { get; set; }

    /// <summary>The folder Rice saves to: <see cref="StorageFolder"/>, or the app's folder under ApplicationData.</summary>
    internal string ConfigFolder => StorageFolder is { Length: > 0 } folder
        ? Path.GetFullPath(folder)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.AppId);
}
