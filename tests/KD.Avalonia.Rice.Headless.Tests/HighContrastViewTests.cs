using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Headless.Tests;

public class HighContrastViewTests
{
    private static TextBlock Placeholder(TextBox box) =>
        box.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_Placeholder");

    [AvaloniaFact]
    public void Placeholders_are_whole_and_muted_in_high_contrast_and_half_strength_otherwise()
    {
        var box = new TextBox { PlaceholderText = "Type something" };
        var window = new Window { Content = box };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0.5, Placeholder(box).Opacity);

        try
        {
            ThemeManager.Instance.SetSystemHighContrast(true);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(BuiltInThemes.HighContrast, ThemeManager.Instance.ActiveTheme);
            Assert.Equal(1, Placeholder(box).Opacity);
            var palette = box.ActualThemeVariant == ThemeVariant.Dark ? BuiltInThemes.HighContrast.Dark : BuiltInThemes.HighContrast.Light;
            Assert.Equal(palette.ForegroundMuted, ((ISolidColorBrush)Placeholder(box).Foreground!).Color);
        }
        finally
        {
            ThemeManager.Instance.SetSystemHighContrast(false);
        }
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0.5, Placeholder(box).Opacity);
        window.Close();
    }
}
