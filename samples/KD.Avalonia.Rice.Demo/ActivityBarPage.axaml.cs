using Avalonia.Controls;
using Avalonia.Interactivity;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Notifications;

namespace KD.Avalonia.Rice.Demo;

public partial class ActivityBarPage : UserControl
{
    public ActivityBarPage()
    {
        InitializeComponent();
        // No selection (the open item clicked again) hides the panel.
        LeftBar.SelectionChanged += (_, _) => ShowPanel(LeftBar, LeftPanel, LeftPanelTitle, LeftPanelText);
        RightBar.SelectionChanged += (_, _) => ShowPanel(RightBar, RightPanel, RightPanelTitle, RightPanelText);
        ClearBadgeButton.Click += (_, _) => NotificationsItem.Badge = null;
        ShowPanel(LeftBar, LeftPanel, LeftPanelTitle, LeftPanelText);
    }

    private static void ShowPanel(RiceActivityBar bar, Control panel, TextBlock title, TextBlock text)
    {
        panel.IsVisible = bar.SelectedItem is RiceActivityBarItem;
        if (bar.SelectedItem is not RiceActivityBarItem item)
            return;
        var name = item.Header as string ?? "";
        title.Text = name.ToUpperInvariant();
        text.Text = item.Badge is null ? $"The {name.ToLowerInvariant()} view." : $"The {name.ToLowerInvariant()} view, badge: {item.Badge}.";
    }

    private void OnAccountClicked(object? sender, RoutedEventArgs e) => RiceToast.ShowInfo("Signed in as demo user.", "Account");

    private void OnManageClicked(object? sender, RoutedEventArgs e) => RiceToast.ShowInfo("Footer items are buttons, not views.", "Manage");
}
