using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Options;
using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Tests;

public class StorageFolderTests
{
    [Fact]
    public void Rice_saves_to_the_apps_folder_under_application_data_unless_a_storage_folder_is_set()
    {
        var options = new RiceOptions { AppInfo = new RiceAppInfo { AppId = "StorageApp", Name = "Storage App" } };
        var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StorageApp");
        Assert.Equal(profile, options.ConfigFolder);
        Assert.Equal(Path.Combine(profile, "rice.json"), ThemeSettingsStore.For(options).FilePath);
        Assert.Equal(Path.Combine(profile, "layouts", "main.json"), new DockLayoutStore(options.ConfigFolder, "main").FilePath);

        var portable = Directory.CreateTempSubdirectory("rice-storage-").FullName;
        try
        {
            options.StorageFolder = portable;
            Assert.Equal(Path.Combine(portable, "rice.json"), ThemeSettingsStore.For(options).FilePath);
            var layouts = new DockLayoutStore(options.ConfigFolder, "a/b");
            Assert.Equal(Path.Combine(portable, "layouts", "a_b.json"), layouts.FilePath);

            ThemeSettingsStore.For(options).Save(new ThemeSettings(FontFamily: "Picked"));
            Assert.Equal("Picked", ThemeSettingsStore.For(options).Load().FontFamily);
            Assert.True(File.Exists(Path.Combine(portable, "rice.json")));
        }
        finally
        {
            Directory.Delete(portable, recursive: true);
        }
    }
}
