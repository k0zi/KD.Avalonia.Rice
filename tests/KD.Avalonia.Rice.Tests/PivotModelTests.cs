using System.Diagnostics;
using System.Globalization;
using KD.Avalonia.Rice.Controls.Pivot;

namespace KD.Avalonia.Rice.Tests;

public class PivotModelTests
{
    private sealed record Work(string? Person, string Project, int Month, double? Hours);

    private static readonly PivotField Person = new() { Header = "Person", Selector = w => ((Work)w).Person };
    private static readonly PivotField Project = new() { Header = "Project", Selector = w => ((Work)w).Project };
    private static readonly PivotField Month = new()
    {
        Header = "Month",
        Selector = w => ((Work)w).Month,
        Format = m => CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName((int)m!),
    };

    private static readonly Work[] Data =
    [
        new("Cili", "Web", 2, 4), new("Anna", "Web", 1, 10), new("Anna", "Web", 1, 2), new("Anna", "App", 2, 6),
        new("Bela", "Web", 1, 8), new(null, "App", 2, 1), new("Bela", "App", 3, null),
    ];

    private static PivotModel Model(PivotAggregate aggregate = PivotAggregate.Sum, IEnumerable<object>? data = null,
        PivotField[]? rows = null, PivotField[]? columns = null) =>
        new(data ?? Data, rows ?? [Person, Project], columns ?? [Month], new PivotValue { Selector = w => ((Work)w).Hours, Aggregate = aggregate });

    private static PivotGroup Row(PivotModel model, params string[] path) =>
        path.Aggregate(model.Rows, (group, text) => group.Children.Single(c => c.Text == text));

    private static double? At(PivotModel model, PivotGroup row, string? month) =>
        model.Get(row, month is null ? model.Columns : model.LeafColumns.Single(c => c.Text == month));

    [Fact]
    public void Totals_are_summed_by_row_column_and_all()
    {
        var model = Model();

        Assert.Equal(["January", "February", "March"], model.LeafColumns.Select(c => c.Text));
        Assert.Equal(12, At(model, Row(model, "Anna", "Web"), "January"));
        Assert.Equal((12, 6, 18), (At(model, Row(model, "Anna"), "January"), At(model, Row(model, "Anna"), "February"), At(model, Row(model, "Anna"), null)));
        Assert.Equal((20, 11, 31), (At(model, model.Rows, "January"), At(model, model.Rows, "February"), At(model, model.Rows, null)));
    }

    [Fact]
    public void An_empty_cell_is_empty_and_not_zero()
    {
        var model = Model();

        Assert.Null(At(model, Row(model, "Anna", "Web"), "February"));
        Assert.Null(At(model, Row(model, "Bela", "App"), "March")); // an item without a value
        Assert.Equal("", model.Format(null));
        Assert.Equal("0", model.Format(0));
    }

    [Fact]
    public void Totals_of_averages_and_counts_come_from_the_items()
    {
        var average = Model(PivotAggregate.Average);
        Assert.Equal(6, At(average, Row(average, "Anna", "Web"), "January"));
        Assert.Equal(6, At(average, Row(average, "Anna"), null)); // (10 + 2 + 6) / 3
        Assert.Equal(31.0 / 6, At(average, average.Rows, null));

        var count = Model(PivotAggregate.Count);
        Assert.Equal((3, 6), (At(count, Row(count, "Anna"), null), At(count, count.Rows, null)));
        var (min, max) = (Model(PivotAggregate.Min), Model(PivotAggregate.Max));
        Assert.Equal((2, 10), (At(min, Row(min, "Anna"), null), At(max, Row(max, "Anna"), null)));

        // Without a selector all items count.
        var all = new PivotModel(Data, [Person], [], null);
        Assert.Equal(7, all.Get(all.Rows, all.LeafColumns.Single()));
    }

    [Fact]
    public void Groups_are_in_order_and_a_missing_key_is_last()
    {
        var model = Model();

        Assert.Equal(["Anna", "Bela", "Cili", RiceStrings.PivotEmpty], model.Rows.Children.Select(c => c.Text));
        Assert.Equal(["Anna", "App", "Web", "Bela", "App", "Web", "Cili", "Web", RiceStrings.PivotEmpty, "App"], model.VisibleRows().Select(r => r.Text));
        Row(model, "Anna").IsExpanded = false;
        Assert.Equal(["Anna", "Bela"], model.VisibleRows().Take(2).Select(r => r.Text));
    }

    [Fact]
    public void Rows_are_ordered_by_a_column_within_their_groups()
    {
        var model = Model();
        model.SortRows(model.Columns, descending: true);
        Assert.Equal(["Anna", "Web", "App", "Bela", "Web", "App", "Cili", "Web", RiceStrings.PivotEmpty, "App"], model.VisibleRows().Select(r => r.Text));

        model.SortRows(model.LeafColumns[1], descending: false); // February; Bela has nothing in it
        Assert.Equal([RiceStrings.PivotEmpty, "Cili", "Anna", "Bela"], model.Rows.Children.Select(r => r.Text));

        model.SortRows(null, descending: true);
        Assert.Equal(["Cili", "Bela", "Anna", RiceStrings.PivotEmpty], model.Rows.Children.Select(r => r.Text));
    }

    [Fact]
    public void Nested_columns_know_their_place()
    {
        var model = Model(rows: [Person], columns: [Project, Month]);

        Assert.Equal(["App / February", "App / March", "Web / January", "Web / February"], model.LeafColumns.Select(model.ColumnName));
        Assert.Equal([(0, 2), (2, 2)], model.Columns.Children.Select(c => (c.Index, c.Span)));
    }

    [Fact]
    public void A_cell_knows_its_items()
    {
        var model = Model();

        Assert.Equal([Data[1], Data[2]], model.ItemsOf(Row(model, "Anna", "Web"), model.LeafColumns[0]));
        Assert.Equal([Data[5]], model.ItemsOf(Row(model, RiceStrings.PivotEmpty), model.Columns));
        Assert.Equal(7, model.ItemsOf(model.Rows, model.Columns).Count);
    }

    [Fact]
    public void Nothing_to_sum_up()
    {
        var model = Model(data: []);

        Assert.True(model.IsEmpty);
        Assert.Empty(model.VisibleRows());
        Assert.Empty(model.LeafColumns);
        Assert.Null(model.Get(model.Rows, model.Columns));
        Assert.Equal("Person;Project;Total\r\nTotal;;\r\n", model.ToCsv(';', rowTotals: true, columnTotals: true));
    }

    [Fact]
    public void Csv_has_every_field_and_quotes_what_needs_it()
    {
        Work[] data = [new("O\"Neil; Pat", "Line\nbreak", 1, 1234.5), new("Anna", "Web", 2, 3)];
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("hu-HU");
            Assert.Equal(
                "Person;Project;January;February;Total\r\n" +
                "Anna;Web;;3;3\r\n" +
                "\"O\"\"Neil; Pat\";\"Line\nbreak\";1234,5;;1234,5\r\n" +
                "Total;;1234,5;3;1237,5\r\n",
                Model(data: data).ToCsv(';', rowTotals: true, columnTotals: true));
            Assert.Contains("\"1234,5\"", Model(data: data).ToCsv(',', rowTotals: false, columnTotals: false));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void A_hundred_thousand_items_are_added_up_fast()
    {
        const long Limit = 1500;
        var random = new Random(7);
        var data = Enumerable.Range(0, 100_000)
            .Select(_ => (object)new Work($"person {random.Next(200)}", $"project {random.Next(30)}", random.Next(1, 13), random.Next(1, 9)))
            .ToList();

        // 100–200 ms in a Release build; the limit is for a Debug build next to the other tests on a busy machine.
        var best = long.MaxValue;
        for (var run = 0; run < 5 && best >= Limit; run++)
        {
            var clock = Stopwatch.StartNew();
            Model(data: data);
            best = Math.Min(best, clock.ElapsedMilliseconds);
        }

        Assert.True(best < Limit, $"{best} ms");
    }
}
