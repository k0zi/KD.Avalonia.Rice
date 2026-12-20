using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>The property grid's editors, for a type registered as trimmed and native AOT apps do.</summary>
public class PropertyGridViewTests
{
    private static (RicePropertyGrid Grid, T Target) Show<T>(T target) where T : class
    {
        var grid = new RicePropertyGrid { SelectedObject = target };
        new Window { Width = 500, Height = 400, Content = grid }.Show();
        Dispatcher.UIThread.RunJobs();
        return (grid, target);
    }

    [AvaloniaFact]
    public void An_enum_lists_its_values_and_writes_the_chosen_one()
    {
        RicePropertyGrid.RegisterType<Sample>();
        var (grid, sample) = Show(new Sample { Level = Level.High });
        var box = grid.GetVisualDescendants().OfType<ComboBox>().Single();

        Assert.Equal([Level.Low, Level.Middle, Level.High], box.Items.Cast<Level>());
        Assert.Equal(Level.High, box.SelectedItem);

        box.SelectedIndex = 0;
        Assert.Equal(Level.Low, sample.Level);
    }

    [AvaloniaFact]
    public void A_registered_type_shows_the_same_rows_as_any_other()
    {
        RicePropertyGrid.RegisterType<Sample>();
        var (registered, _) = Show(new Sample());
        var (other, _) = Show(new Unregistered());

        Assert.Equal(Names(other), Names(registered));
        Assert.Equal(["Level", "Title"], Names(registered));

        static List<string?> Names(Visual grid) => grid.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.Classes.Contains("rice-property-name")).Select(t => t.Text).ToList();
    }

    // Not in declaration order, with a byte underneath: the values are listed in the order of their numbers.
    private enum Level : byte { High = 9, Low = 1, Middle = 5 }

    private class Sample
    {
        public Level Level { get; set; }

        public string Title { get; set; } = "";
    }

    private class Unregistered
    {
        public Level Level { get; set; }

        public string Title { get; set; } = "";
    }
}
