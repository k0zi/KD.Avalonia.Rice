using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Controls.Pivot;

namespace KD.Avalonia.Rice.Headless.Tests;

public class PivotGridViewTests
{
    private sealed record Work(string Person, string Project, int Month, double Hours);

    private static readonly Work[] Data =
    [
        new("Anna", "Web", 1, 10), new("Anna", "App", 2, 6), new("Bela", "Web", 1, 20), new("Cili", "Web", 2, 4), new("Cili", "Web", 2, 1),
    ];

    private static (Window Window, RicePivotGrid Grid) Open(IEnumerable<object> data)
    {
        var grid = new RicePivotGrid
        {
            ItemsSource = data,
            Value = new PivotValue { Selector = w => ((Work)w).Hours },
            RowFields =
            {
                new PivotField { Header = "Person", Selector = w => ((Work)w).Person },
                new PivotField { Header = "Project", Selector = w => ((Work)w).Project },
            },
            ColumnFields = { new PivotField { Header = "Month", Selector = w => ((Work)w).Month } },
        };
        var window = new RiceWindow { Width = 900, Height = 500, Content = grid };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, grid);
    }

    private static Point Cell(Window window, RicePivotGrid grid, int row, int column) =>
        grid.RowViews.Single(v => v.Index == row)
            .TranslatePoint(new Point(column < 0 ? grid.FieldX(grid.VisibleRows[row].Level) + 14 : grid.ColumnX(column) + 20, 10), window)!.Value;

    private static void Click(Window window, Point point, int times = 1, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        for (var i = 0; i < times; i++)
        {
            window.MouseDown(point, MouseButton.Left, modifiers);
            window.MouseUp(point, MouseButton.Left, modifiers);
        }
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private static string Rows(RicePivotGrid grid) => string.Join(" ", grid.VisibleRows.Select(r => r.Text));

    [AvaloniaFact]
    public void Groups_close_and_stay_closed_when_the_items_change()
    {
        var data = new ObservableCollection<object>(Data);
        var (window, grid) = Open(data);
        Assert.Equal("Anna App Web Bela Web Cili Web", Rows(grid));

        Click(window, Cell(window, grid, 0, -1));
        Assert.Equal("Anna Bela Web Cili Web", Rows(grid));
        data.Add(new Work("Denes", "App", 3, 2));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Anna Bela Web Cili Web Denes App", Rows(grid));
        Assert.Equal(4, grid.ColumnCount);

        grid.CollapseAll();
        Assert.Equal("Anna Bela Cili Denes", Rows(grid));
        grid.ExpandAll();
        Assert.Equal(9, grid.VisibleRows.Count);
        window.Close();
    }

    [AvaloniaFact]
    public void A_double_click_gives_the_items_of_the_cell()
    {
        var (window, grid) = Open(Data);
        PivotCellEventArgs? cell = null;
        grid.CellActivated += (_, e) => cell = e;

        Click(window, Cell(window, grid, 6, 1), times: 2);

        Assert.Equal(["Cili", "Web"], cell!.RowPath);
        Assert.Equal([2], cell.ColumnPath);
        Assert.Equal(5, cell.Value);
        Assert.Equal([Data[3], Data[4]], cell.Items);

        Click(window, Cell(window, grid, 0, 2), times: 2); // the total of Anna
        Assert.Equal(["Anna"], cell.RowPath);
        Assert.Empty(cell.ColumnPath);
        Assert.Equal(16, cell.Value);
        window.Close();
    }

    [AvaloniaFact]
    public void A_header_orders_the_rows_down_up_and_by_name()
    {
        var (window, grid) = Open(Data);
        grid.CollapseAll();
        Dispatcher.UIThread.RunJobs();
        var header = grid.GetVisualDescendants().OfType<PivotHeader>().Single();
        var point = header.TranslatePoint(new Point(grid.ColumnX(0) + 20, header.Bounds.Height - 10), window)!.Value;

        Click(window, point);
        Assert.Equal("Bela Anna Cili", Rows(grid));
        Click(window, point);
        Assert.Equal("Anna Bela Cili", Rows(grid));
        Click(window, point);
        Assert.Null(grid.SortColumn);
        Click(window, header.TranslatePoint(new Point(20, header.Bounds.Height - 10), window)!.Value);
        Assert.Equal("Cili Bela Anna", Rows(grid));
        window.Close();
    }

    [AvaloniaFact]
    public void The_keyboard_moves_selects_copies_and_opens()
    {
        var (window, grid) = Open(Data);
        PivotCellEventArgs? cell = null;
        grid.CellActivated += (_, e) => cell = e;
        grid.Focus();

        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal((0, 0), grid.Active);
        Press(window, PhysicalKey.ArrowDown, RawInputModifiers.Shift);
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.Shift);
        Assert.Equal("10\t6\r\n\t6", grid.SelectedText());
        Press(window, PhysicalKey.C, RawInputModifiers.Control);
        var copied = window.Clipboard!.TryGetTextAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("10\t6\r\n\t6", copied.Result);

        Press(window, PhysicalKey.Enter);
        Assert.Equal(["Anna", "App"], cell!.RowPath);
        Press(window, PhysicalKey.ArrowUp);
        Press(window, PhysicalKey.NumPadSubtract);
        Assert.Equal("Anna Bela Web Cili Web", Rows(grid));
        Press(window, PhysicalKey.End, RawInputModifiers.Control);
        Assert.Equal((4, 2), grid.Active);
        Press(window, PhysicalKey.Space); // not a group
        Press(window, PhysicalKey.Enter, RawInputModifiers.Control);
        Assert.Equal(2, grid.SortColumn);
        Assert.Equal("Bela Web Anna Cili Web", Rows(grid));
        Assert.Equal((4, 2), grid.Active); // still on Cili's Web
        window.Close();
    }

    [AvaloniaFact]
    public void Only_the_rows_in_sight_exist()
    {
        var data = Enumerable.Range(0, 3000).Select(i => (object)new Work($"p{i:0000}", "Web", i % 12, i)).ToList();
        var (window, grid) = Open(data);
        Assert.Equal(6000, grid.VisibleRows.Count);
        Assert.InRange(grid.GetVisualDescendants().OfType<PivotRowView>().Count(), 5, 30);

        grid.Focus();
        Press(window, PhysicalKey.End, RawInputModifiers.Control);
        Assert.Contains(grid.RowViews, v => v.Index == 5999);
        Assert.InRange(grid.GetVisualDescendants().OfType<PivotRowView>().Count(), 5, 40);
        window.Close();
    }

    [AvaloniaFact]
    public void Rows_have_names_for_a_screen_reader_and_colors_by_their_level()
    {
        var (window, grid) = Open(Data);
        grid.ShowHeat = true;
        var row = grid.RowViews.Single(v => v.Index == 0);
        var peer = ControlAutomationPeer.CreatePeerForElement(row);
        Assert.Equal($"Anna: 1 10, 2 6, {RiceStrings.PivotTotal} 16", peer.GetName());

        Assert.Equal(1, grid.HeatOf(grid.VisibleRows[3], 0)); // Bela, the greatest of the persons
        Assert.Equal(0, grid.HeatOf(grid.VisibleRows[5], 1)); // Cili, the least
        Assert.Null(grid.HeatOf(grid.VisibleRows[0], 2)); // a total
        Assert.Null(grid.HeatOf(grid.VisibleRows[3], 1)); // empty

        ((IExpandCollapseProvider)peer).Collapse();
        Assert.Equal("Anna Bela Web Cili Web", Rows(grid));
        window.Close();
    }

    [AvaloniaFact]
    public void Without_items_the_grid_says_so()
    {
        var (window, grid) = Open([]);
        Assert.Contains(grid.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == RiceStrings.PivotNoData);
        Assert.Equal(0, grid.ColumnCount);
        grid.Focus();
        Press(window, PhysicalKey.ArrowDown);
        window.Close();
    }
}
