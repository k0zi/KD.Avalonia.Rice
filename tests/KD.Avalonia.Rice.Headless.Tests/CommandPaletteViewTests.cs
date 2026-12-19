using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Headless.Tests;

public class CommandPaletteViewTests
{
    [AvaloniaFact]
    public void Delete_takes_a_removable_entry_away_and_backspace_edits_the_search()
    {
        var recent = new ObservableCollection<string> { "alpha.cs", "beta.cs", "gamma.cs" };
        var removed = new List<string>();
        RiceCommandItem Entry(string name) => new(name, () => { }) { Remove = () => { removed.Add(name); recent.Remove(name); } };
        var palette = new RiceCommandPalette { Commands = [.. recent.Select(Entry), new RiceCommandItem("Settings", () => { })] };
        var window = new Window { Width = 600, Height = 400, Content = palette };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var search = palette.GetVisualDescendants().OfType<TextBox>().First();
        search.Focus();

        Assert.Equal("alpha.cs", palette.SelectedMatch!.Command.Title);
        window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        Assert.Equal(["alpha.cs"], removed);
        Assert.Equal(["beta.cs", "gamma.cs", "Settings"], palette.Matches.Select(m => m.Command.Title));
        Assert.Equal("beta.cs", palette.SelectedMatch!.Command.Title); // the next one takes its place

        // a search typed: Backspace edits it, Delete with the caret inside it deletes a character
        window.KeyTextInput("gx");
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("g", palette.Query);
        Assert.Equal(["alpha.cs"], removed);
        search.CaretIndex = 0;
        window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(string.Empty, palette.Query ?? string.Empty);
        Assert.Equal(["alpha.cs"], removed);

        // an entry without Remove stays
        palette.SelectedMatch = palette.Matches.Single(m => m.Command.Title == "Settings");
        window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        Assert.Contains(palette.Matches, m => m.Command.Title == "Settings");
        Assert.Equal(["beta.cs", "gamma.cs"], recent);
    }
}
