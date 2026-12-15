using KD.Avalonia.Rice.Theming;

namespace KD.Avalonia.Rice.Controls;

/// <summary>Modal dialog with a <see cref="ThemeSelector"/> and, when the app allows it, a <see cref="FontSelector"/>; the title bar's theme settings button opens it.</summary>
public partial class ThemeDialog : RiceWindow
{
    public ThemeDialog()
    {
        InitializeComponent();
        Title = RiceStrings.Theme;
        CloseButton.Content = RiceStrings.Close;
        FontLabel.Text = RiceStrings.Font;
        FontPanel.IsVisible = ThemeManager.Instance.HasFontChoice;
        CloseButton.Click += (_, _) => Close();
    }
}
