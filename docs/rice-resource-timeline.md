# RiceResourceTimeline

A row per resource – people, rooms, machines – and the days from left to right: who is away when, what is booked. For the
appointments of one person use the [RiceScheduler](rice-scheduler.md), for tasks that depend on each other the
[gantt chart](rice-charts.md).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/resource-timeline-dark.png" />
  <img src="images/resource-timeline.png" alt="RiceResourceTimeline" width="800" />
</picture>

```xml
<!-- xmlns:sched="clr-namespace:KD.Avalonia.Rice.Controls.Scheduling;assembly=KD.Avalonia.Rice" -->
<sched:RiceResourceTimeline ResourcesSource="{Binding Team}" ItemsSource="{Binding Absences}" Scale="Month"
                            ResourceHeader="Team" OverlapThreshold="3" IsReadOnly="False"
                            ItemChanging="OnChanging" RangeSelected="OnRangeSelected">
  <sched:RiceResourceTimeline.ResourceTemplate>
    <DataTemplate x:DataType="vm:Person">
      <TextBlock Text="{Binding Name}" VerticalAlignment="Center" />
    </DataTemplate>
  </sched:RiceResourceTimeline.ResourceTemplate>
</sched:RiceResourceTimeline>
```

```csharp
Absences.Add(new RiceTimelineBar
{
    Resource = anna,                                  // an item of ResourcesSource
    Title = "Vacation",
    Start = new DateTime(2026, 10, 5),
    End = new DateTime(2026, 10, 10),                 // exclusive: to the 9th
    Style = TimelineBarStyle.Hatched,                 // e.g. not approved yet
    Tag = request,
});
```

Bars of a resource that overlap are put below each other and make its row higher. The header and the column of the
resources stay in place while scrolling. `Week` and `Month` show single days, `Quarter` narrow ones and `Year` the weeks.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/resource-timeline-quarter-dark.png" />
  <img src="images/resource-timeline-quarter.png" alt="A quarter" width="800" />
</picture>

With an `OverlapThreshold` the header counts the resources with a bar on each day and marks the days that reach it.
`DayKindSelector` colors days off and holidays; without it the weekend is shaded.

## Editing

Bars can only be changed with `IsReadOnly="False"`; a single bar is locked with its own `IsReadOnly`. Selecting days works either way.

- **Drag** a bar to other days or to another row; **drag its ends** to make it longer or shorter. Whole days only.
- **Drag over empty days** of a row to select them: `RangeSelected` (`Resource`, `Start`, `End`), e.g. to add a bar.
- Before a change `ItemChanging` is raised (`Item`, `NewResource`, `NewStart`, `NewEnd`): set `Cancel` to refuse it. Otherwise
  the bar is changed and `ItemChanged` follows.

Keys: the arrows go from bar to bar, Ctrl + arrows move the selected bar, Ctrl + Shift + Left / Right make it longer or
shorter, Shift + arrows select days, Enter activates (a bar, or the selected days), PageUp / PageDown page, Home goes to
today, Escape gives up.

## Properties

| Member | Default | Description |
|--------|---------|-------------|
| `ResourcesSource`, `ResourceTemplate`, `ResourceHeader` | `null` | The rows, their content and the header above them. |
| `ItemsSource` | `null` | The `RiceTimelineBar`s. |
| `Scale` | `Month` | `Week`, `Month`, `Quarter`, `Year` (two way; the header has a switch). |
| `DisplayDate` | today | A day of the shown period (two way). |
| `FirstDayOfWeek` | culture | Where weeks begin. |
| `SelectedItem` | `null` | The selected bar (two way). |
| `ResourceColumnWidth` | `200` | The user can drag the edge of the column. |
| `RowHeight` | `40` | Of a row whose bars do not overlap. |
| `OverlapThreshold` | `0` | 0: no counting. |
| `DayKindSelector` | `null` | `Func<DateTime, SchedulerDayKind>`: `Normal`, `DayOff`, `Holiday`. |
| `IsReadOnly` | `true` | Bars cannot be dragged. |
| `CanSelectRange`, `ShowToolbar` | `true` | Selecting empty days; the header with the title and the buttons. |
| `GoToToday()`, `Next()`, `Previous()` | | Like the header buttons. |

`RiceTimelineBar`: `Resource`, `Title`, `Description` (in the tooltip), `Start`, `End`, `Color` (null: the accent), `Style`,
`IsReadOnly`, `Tag`; read only `LastDay`. Changes of the properties show up at once.

Only the rows and bars in sight exist: a thousand resources with ten thousand bars are fine.

## Styling

`RiceTimelineBarView` is a bar. Brushes: `RiceTimelineHeaderBrush`, `RiceTimelineRowAltBrush`, `RiceTimelineOverlapBrush`, and
`RiceSchedulerOffHoursBrush`, `RiceSchedulerHolidayBrush`, `RiceSchedulerSelectionBrush`, `RiceSchedulerNowBrush` shared with
the scheduler. The bar has the pseudo classes `:selected`, `:dragging`, `:hatched`, `:continues-before` and `:continues-after`. Texts: `RiceStrings.TimelineQuarter`, `TimelineQuarterName` and those of the scheduler.
