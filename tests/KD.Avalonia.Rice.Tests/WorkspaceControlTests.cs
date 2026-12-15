using System.Text.Json;
using KD.Avalonia.Rice.Controls;

namespace KD.Avalonia.Rice.Tests;

public class WorkspaceControlTests
{
    [Fact]
    public void Timeline_puts_a_header_above_the_first_item_of_every_day()
    {
        var day1 = new DateTime(2026, 10, 29);
        var day2 = new DateTime(2026, 10, 28);
        var slots = RiceTimeline.LayoutSlots([day1, day1, null, day2], groupByDay: true);

        Assert.Equal([day1, null, null, day2], slots.Select(s => s.Day));
        // The line breaks between the days; the item without a time stays with the day before it.
        Assert.Equal([true, false, false, true], slots.Select(s => s.IsFirst));
        Assert.Equal([false, false, true, true], slots.Select(s => s.IsLast));
    }

    [Fact]
    public void Ungrouped_timeline_is_one_strand_without_headers()
    {
        var slots = RiceTimeline.LayoutSlots([new DateTime(2026, 1, 1), new DateTime(2026, 1, 2)], groupByDay: false);

        Assert.All(slots, s => Assert.Null(s.Day));
        Assert.Equal([true, false], slots.Select(s => s.IsFirst));
        Assert.Equal([false, true], slots.Select(s => s.IsLast));
    }

    [Fact]
    public void Day_headers_name_today_and_yesterday()
    {
        var today = new DateTime(2026, 10, 29, 15, 0, 0);

        Assert.Equal(RiceStrings.TimelineToday, RiceTimeline.DayHeader(today.Date.AddHours(1), today));
        Assert.Equal(RiceStrings.TimelineYesterday, RiceTimeline.DayHeader(today.AddDays(-1), today));
        Assert.NotEqual(RiceStrings.TimelineYesterday, RiceTimeline.DayHeader(today.AddDays(-2), today));
    }

    [Theory]
    [InlineData(false, 2, 0, 0)]
    [InlineData(true, 2, 0, 0)]
    [InlineData(true, 0, 3, 2)]
    [InlineData(true, 2, 2, -1)]
    [InlineData(true, 2, 3, -1)]
    public void Kanban_drop_index_accounts_for_the_removed_card(bool sameColumn, int source, int target, int expected)
    {
        Assert.Equal(expected, RiceKanbanBoard.FinalIndex(sameColumn, source, target));
    }

    [Theory]
    [InlineData(3, 3, true, true)]
    [InlineData(2, 3, true, false)]
    [InlineData(3, 3, false, false)]
    [InlineData(9, 0, true, false)]
    public void Kanban_column_is_full_only_with_an_enforced_limit(int count, int limit, bool enforce, bool full)
    {
        Assert.Equal(full, RiceKanbanBoard.IsFull(count, limit, enforce));
    }

    [Fact]
    public void Dock_layout_state_survives_json()
    {
        var state = new RiceDockLayoutState
        {
            Panes = { ["explorer"] = new RiceDockPaneState(260, false), ["output"] = new RiceDockPaneState(140, true) },
        };

        var json = JsonSerializer.Serialize(state, DockLayoutContext.Default.RiceDockLayoutState);
        var back = JsonSerializer.Deserialize(json, DockLayoutContext.Default.RiceDockLayoutState)!;

        Assert.Contains("\"isCollapsed\": true", json);
        Assert.Equal(state.Panes, back.Panes);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(false, null)]
    [InlineData(true, "")]
    [InlineData(0, null)]
    [InlineData(7, "7")]
    [InlineData(99, "99")]
    [InlineData(100, "99+")]
    [InlineData("True", "")]
    [InlineData("false", null)]
    [InlineData("128", "99+")]
    [InlineData("0", null)]
    [InlineData("", "")]
    [InlineData("new", "new")]
    public void Activity_bar_badge_shows_counts_dots_and_text(object? badge, string? expected) =>
        Assert.Equal(expected, RiceActivityBarItem.FormatBadge(badge));
}
