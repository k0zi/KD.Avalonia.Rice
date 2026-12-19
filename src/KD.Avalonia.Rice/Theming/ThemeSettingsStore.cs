using System.Text.Json;
using System.Text.Json.Serialization;

namespace KD.Avalonia.Rice.Theming;

/// <summary>Persists the selected theme id and font to <c>rice.json</c> in the options' storage folder.</summary>
internal sealed class ThemeSettingsStore(string path) : IThemeStore
{
    public static ThemeSettingsStore For(Options.RiceOptions options) => new(Path.Combine(options.ConfigFolder, "rice.json"));

    internal string FilePath => path;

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

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ThemeSettings))]
internal sealed partial class ThemeSettingsContext : JsonSerializerContext;
