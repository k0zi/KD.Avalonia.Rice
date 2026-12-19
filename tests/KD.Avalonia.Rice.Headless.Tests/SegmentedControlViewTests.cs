using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Headless.Tests;

public class SegmentedControlViewTests
{
    [AvaloniaTheory]
    [InlineData(null, 0)]
    [InlineData(SelectionMode.Single, -1)]
    public void Nothing_is_selected_at_first_only_when_asked(SelectionMode? mode, int expected)
    {
        // As XAML creates it: the order of the attributes does not matter then.
        var control = new RiceSegmentedControl();
        control.BeginInit();
        control.ItemsSource = new[] { "1", "2", "3" };
        if (mode is { } chosen)
            control.SelectionMode = chosen;
        control.EndInit();
        var window = new RiceWindow { Content = control };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(expected, control.SelectedIndex);
        window.Close();
    }
}
