using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls.Diffs;

namespace KD.Avalonia.Rice.Headless.Tests;

public class DiffViewTests
{
    private const string Old = "int count = 1;\nvar name = Read();\nreturn name;";
    private const string New = "int count = 2;\nvar name = Read();\nreturn name.Trim();";

    private static (Window Window, RiceDiffView Diff) Show(RiceDiffView? diff = null)
    {
        diff ??= new RiceDiffView { OldText = Old, NewText = New, WrapLines = false };
        var window = new Window { Width = 800, Height = 400, Content = diff };
        window.Show();
        Settle(window);
        return (window, diff);
    }

    /// <summary>Lets the hover delay (one millisecond in these tests) pass.</summary>
    private static void Wait(Window window)
    {
        for (var i = 0; i < 10; i++)
        {
            Thread.Sleep(5);
            Dispatcher.UIThread.RunJobs();
        }
        Settle(window);
    }

    private static void Settle(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static RiceDiffRowView Row(RiceDiffView diff, Func<DiffRow, bool> match) =>
        diff.GetVisualDescendants().OfType<RiceDiffRowView>().First(r => r.DataContext is DiffRow row && match(row));

    /// <summary>The window point over the middle of <paramref name="word"/> in a line of one side.</summary>
    private static Point PointOf(Window window, RiceDiffView diff, DiffSide side, int line, string word)
    {
        var row = Row(diff, r => side == DiffSide.Old ? r.OldNumber == line : r.NewNumber == line);
        var (layout, origin) = row.TextPlace(side, line)!.Value;
        var text = side == DiffSide.Old ? diff.Document!.OldLines[line - 1] : diff.Document!.NewLines[line - 1];
        var rect = layout.HitTestTextRange(text.IndexOf(word, StringComparison.Ordinal), word.Length).First();
        return row.TranslatePoint(origin + rect.Center, window)!.Value;
    }

    [AvaloniaFact]
    public void The_line_between_the_halves_is_dragged_and_a_double_click_centers_it()
    {
        var (window, diff) = Show();
        var row = Row(diff, r => r.NewNumber == 2);
        var divider = row.TranslatePoint(new Point(Math.Floor(row.Bounds.Width / 2) + 0.5, row.Bounds.Height / 2), window)!.Value;
        var oldOrigin = row.TextPlace(DiffSide.New, 2)!.Value.Origin;

        window.MouseMove(divider);
        Assert.Same(RiceDiffRowView.SplitCursor, row.Cursor);
        window.MouseDown(divider, MouseButton.Left);
        window.MouseMove(divider + new Vector(-row.Bounds.Width * 0.2, 0));
        window.MouseUp(divider + new Vector(-row.Bounds.Width * 0.2, 0), MouseButton.Left);
        Settle(window);

        Assert.InRange(diff.SplitRatio, 0.29, 0.31);
        Assert.True(row.TextPlace(DiffSide.New, 2)!.Value.Origin.X < oldOrigin.X - 100);
        // The new text still starts where it is drawn: its word is hit there.
        var hit = diff.HitTest(window.TranslatePoint(PointOf(window, diff, DiffSide.New, 2, "name"), diff)!.Value)!.Value;
        Assert.Equal((DiffSide.New, 2), (hit.Side, hit.Line));
        Assert.InRange(hit.Column, 4, 7);

        var moved = row.TranslatePoint(new Point(Math.Floor(row.Bounds.Width * diff.SplitRatio) + 0.5, row.Bounds.Height / 2), window)!.Value;
        DoubleClick(window, moved);
        Assert.Equal(0.5, diff.SplitRatio);

        diff.SplitRatio = 0.99;
        Assert.Equal(1 - RiceDiffView.MinSplitRatio, diff.SplitRatio);
        window.Close();
    }

    private static void DoubleClick(Window window, Point at)
    {
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Settle(window);
    }

    [AvaloniaFact]
    public void Hovering_a_word_asks_for_its_tool_tip_and_shows_it()
    {
        var (window, diff) = Show();
        ToolTip.SetShowDelay(diff, 1);
        var asked = new List<DiffTextHoverEventArgs>();
        diff.TextHovered += (_, e) =>
        {
            asked.Add(e);
            e.ToolTipSource = Task.FromResult<object?>($"symbol {e.Word}");
        };

        window.MouseMove(PointOf(window, diff, DiffSide.New, 3, "Trim"));
        Wait(window);

        var hover = Assert.Single(asked);
        Assert.Equal((DiffSide.New, 3, "Trim", "return name.Trim();"), (hover.Side, hover.Line, hover.Word, hover.LineText));
        Assert.Equal("symbol Trim", ToolTip.GetTip(diff));

        // Another place in the same word asks no more; another word closes the tip and asks again.
        window.MouseMove(PointOf(window, diff, DiffSide.New, 3, "Trim") + new Vector(4, 0));
        Wait(window);
        Assert.Single(asked);
        window.MouseMove(PointOf(window, diff, DiffSide.Old, 1, "count"));
        Assert.True(hover.CancellationToken.IsCancellationRequested);
        Wait(window);
        Assert.Equal((DiffSide.Old, 1, "count"), (asked[^1].Side, asked[^1].Line, asked[^1].Word));
        Assert.Equal("symbol count", ToolTip.GetTip(diff));

        // Leaving the text closes it.
        window.MouseMove(new Point(2, 2));
        Assert.Null(ToolTip.GetTip(diff));
        window.Close();
    }

    [AvaloniaFact]
    public void Ctrl_click_on_a_word_asks_to_navigate_while_navigation_is_allowed()
    {
        var (window, diff) = Show();
        var requests = new List<DiffTextEventArgs>();
        diff.NavigationRequested += (_, e) => requests.Add(e);
        var read = PointOf(window, diff, DiffSide.New, 2, "Read");

        window.MouseDown(read, MouseButton.Left, RawInputModifiers.Control);
        window.MouseUp(read, MouseButton.Left, RawInputModifiers.Control);
        Assert.Empty(requests);

        diff.AllowNavigation = true;
        window.MouseMove(read, RawInputModifiers.Control);
        Assert.Equal((DiffSide.New, 2, new TextRange(11, 4)), diff.LinkWord);
        Assert.Same(RiceDiffRowView.HandCursor, Row(diff, r => r.NewNumber == 2).Cursor);
        window.MouseDown(read, MouseButton.Left, RawInputModifiers.Control);
        window.MouseUp(read, MouseButton.Left, RawInputModifiers.Control);

        var request = Assert.Single(requests);
        Assert.Equal((DiffSide.New, 2, "Read", KeyModifiers.Control), (request.Side, request.Line, request.Word, request.KeyModifiers));
        window.MouseMove(read);
        Assert.Null(diff.LinkWord);
        window.Close();
    }

    [AvaloniaFact]
    public void A_double_clicked_new_line_is_edited_in_place()
    {
        var (window, diff) = Show();
        var edits = new List<DiffTextEditedEventArgs>();
        diff.NewTextEdited += (_, e) => edits.Add(e);
        var line = PointOf(window, diff, DiffSide.New, 2, "Read");

        // Not editable: nothing opens.
        DoubleClick(window, PointOf(window, diff, DiffSide.New, 1, "count"));
        Assert.Null(diff.EditedLine);

        diff.IsNewTextEditable = true;
        DoubleClick(window, line);
        Assert.Equal(2, diff.EditedLine);
        var editor = diff.GetVisualDescendants().OfType<TextBox>().Single(t => t.Classes.Contains("rice-diff-editor"));
        Assert.Equal("var name = Read();", editor.Text);

        editor.Text = "var name = ReadLine();";
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Settle(window);

        Assert.Null(diff.EditedLine);
        Assert.Equal("int count = 2;\nvar name = ReadLine();\nreturn name.Trim();", diff.NewText);
        var edit = Assert.Single(edits);
        Assert.Equal((2, 1, 1), (edit.FirstLine, edit.RemovedLines, edit.AddedLines));
        // All three lines differ now: one change of three lines.
        Assert.Equal((1, 3), (diff.Document!.ChangeCount, diff.Document.AddedLines));

        // Escape keeps the text.
        Assert.True(diff.EditLine(1));
        Settle(window);
        diff.GetVisualDescendants().OfType<TextBox>().Single().Text = "nothing";
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Settle(window);
        Assert.StartsWith("int count = 2;", diff.NewText);
        window.Close();
    }

    [AvaloniaFact]
    public void The_revert_button_of_a_change_puts_its_old_lines_back()
    {
        var (window, diff) = Show();
        var first = Row(diff, r => r.NewNumber == 1);
        Assert.Null(first.RevertRect());

        diff.IsNewTextEditable = true;
        Settle(window);
        var button = first.RevertRect()!.Value;
        Assert.Null(Row(diff, r => r.NewNumber == 2).RevertRect());
        window.MouseMove(first.TranslatePoint(button.Center, window)!.Value);
        Assert.Equal(RiceStrings.DiffRevertChange, ToolTip.GetTip(first));
        window.MouseDown(first.TranslatePoint(button.Center, window)!.Value, MouseButton.Left);
        Settle(window);

        Assert.Equal("int count = 1;\nvar name = Read();\nreturn name.Trim();", diff.NewText);
        Assert.Equal(1, diff.Document!.ChangeCount);
        window.Close();
    }

    [AvaloniaFact]
    public void Line_spacing_makes_rows_taller_and_ctrl_wheel_zooms_when_allowed()
    {
        var (window, diff) = Show();
        var height = Row(diff, r => r.NewNumber == 2).Bounds.Height;

        diff.LineSpacing = 1.5;
        Settle(window);
        Assert.InRange(Row(diff, r => r.NewNumber == 2).Bounds.Height, height * 1.3, height * 1.6);

        var at = PointOf(window, diff, DiffSide.New, 2, "name");
        window.MouseWheel(at, new Vector(0, 1), RawInputModifiers.Control);
        Assert.Equal(13, diff.CodeFontSize);
        diff.AllowZoom = true;
        window.MouseWheel(at, new Vector(0, 1), RawInputModifiers.Control);
        window.MouseWheel(at, new Vector(0, 1), RawInputModifiers.Control);
        Assert.Equal(15, diff.CodeFontSize);
        diff.ResetZoom();
        Assert.Equal(13, diff.CodeFontSize);
        window.Close();
    }
}
