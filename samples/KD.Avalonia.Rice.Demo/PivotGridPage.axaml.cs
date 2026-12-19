using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using KD.Avalonia.Rice.Controls.Pivot;
using KD.Avalonia.Rice.Notifications;

namespace KD.Avalonia.Rice.Demo;

public partial class PivotGridPage : UserControl
{
    private sealed record Entry(string Team, string Person, string Project, int Month, double Hours);

    public PivotGridPage()
    {
        InitializeComponent();
        Grid.RowFields.Add(new PivotField { Header = "Team", Selector = e => ((Entry)e).Team });
        Grid.RowFields.Add(new PivotField { Header = "Person", Selector = e => ((Entry)e).Person });
        Grid.ColumnFields.Add(new PivotField { Header = "Quarter", Selector = e => (((Entry)e).Month + 2) / 3, Format = q => $"Q{q}" });
        Grid.ColumnFields.Add(new PivotField
        {
            Header = "Month",
            Selector = e => ((Entry)e).Month,
            Format = m => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName((int)m!),
        });
        ShowValue();
        Grid.ItemsSource = Entries();
        Grid.ShowHeat = true;

        AggregateSwitch.SelectionChanged += (_, _) => ShowValue();
        HeatBox.IsCheckedChanged += (_, _) => Grid.ShowHeat = HeatBox.IsChecked == true;
        TotalsBox.IsCheckedChanged += (_, _) => Grid.ShowRowTotals = Grid.ShowColumnTotals = TotalsBox.IsChecked == true;
        ExpandButton.Click += (_, _) => Grid.ExpandAll();
        CollapseButton.Click += (_, _) => Grid.CollapseAll();
        CsvButton.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
                await clipboard.SetTextAsync(Grid.ToCsv());
            RiceToast.ShowSuccess("The table is on the clipboard.");
        };
        Grid.CellActivated += (_, e) => RiceToast.ShowInfo(
            string.Join("\n", e.Items.Cast<Entry>().GroupBy(i => i.Project).Select(g => $"{g.Key}: {g.Sum(i => i.Hours):N0} h")),
            string.Join(" / ", e.RowPath.DefaultIfEmpty("Total")));
    }

    private void ShowValue() => Grid.Value = AggregateSwitch.SelectedIndex switch
    {
        1 => new PivotValue { Selector = e => ((Entry)e).Hours, Aggregate = PivotAggregate.Average, Format = v => v.ToString("N1", CultureInfo.CurrentCulture) },
        2 => new PivotValue { Aggregate = PivotAggregate.Count },
        _ => new PivotValue { Selector = e => ((Entry)e).Hours, Format = v => v.ToString("N0", CultureInfo.CurrentCulture) },
    };

    private static List<object> Entries()
    {
        var random = new Random(11);
        (string Team, string[] People)[] teams =
        [
            ("Desktop", ["Anna Berg", "Tom Reed", "Mia Costa"]),
            ("Server", ["Ruth Cohen", "Leo Marin", "Ines Duarte"]),
            ("Design", ["Karl Holm", "Nora Quinn"]),
        ];
        string[] projects = ["Website", "Mobile app", "Maintenance"];
        var entries = new List<object>();
        foreach (var (team, people) in teams)
            foreach (var person in people)
                for (var month = 1; month <= 6; month++)
                    foreach (var project in projects)
                        if (random.Next(4) > 0)
                            entries.Add(new Entry(team, person, project, month, random.Next(10, 70)));
        return entries;
    }
}
