using System.Diagnostics;
using System.Globalization;
using KD.Avalonia.Rice.Controls.Scheduling;

namespace KD.Avalonia.Rice.Tests;

public class TimelineLayoutTests
{
    private static RiceTimelineBar Bar(object? resource, DateTime start, DateTime end) =>
        new() { Resource = resource, Title = $"{resource}", Start = start, End = end };

    private static (List<TimelineRow> Rows, int[] Counts) Place(DateTime start, int days, object[] resources, params RiceTimelineBar[] bars)
    {
        var rows = TimelineLayout.Rows(resources, bars);
        TimelineLayout.Place(rows, start, days, 40);
        return (rows, TimelineLayout.Counts(rows, days));
    }

    [Theory]
    [InlineData(TimelineScale.Week, "2026-10-12", 7)]
    [InlineData(TimelineScale.Month, "2026-10-01", 31)]
    [InlineData(TimelineScale.Quarter, "2026-10-01", 92)]
    [InlineData(TimelineScale.Year, "2026-01-01", 365)]
    public void Every_scale_places_a_bar_by_its_days(TimelineScale scale, string expectedStart, int expectedDays)
    {
        var (start, days) = TimelineLayout.VisibleRange(scale, new DateTime(2026, 10, 15, 9, 0, 0), DayOfWeek.Monday);
        Assert.Equal((DateTime.Parse(expectedStart, CultureInfo.InvariantCulture), expectedDays), (start, days));

        var (rows, _) = Place(start, days, ["a"], Bar("a", new DateTime(2026, 10, 14), new DateTime(2026, 10, 17)));

        var placement = Assert.Single(rows[0].Placements);
        Assert.Equal((new DateTime(2026, 10, 14) - start).Days, placement.From);
        Assert.Equal(3, placement.To - placement.From);
        Assert.False(placement.ContinuesBefore || placement.ContinuesAfter);
    }

    [Fact]
    public void Steps_keep_to_the_calendar()
    {
        var date = new DateTime(2028, 2, 29);
        Assert.Equal(new DateTime(2028, 3, 7), TimelineLayout.Step(TimelineScale.Week, date, 1));
        Assert.Equal(new DateTime(2028, 1, 29), TimelineLayout.Step(TimelineScale.Month, date, -1));
        Assert.Equal(new DateTime(2028, 5, 29), TimelineLayout.Step(TimelineScale.Quarter, date, 1));
        Assert.Equal(new DateTime(2029, 2, 28), TimelineLayout.Step(TimelineScale.Year, date, 1));
    }

    [Fact]
    public void Bars_that_reach_out_of_the_time_are_cut_and_marked()
    {
        var start = new DateTime(2026, 10, 1);
        var (rows, _) = Place(start, 31, ["a"],
            Bar("a", new DateTime(2026, 9, 20), new DateTime(2026, 10, 3)),
            Bar("a", new DateTime(2026, 10, 30), new DateTime(2026, 11, 5)),
            Bar("a", new DateTime(2026, 9, 1), new DateTime(2026, 10, 1)),
            Bar("a", new DateTime(2026, 11, 1), new DateTime(2026, 11, 2)));

        Assert.Equal([(0, 2, true, false), (29, 31, false, true)],
            rows[0].Placements.Select(p => (p.From, p.To, p.ContinuesBefore, p.ContinuesAfter)));
    }

    [Fact]
    public void Bars_that_follow_each_other_do_not_overlap()
    {
        var start = new DateTime(2026, 10, 1);
        var (rows, counts) = Place(start, 31, ["a", "b"],
            Bar("a", start.AddDays(2), start.AddDays(4)),
            Bar("a", start.AddDays(4), start.AddDays(6)),
            Bar("b", start.AddDays(5), start.AddDays(5))); // no end: one day

        Assert.Equal([0, 0, 1, 1, 1, 2, 0], counts[..7]);
        Assert.Equal(1, rows[0].Lanes);
    }

    [Fact]
    public void Bars_that_overlap_in_a_row_are_below_each_other_and_make_it_higher()
    {
        var start = new DateTime(2026, 10, 1);
        var (rows, _) = Place(start, 31, ["a", "b"],
            Bar("a", start, start.AddDays(5)),
            Bar("a", start.AddDays(1), start.AddDays(3)),
            Bar("a", start.AddDays(2), start.AddDays(4)),
            Bar("a", start.AddDays(3), start.AddDays(6)));

        Assert.Equal([0, 1, 2, 1], rows[0].Placements.Select(p => p.Lane));
        Assert.True(rows[0].Height > 40);
        Assert.Equal((rows[0].Height, 40), (rows[1].Top, rows[1].Height));
    }

    [Fact]
    public void Bars_of_unknown_resources_are_left_out()
    {
        var start = new DateTime(2026, 10, 1);
        var (rows, counts) = Place(start, 31, ["a"], Bar("x", start, start.AddDays(3)), Bar(null, start, start.AddDays(3)));

        Assert.Empty(rows[0].Placements);
        Assert.All(counts, c => Assert.Equal(0, c));
    }

    [Theory]
    [InlineData(2026, 3, 29)]
    [InlineData(2026, 10, 25)]
    public void The_days_on_which_the_clocks_change_are_as_wide_as_others(int year, int month, int day)
    {
        var date = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Local);
        var (start, days) = TimelineLayout.VisibleRange(TimelineScale.Month, date, DayOfWeek.Monday);
        var (rows, _) = Place(start, days, ["a"],
            Bar("a", date, date.AddDays(1)), Bar("a", date.AddDays(1), date.AddDays(2)));

        Assert.Equal([1.0, 1.0], rows[0].Placements.Select(p => p.To - p.From));
        Assert.Equal(day - 1, rows[0].Placements[0].From);
    }

    [Fact]
    public void Rows_in_sight_are_found()
    {
        var rows = TimelineLayout.Rows(Enumerable.Range(0, 1000).Cast<object>(), []);
        Assert.Equal(40_000, TimelineLayout.Place(rows, new DateTime(2026, 1, 1), 31, 40));

        Assert.Equal((0, 9), TimelineLayout.RowsBetween(rows, 0, 400 - 0.5));
        Assert.Equal((12, 15), TimelineLayout.RowsBetween(rows, 500, 630));
        Assert.Equal((999, 999), TimelineLayout.RowsBetween(rows, 39_970, 45_000));
        Assert.Equal((0, -1), TimelineLayout.RowsBetween(rows, 40_000, 41_000));
        Assert.Equal((0, -1), TimelineLayout.RowsBetween([], 0, 100));
        Assert.Equal(-1, TimelineLayout.RowAt(rows, 40_000));
    }

    [Fact]
    public void Weeks_are_numbered_by_iso_from_monday()
    {
        Assert.Equal(53, TimelineLayout.WeekNumber(new DateTime(2027, 1, 1), DayOfWeek.Monday, CultureInfo.InvariantCulture));
        Assert.Equal(1, TimelineLayout.WeekNumber(new DateTime(2027, 1, 4), DayOfWeek.Monday, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Ten_thousand_bars_are_placed_fast()
    {
        var random = new Random(3);
        var resources = Enumerable.Range(0, 1000).Cast<object>().ToArray();
        var bars = Enumerable.Range(0, 10_000).Select(_ =>
        {
            var from = new DateTime(2026, 1, 1).AddDays(random.Next(360));
            return Bar(resources[random.Next(1000)], from, from.AddDays(random.Next(1, 15)));
        }).ToArray();
        var best = Enumerable.Range(0, 5).Min(_ =>
        {
            var clock = Stopwatch.StartNew();
            Place(new DateTime(2026, 1, 1), 365, resources, bars);
            return clock.ElapsedMilliseconds;
        });
        // About 15 ms alone in a Release build; the limit is for a busy machine with the other tests beside it.
        Assert.True(best < 1000, $"{best} ms");
    }
}
