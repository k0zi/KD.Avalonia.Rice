# RicePivotGrid

Sums up records by row and column fields: hours by team and month, sales by product and country. Groups open and close,
every header orders the rows, totals at the right and at the bottom stay in sight.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/pivot-grid-dark.png" />
  <img src="images/pivot-grid.png" alt="RicePivotGrid" width="800" />
</picture>

The fields are functions rather than property names, so it works in trimmed and AOT compiled apps:

```csharp
using KD.Avalonia.Rice.Controls.Pivot;

Grid.RowFields.Add(new PivotField { Header = "Team", Selector = e => ((Entry)e).Team });
Grid.RowFields.Add(new PivotField { Header = "Person", Selector = e => ((Entry)e).Person });
Grid.ColumnFields.Add(new PivotField
{
    Header = "Month",
    Selector = e => ((Entry)e).Date.Month,
    Format = m => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName((int)m!),
});
Grid.Value = new PivotValue { Selector = e => ((Entry)e).Hours, Format = v => v.ToString("N1") };
Grid.ItemsSource = entries;
```

`PivotField`: `Header`, `Selector`, `Comparer` (order of the groups; without one that of the values), `Format`. `PivotValue`:
`Selector`, `Aggregate` (`Sum`, `Count`, `Average`, `Min`, `Max`), `Format`, `Header`. Without a `Value` the items are counted.
The average in a total is that of all its items, not the average of the averages. A cell without items is empty rather
than 0.

A collection that tells about its changes is followed. When a property **of an item** changes, call `Refresh()`. Closed groups
stay closed.

## Use

- Click a column header to order by it: descending, ascending, then the order of the groups again. Rows are ordered within
  their group.
- Click a group, or the arrow before it, to open or close it.
- Double click a cell, or press Enter: `CellActivated` with `RowPath`, `ColumnPath`, `Value` and the `Items` behind it.
- Arrow keys, Home / End and PageUp / PageDown move, with Shift they select; Ctrl + A selects everything, Space opens and
  closes a group, Ctrl + Enter orders by the column of the cell.
- Ctrl + C copies the selected cells with tabs between them, ready for a spreadsheet.

`ToCsv()` returns the whole table, all groups open and without the subtotals: one line per combination of the row fields, `;`
between the columns. Pass `','` for another separator.

## Properties

| Member | Default | Description |
|--------|---------|-------------|
| `ItemsSource` | `null` | The records. |
| `RowFields`, `ColumnFields` | empty | From the outer to the inner group; both can stay empty. |
| `Value` | `null` | What the cells show; `null`: the number of items. |
| `ShowRowTotals`, `ShowColumnTotals` | `true` | The column at the right and the row at the bottom. |
| `ShowHeat` | `false` | Colors the cells by their value; subtotals are compared with subtotals only. |
| `RowHeight` | `32` | |
| `Refresh()`, `ExpandAll()`, `CollapseAll()`, `ToCsv(separator)` | | |

Only the rows in sight are drawn. 100 000 records are added up in 0.1 to 0.2 seconds.

## Styling

The table uses `RiceTrackBrush` (headers and totals), `RiceTimelineRowAltBrush` (subtotals), `RiceSchedulerGridBrush`,
`RiceSelectedRowBrush` and, for the heat, `RiceChartHeatHighBrush`. Texts: `RiceStrings.PivotTotal`, `PivotEmpty` (a group for null), `PivotNoData`.
