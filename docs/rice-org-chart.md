# RiceOrgChart

A tree drawn as cards joined by lines: the people or departments of an organization, the folders of a project, the parts
of a product. The cards are your own template; the chart arranges them, zooms, opens and closes branches, and lets the
user drag a card onto another.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/org-chart-dark.png" />
  <img src="images/org-chart.png" alt="RiceOrgChart" width="800" />
</picture>

```xml
<!-- xmlns:org="clr-namespace:KD.Avalonia.Rice.Controls.OrgCharts;assembly=KD.Avalonia.Rice" -->
<org:RiceOrgChart ItemsSource="{Binding TopLevel}" x:DataType="vm:Person"
                  ChildrenBinding="{Binding Reports}" IsExpandedBinding="{Binding IsExpanded}"
                  SelectedItem="{Binding #Root.((vm:MainViewModel)DataContext).Selected}"
                  CanMoveNodes="True" NodeMoving="OnNodeMoving" NodeMoved="OnNodeMoved">
  <org:RiceOrgChart.NodeTemplate>
    <DataTemplate x:DataType="vm:Person">
      <TextBlock Text="{Binding Name}" />
    </DataTemplate>
  </org:RiceOrgChart.NodeTemplate>
</org:RiceOrgChart>
```

`ItemsSource` holds the roots; several are drawn side by side. The items below an item come from `ChildrenBinding`, or from
the `NodeTemplate` when that is a `TreeDataTemplate`. Collections that tell about their changes (`ObservableCollection`) are
followed. `IsExpandedBinding` is optional: without it the chart keeps which cards are open. An item that is reached twice
(or below itself) is shown once.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/org-chart-horizontal-dark.png" />
  <img src="images/org-chart-horizontal.png" alt="From left to right" width="800" />
</picture>

## Moving cards

With `CanMoveNodes` a card is dragged onto its new parent, with everything below it. A card cannot be dropped on itself, on
one below it or on the parent it already has. `NodeMoving` comes first (`Item`, `NewParent`): set `Cancel` to refuse. Then
`NodeMoved` asks **you** to change the data; the chart never does that itself:

```csharp
private void OnNodeMoved(object? sender, OrgChartNodeMovedEventArgs e)
{
    ((Person)e.OldParent).Reports.Remove((Person)e.Item);
    ((Person)e.NewParent).Reports.Add((Person)e.Item);
}
```

## Mouse and keys

| Input | Does |
|-------|------|
| Drag the background, wheel (with Shift sideways) | Look around |
| Ctrl + wheel, pinch, Ctrl + `+` / `-` / `0` | Zoom |
| Click, double click / Enter | Select, `NodeActivated` |
| Arrow keys | To the parent, the first child and the neighbors, as they are drawn |
| Space (`+` / `-`), or the button at the edge of a card | Open or close the branch; closed it shows how many cards are hidden |
| Ctrl + X, then Ctrl + V on another card | Move a card without the mouse; Escape gives up |

## Properties

| Member | Default | Description |
|--------|---------|-------------|
| `ItemsSource` | `null` | The roots. |
| `ChildrenBinding`, `IsExpandedBinding` | `null` | Bindings read on each item. |
| `NodeTemplate` | `null` | Content of a card. |
| `SelectedItem` | `null` | Two way. |
| `Orientation` | `Vertical` | Top down; `Horizontal`: from left to right. |
| `LeafLayout` | `Spread` | `Stacked` lists children without children of their own below each other, so a team of twelve is not twelve cards wide (only top down). |
| `NodeWidth`, `NodeHeight` | `NaN` | Size of every card; `NaN`: that of the largest one. |
| `HorizontalSpacing`, `VerticalSpacing` | `24`, `48` | Between neighbors and between levels (they turn with the orientation). |
| `Zoom` | `1` | 0.2 to 2, two way. |
| `CanMoveNodes` | `false` | Cards can be dragged onto others. |
| `ShowZoomControls`, `IsAnimated` | `true` | The zoom bar; sliding to the new places. |
| `ExpandAll()`, `CollapseAll(keepLevels)`, `ZoomToFit()`, `ZoomIn()`, `ZoomOut()`, `ResetZoom()` | | |
| `BringIntoView(item)` | | Opens the branches above the item and scrolls to it. |

Only the cards in sight exist, so thousands are fine. Screen readers get the tree: every card is a tree item with its level,
open or closed, and can be selected.

## Styling

`RiceOrgChartNode` is a card, with the pseudo classes `:selected`, `:droptarget`, `:moving` and `:haschildren`. Brushes:
`RiceOrgChartNodeBrush`, `RiceOrgChartNodeBorderBrush`, `RiceOrgChartLineBrush`, `RiceOrgChartDropBrush`. Texts:
`RiceStrings.OrgChartExpand`, `OrgChartCollapse`.
