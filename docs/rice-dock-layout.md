# RiceDockLayout

Docking layout like Visual Studio's: tool windows and documents (`RiceDockPane`) in tab groups, split around a
document area. Everything can be rearranged with the mouse: drag a pane to another edge, next to another group, into
its tabs or out into a window of its own; hide tool windows to strips at the edges, close panes and show them again,
add new ones from code. The whole arrangement is saved and restored.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/dock-layout-dark.png" />
  <img src="images/dock-layout.png" alt="RiceDockLayout" width="800" />
</picture>

```xml
<rice:RiceDockLayout LayoutKey="main">
  <rice:RiceDockPane Name="Explorer" Header="Explorer" Dock="Left" Size="240"
                     Icon="{x:Static icons:MaterialIconKind.FileTreeOutline}">
    <TreeView ItemsSource="{Binding Files}" />
  </rice:RiceDockPane>
  <rice:RiceDockPane Name="Output" Header="Output" Dock="Bottom" Size="160" Group="bottom">
    <TextBlock Text="{Binding Log}" />
  </rice:RiceDockPane>
  <rice:RiceDockPane Name="Problems" Header="Problems" Dock="Bottom" Group="bottom">
    <ListBox ItemsSource="{Binding Problems}" />
  </rice:RiceDockPane>
  <rice:RiceDockPane Name="Properties" Header="Properties" Dock="Right" Size="280">
    <rice:RicePropertyGrid SelectedObject="{Binding Selected}" />
  </rice:RiceDockPane>
  <rice:RiceDockPane Id="doc:readme" Header="README.md" Dock="Document">
    <md:MarkdownView Markdown="{Binding Readme}" />
  </rice:RiceDockPane>
  <!-- Not a pane: shown in the document area while no document is open. -->
  <rice:RiceEmptyState Title="No open documents" />
</rice:RiceDockLayout>
```

## The starting layout

The declared panes start like the children of a `DockPanel`: the first takes its edge of the whole layout, the next one
its edge of what is left, and so on. Above, the explorer gets the whole left side, the output group the bottom of the
rest (also under the properties), the properties the right side above it. `Dock="Document"` panes are the tabs of the
document area in the middle. Panes with the same `Group` start as tabs of one group, at the place of the first of them.
`Size` is the width (left, right) or height (top, bottom) a tool window takes at its edge.

A child that is not a pane is the `EmptyContent`: shown in the document area while it has no documents.

## Rearranging with the mouse

- **Drag a title bar** to move the whole group (all its tabs), **drag a tab** to move only that pane. Along the tab
  strip a tab is reordered instead.
- While dragging, **dock guides** appear: an arrow at the middle of each edge of the layout (dock there, at the pane's
  `Size`), a compass over the group under the pointer (its four sides split it, the middle adds the panes as tabs) and,
  over a document group, four outer arrows that dock a tool window beside the whole document area. The area a drop
  would fill is shaded. Escape cancels.
- **Dropped anywhere else**, the panes float in a window of their own. Drag that window's title back onto a guide to dock
  it again; double click the title of a docked group to float it, of a floating one to dock it back where it was.
- The **splitters** between the groups resize them: tool windows keep their pixel size when the window is resized, the
  document area takes the rest.
- The **pin** of a tool window hides its group to a strip at its edge (auto hide): a button per pane, which slides the
  pane out over the content; a click elsewhere hides it again, its pin docks it back.
- The **chevron** opens the window position menu: Float / Dock, Dock as tabbed document, Auto hide, Close.
- **×** closes the pane (on documents: the tab's ×, or a middle click on the tab). Ctrl+PageDown / Ctrl+PageUp select
  the next / previous tab of the group with the focus.

The group with the focus is the active one: its title bar takes the accent color (`ActivePane`).

## Rows of tabs short of room

A row of tabs wider than its group scrolls sideways with the mouse wheel and keeps the selected tab in sight, also
when it is chosen from code. While some tabs are out of sight, a **Hidden tabs** button ends the row (the documents'
and the tool windows' alike): it lists those tabs in their order, with their icon, header and tooltip (a string
`ToolTip.Tip` of the pane, e.g. the file's folder, as a second line). Typing filters them by their header, Up and Down
move, Enter or a click shows the chosen one, Escape closes the list.

A pane's `ToolTip.Tip` is also the tooltip of its tab and of its button on the strip at the edge (its header when it
has none), and a new tip shows on them at once: an app can name the keys that show the pane there.

## Keyboard and screen readers

A tab is a Tab stop while it is selected (one per row). On it Left / Right (and Up / Down) choose the previous / next
tab, Home and End the first and the last, Enter and Space the focused one; Delete or Ctrl+F4 close it when it can be
closed, and the focus goes to the tab shown next. Shift+F10 and the Menu key raise `ContextRequested` on the tab as on
any control, so an app's own tab menu opens from the keyboard too.

A screen reader meets a row of tabs as a tab list named `RiceStrings.DockTabs`, each tab as a tab item named by its
header and selected while its pane shows (selecting it shows the pane). A tool window group is named by its selected
pane, and the strips at the edges are named regions ("Hidden tool windows, left" …), their buttons named by their pane.

## Maximize, busy panes and titled tabs

- **Maximize** (in the chevron menu, or `MaximizePane(pane)`) lets a group fill the whole layout, the others hidden, like
  Maximize Tool Window in an IDE. `RestoreMaximized()`, the menu's Restore, showing a pane of another group, or moving,
  closing or hiding a pane gives the others their room back. A maximized layout is not saved. With
  `MaximizeOnTitleDoubleClick` a double click on a title maximizes and restores instead of floating.
- **`IsBusy`** on a pane (a build, a test run, a search) shows a small spinner beside its title, on its tab and on its
  strip button, so the work is seen while the pane is behind another tab or auto hidden.
- **`AlwaysShowToolTabs`** gives a tool window group its row of tabs at its foot even with one pane ("titled tabs"), so
  every place names the windows it holds.
- **`HideToolTabs`** does the opposite, for IDEs with tool window stripes: a tool window group shows no tabs, only the
  title of the pane in front. Its panes are switched from [activity bar items](rice-activity-bar.md#tool-window-stripes)
  bound to them, or from the group's menu (the chevron in its title), which lists them with the one in front checked.
- **`EdgeArrangement`** decides who owns the corners: `Free` (the default) keeps the tree as declared and docked,
  `BottomFullWidth` stretches the top and bottom tool windows across the whole width, `SidesFullHeight` (for an
  ultrawide screen) runs the side tool windows down the whole height with the top and bottom ones between them. Every
  tool window keeps its edge, its size and its order there; the arrangement holds after docking and restoring.
- **`DocumentTabPlacement`** puts the document tabs in a column on the `Left` or the `Right` of the documents instead of
  a row on `Top`: one tab under the other with its whole name, `DocumentTabColumnWidth` wide (200 by default). The column
  scrolls up and down (the wheel too), so it needs no hidden tabs button; tabs are dragged up and down to reorder them.
  Tool window groups keep their tabs at their foot.

## Auto hidden and closed panes

- **`OpenAutoHiddenOnHover`**: an auto hidden pane slides out when the pointer rests on its strip button (a short
  while), and slides back a while after the pointer has left both the button and the pane, unless the keyboard focus is
  in it. A click on the button keeps a pane slid out by the pointer open; one slid out by a click hides on a click
  elsewhere, as without the option.
- **`KeepClosedPanesOnStrip`**: a closed tool window keeps a dimmed button on the strip of the side it was last on; a
  click shows it there again. The side is saved with the layout.
- A **right click on a strip** offers Dock and Close for an auto hidden pane, and Show for each closed pane of that
  side; the chevron menu of a tool window group and a right click on its row of tabs list the closed panes of its side
  too. `PaneOpened` is raised when a closed or new pane is shown, e.g. to keep a "View › Tool Windows" menu checked.
- **`StartsClosed`** on a pane: it is declared but starts closed – tool windows opened from an activity bar or a menu,
  so the editor has room at first. `ResetLayout()` closes it again; a saved layout that has it open opens it, one saved
  before the pane existed leaves it closed. Its first `Show()` puts it into the group of an open pane with the same
  `Group`, otherwise at its `Dock` side:

  ```xml
  <rice:RiceDockPane Name="Databases" Header="Database" Dock="Right" Group="right" StartsClosed="True" />
  ```

## Adding, closing and showing panes from code

```csharp
// A new document (or a tool window at an edge: AddPane(pane, DockSide.Right)).
Layout.AddPane(new RiceDockPane { Id = "doc:" + path, Header = Path.GetFileName(path), Dock = DockSide.Document,
                                  Content = new RiceCodeEditor { Text = File.ReadAllText(path), Language = "cs" } });

// Next to another pane, or as another tab of its group.
Layout.AddPane(searchPane, Output, DockPosition.Tab);

Explorer.Close();         // or Layout.ClosePane(Explorer); PaneClosing may cancel it
Explorer.Show();          // a closed pane comes back where it was; an open one comes to the front
Properties.Float();
Output.IsCollapsed = true; // auto hide (false docks it back)
```

`PaneClosing` is raised before a pane closes (`e.Pane`; set `e.Cancel` to keep it, e.g. after an "unsaved changes"
question), `PaneClosed` after. A closed pane is kept in `ClosedPanes`, so a "View" menu can show it again: list
`AllPanes` and call `Show()` / `Close()` by their `IsOpen`. `RemovePane(pane)` forgets a pane for good. Panes added to
or removed from `Children` at run time are added and removed the same way.

## Saving the layout

With `LayoutKey` the layout saves itself a moment after every change, to `~/.config/<AppId>/layouts/<key>.json` (the
`AppId` of `RiceOptions.AppInfo`; `<RiceOptions.StorageFolder>/layouts/<key>.json` when that is set), and restores it when it is loaded: the splits and their sizes, the groups, their
tabs and selected tab, the auto hidden panes, the floating windows with their places and sizes, and the closed panes.

Panes are saved by their `Id`, or their `Name` when there is no `Id`; panes without either are not saved. Panes the saved
layout does not know (new in this version of the app) start at their declared place; saved panes that no longer exist
are skipped. Panes added from code (e.g. documents) must be added before the layout is loaded – in the view's
constructor – to be placed by the saved layout.

```csharp
var json = Layout.SaveLayout();   // the whole arrangement as JSON
Layout.RestoreLayout(json);       // false when the text cannot be read
Layout.ResetLayout();             // every pane open at its declared place and size, no floating windows
```

`LayoutChanged` is raised (after the same short delay) when the arrangement changed.

## Properties and methods

`RiceDockLayout`:

| Member | Default | Description |
|--------|---------|-------------|
| `Children` | | The declared panes (and the empty content). |
| `EmptyContent` | first non pane child | Shown in the document area without documents. |
| `ContentMinSize` | `120` | Width and height the document area keeps when tool windows are resized. |
| `LayoutKey` | `null` | Saves and restores the layout under this key. |
| `ActivePane` | | The pane last clicked or focused. |
| `Panes` / `ClosedPanes` / `AllPanes` | | The open, the closed and all panes. |
| `AddPane(pane, side)`, `AddPane(pane, relativeTo, position)` | | Adds or shows a pane at a side, next to another pane or as its tab. |
| `ClosePane(pane)`, `ShowPane(pane)`, `ActivatePane(pane)`, `FloatPane(pane)`, `RemovePane(pane)` | | See above. |
| `SaveLayout()`, `RestoreLayout(json)`, `ResetLayout()` | | See above. |
| `AlwaysShowToolTabs` | `false` | A tool window group shows its tab even alone (titled tabs). |
| `HideToolTabs` | `false` | Tool window groups show no tabs, only the title of the pane in front; switched from [activity bar items](rice-activity-bar.md#tool-window-stripes) or the group's menu. Wins over `AlwaysShowToolTabs`. |
| `EdgeArrangement` | `Free` | The corners to the top and bottom (`BottomFullWidth`) or to the sides (`SidesFullHeight`). |
| `DocumentTabPlacement` | `Top` | The document tabs in a row on top, or in a column on the `Left` or the `Right`. |
| `DocumentTabColumnWidth` | `200` | The width of a column of document tabs. |
| `OpenAutoHiddenOnHover` | `false` | An auto hidden pane slides out when the pointer rests on its strip button. |
| `KeepClosedPanesOnStrip` | `false` | A closed tool window keeps a button on its strip. |
| `MaximizeOnTitleDoubleClick` | `false` | A double click on a title maximizes the group instead of floating it. |
| `MaximizePane(pane)`, `RestoreMaximized()`, `MaximizedPane` | | A group over the whole layout for a while (not saved). |
| `LayoutChanged`, `PaneClosing`, `PaneClosed`, `PaneOpened` events | | See above. |

`RiceDockPane` (a `HeaderedContentControl`):

| Property | Default | Description |
|----------|---------|-------------|
| `Header` | | Title on the title bar, tab and strip. |
| `Icon` | `null` | `IImage`, `MaterialIconKind`, string or control before the title. |
| `HeaderActions` | `null` | Content in the title bar while the pane is selected, e.g. small buttons. |
| `Dock` | `Left` | Starting place: `Left`, `Top`, `Right`, `Bottom` or `Document`. |
| `Group` | `null` | Panes with the same name start as tabs of one group. |
| `Size` | `240` | Width / height at an edge or slid out from a strip; follows the splitter. |
| `MinSize` / `MaxSize` | `80` / ∞ | Limits of `Size`. |
| `IsCollapsed` | `false` | Auto hidden to a strip (two way). |
| `CanCollapse`, `CanClose`, `CanFloat`, `CanMove` | `true` | Offer auto hide, close, float, dragging. |
| `Id` | `null` | Key in the saved layout; `Name` when not set. |
| `IsBusy` | `false` | Work in progress: a spinner on the title, the tab and the strip button. |
| `StartsClosed` | `false` | Declared closed (not documents): not in the layout at first, after `ResetLayout()` or when a saved layout does not know it; `Show()` puts it at its `Dock` side, with an open pane of the same `Group`. |
| `IsOpen`, `IsFloating` | | Read only: shown somewhere / in a floating window. |
| `IsSelectedInGroup` | | Read only: the tab shown in its group (open, not behind another tab, not auto hidden), e.g. to light an activity bar icon. |

Methods: `Close()`, `Show()`, `Float()`, `ToggleCollapsed()`.

## Styling

The parts are `RiceDockGroupView` (pseudo classes `:document`, `:floating`, `:flyout`, `:active`, `:has-tabs`,
`:empty`, `:busy`, `:maximized`) and `RiceDockTab` (`:selected`, `:document`, `:closable`, `:busy`; the keyboard focus
outlines it in `RiceAccentBrush`). Strip buttons have the classes `rice-dock-strip`, `open` (slid out) and `closed`
(`KeepClosedPanesOnStrip`). The layout's background (`RiceTrackBrush`) shows
between the groups; groups use `RiceSurfaceBrush` (in [gradient windows](rice-window.md#gradient-background) the translucent `RiceGradientSurfaceBrush`), the active title bar `RiceAccentBrush`, the guides and the drop
preview `RiceSurfaceBrush`, `RiceAccentBrush` and `RiceSelectedRowBrush`. Texts: `RiceStrings.DockClose`,
`DockAutoHide`, `DockPin`, `DockOptions`, `DockFloat`, `DockDock`, `DockAsDocument`, `DockHiddenTabs`,
`DockHiddenTabsFilter`, `DockNoTabsFound`, `DockMaximize`, `DockRestore`, `DockShowPane`, `DockClosedPanes`,
`DockBusy`, `DockTabs`, `DockStrip`, `DockSideLeft` / `Top` / `Right` / `Bottom`.
