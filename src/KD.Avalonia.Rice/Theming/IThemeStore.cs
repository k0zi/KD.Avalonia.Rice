namespace KD.Avalonia.Rice.Theming;

/// <summary>
/// Where the chosen theme and font are kept. The default is <c>rice.json</c> in the storage folder; an application without
/// files of its own (in a browser) or with settings per user on a server sets its own in
/// <see cref="Options.RiceOptions.ThemeStore"/>.
/// </summary>
/// <remarks>
/// Both are called on the UI thread and should not block it or throw: load what is at hand, and call
/// <see cref="ThemeManager.Reload"/> when the settings arrive later.
/// </remarks>
public interface IThemeStore
{
    ThemeSettings Load();

    void Save(ThemeSettings settings);
}

/// <summary>The saved choices; null means "not chosen" (the app's default).</summary>
/// <param name="ThemeId">The <see cref="RiceTheme.Id"/> of the theme.</param>
/// <param name="FontFamily">The name of the font family.</param>
public sealed record ThemeSettings(string? ThemeId = null, string? FontFamily = null);
