using System.Globalization;

namespace KD.Avalonia.Rice.Controls.Scheduling;

/// <summary>How much time a <see cref="RiceResourceTimeline"/> shows at once.</summary>
public enum TimelineScale
{
    Week,
    Month,
    Quarter,
    Year,
}

/// <summary>A bar in its row: from and to in days from the first one shown, and its lane (0 is the top one).</summary>
internal sealed record TimelinePlacement(RiceTimelineBar Bar, double From, double To, int Lane, bool ContinuesBefore, bool ContinuesAfter);

/// <summary>A resource with its bars.</summary>
internal sealed class TimelineRow(object resource)
{
    public object Resource { get; } = resource;

    /// <summary>All bars by their start, also the ones outside the time shown.</summary>
    public List<RiceTimelineBar> Bars { get; } = [];

    public List<TimelinePlacement> Placements { get; } = [];

    public int Lanes { get; set; }

    public double Top { get; set; }

    public double Height { get; set; }

    public double Bottom => Top + Height;
}

/// <summary>
/// The days of a timeline, the lanes of its bars and the rows in sight; no UI. Days are counted on the calendar and not
/// in hours of real time, so the days on which the clocks change are as wide as the others.
/// </summary>
internal static class TimelineLayout
{
    public const double LaneHeight = 26;
    public const double LaneGap = 3;
    public const double RowPadding = 6;

    /// <summary>The days a scale shows around a date.</summary>
    public static (DateTime Start, int Days) VisibleRange(TimelineScale scale, DateTime date, DayOfWeek firstDay)
    {
        date = date.Date;
        switch (scale)
        {
            case TimelineScale.Week:
                return (SchedulerLayout.StartOfWeek(date, firstDay), 7);
            case TimelineScale.Month:
                return (new DateTime(date.Year, date.Month, 1), DateTime.DaysInMonth(date.Year, date.Month));
            case TimelineScale.Quarter:
                var start = new DateTime(date.Year, (date.Month - 1) / 3 * 3 + 1, 1);
                return (start, (start.AddMonths(3) - start).Days);
            default:
                return (new DateTime(date.Year, 1, 1), DateTime.IsLeapYear(date.Year) ? 366 : 365);
        }
    }

    public static DateTime Step(TimelineScale scale, DateTime date, int direction) => scale switch
    {
        TimelineScale.Week => date.AddDays(7 * direction),
        TimelineScale.Month => date.AddMonths(direction),
        TimelineScale.Quarter => date.AddMonths(3 * direction),
        _ => date.AddYears(direction),
    };

    /// <summary>The least width of a day, for readable numbers; a narrower timeline scrolls sideways.</summary>
    public static double MinDayWidth(TimelineScale scale) => scale switch
    {
        TimelineScale.Week => 80,
        TimelineScale.Month => 28,
        TimelineScale.Quarter => 18,
        _ => 4,
    };

    /// <summary>The number of the week a day is in: ISO 8601 for weeks from Monday, else by the rule of the culture.</summary>
    public static int WeekNumber(DateTime date, DayOfWeek firstDay, CultureInfo culture) => firstDay == DayOfWeek.Monday
        ? ISOWeek.GetWeekOfYear(date)
        : culture.Calendar.GetWeekOfYear(date, culture.DateTimeFormat.CalendarWeekRule, firstDay);

    /// <summary>A row per resource with its bars; bars of other resources are left out.</summary>
    public static List<TimelineRow> Rows(IEnumerable<object> resources, IEnumerable<RiceTimelineBar> bars)
    {
        var rows = new List<TimelineRow>();
        var byResource = new Dictionary<object, TimelineRow>();
        foreach (var resource in resources)
        {
            var row = new TimelineRow(resource);
            rows.Add(row);
            byResource.TryAdd(resource, row);
        }
        foreach (var bar in bars)
            if (bar.Resource is { } resource && byResource.TryGetValue(resource, out var row))
                row.Bars.Add(bar);
        foreach (var row in rows)
            row.Bars.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : b.ShownEnd.CompareTo(a.ShownEnd));
        return rows;
    }

    /// <summary>
    /// Places the bars of the rows in the days from <paramref name="start"/>: one takes the first lane that is free when it
    /// starts, and a row is as high as its lanes need. Returns the height of all rows.
    /// </summary>
    public static double Place(IReadOnlyList<TimelineRow> rows, DateTime start, int days, double rowHeight)
    {
        var end = start.AddDays(days);
        double top = 0;
        var laneEnds = new List<DateTime>();
        foreach (var row in rows)
        {
            row.Placements.Clear();
            laneEnds.Clear();
            foreach (var bar in row.Bars)
            {
                if (bar.Start >= end || bar.ShownEnd <= start)
                    continue;
                var lane = laneEnds.FindIndex(e => e <= bar.Start);
                if (lane < 0)
                {
                    lane = laneEnds.Count;
                    laneEnds.Add(default);
                }
                laneEnds[lane] = bar.ShownEnd;
                row.Placements.Add(new TimelinePlacement(bar, Math.Max(0, (bar.Start - start).TotalDays),
                    Math.Min(days, (bar.ShownEnd - start).TotalDays), lane, bar.Start < start, bar.ShownEnd > end));
            }
            row.Lanes = laneEnds.Count;
            row.Top = top;
            row.Height = Math.Max(rowHeight, row.Lanes * (LaneHeight + LaneGap) - LaneGap + 2 * RowPadding);
            top += row.Height;
        }
        return top;
    }

    /// <summary>How many of the placed bars are on each day.</summary>
    public static int[] Counts(IEnumerable<TimelineRow> rows, int days)
    {
        var counts = new int[days];
        foreach (var placement in rows.SelectMany(r => r.Placements))
            for (var d = (int)placement.From; d < Math.Min(days, (int)Math.Ceiling(placement.To)); d++)
                counts[d]++;
        return counts;
    }

    /// <summary>The first and last row that reach into a stretch of the height; (0, -1) when there are none.</summary>
    public static (int First, int Last) RowsBetween(IReadOnlyList<TimelineRow> rows, double from, double to)
    {
        if (rows.Count == 0 || to <= 0 || from >= rows[^1].Bottom)
            return (0, -1);
        var first = RowAt(rows, Math.Max(0, from));
        var last = RowAt(rows, Math.Min(to, rows[^1].Bottom - 0.001));
        return (first, last);
    }

    /// <summary>The row at a height; -1 above the first or below the last one.</summary>
    public static int RowAt(IReadOnlyList<TimelineRow> rows, double y)
    {
        if (rows.Count == 0 || y < 0 || y >= rows[^1].Bottom)
            return -1;
        var (low, high) = (0, rows.Count - 1);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (rows[middle].Top <= y)
                low = middle;
            else
                high = middle - 1;
        }
        return low;
    }
}
