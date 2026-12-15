using System.Text.Json;
using System.Text.Json.Serialization;

namespace KD.Avalonia.Rice.Theming;

/// <summary>Persists the selected theme id and font to <c>$XDG_CONFIG_HOME/&lt;appId&gt;/rice.json</c>.</summary>
internal sealed class ThemeSettingsStore(string path)
{
    public static ThemeSettingsStore ForApp(string appId) => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), appId, "rice.json"));

    public ThemeSettings Load()
    {
        try
        {
            if (!File.Exists(path))
                return new ThemeSettings();
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, ThemeSettingsContext.Default.ThemeSettings) ?? new ThemeSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new ThemeSettings();
        }
    }

    public void Save(ThemeSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = File.Create(path);
            JsonSerializer.Serialize(stream, settings, ThemeSettingsContext.Default.ThemeSettings);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Losing the theme or font choice is not worth crashing the app.
        }
    }
}

/// <summary>The saved choices; null means "not chosen" (the app's default).</summary>
internal sealed record ThemeSettings(string? ThemeId = null, string? FontFamily = null);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ThemeSettings))]
internal sealed partial class ThemeSettingsContext : JsonSerializerContext;
