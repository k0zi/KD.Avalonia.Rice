using KD.Avalonia.Rice.Controls.Diffs;

namespace KD.Avalonia.Rice.Tests;

public class DiffTests
{
    private static string Script(IReadOnlyList<DiffSpan> spans) => string.Concat(spans.Select(s => s.Operation switch
    {
        DiffOperation.Equal => new string('=', s.OldLength),
        DiffOperation.Delete => new string('-', s.OldLength),
        _ => new string('+', s.NewLength),
    }));

    [Theory]
    [InlineData("ABCABBA", "CBABAC", 5)]
    [InlineData("abc", "abc", 0)]
    [InlineData("", "abc", 3)]
    [InlineData("abc", "", 3)]
    [InlineData("kitten", "sitting", 5)]
    public void Myers_finds_the_shortest_edit_script(string a, string b, int edits)
    {
        var spans = DiffAlgorithm.Diff(a.ToList(), b.ToList());
        var script = Script(spans);

        Assert.Equal(edits, script.Count(c => c != '='));
        // Replaying the script on the old sequence gives the new one.
        var result = new List<char>();
        foreach (var span in spans)
        {
            if (span.Operation == DiffOperation.Equal)
                result.AddRange(a.Skip(span.OldStart).Take(span.OldLength));
            else if (span.Operation == DiffOperation.Insert)
                result.AddRange(b.Skip(span.NewStart).Take(span.NewLength));
        }
        Assert.Equal(b, new string(result.ToArray()));
    }

    [Fact]
    public void Too_many_edits_become_one_replacement()
    {
        var spans = DiffAlgorithm.Diff("abcdef".ToList(), "uvwxyz".ToList(), maxEdits: 3);

        Assert.Equal("------++++++", Script(spans));
    }

    [Fact]
    public void Lines_are_split_without_a_last_empty_line_and_without_carriage_returns()
    {
        Assert.Equal(["a", "b"], DiffDocument.SplitLines("a\r\nb\n"));
        Assert.Equal(["a", ""], DiffDocument.SplitLines("a\n\n"));
        Assert.Empty(DiffDocument.SplitLines(""));
    }

    [Fact]
    public void A_replaced_line_is_one_change_with_its_words_marked()
    {
        var document = DiffDocument.Compute("a\nint x = 4;\nb", "a\nint x = 6;\nb");

        Assert.Equal(1, document.ChangeCount);
        Assert.Equal((1, 1), (document.AddedLines, document.RemovedLines));
        var row = document.BuildRows(DiffViewMode.SideBySide, -1).Single(r => r.Kind == DiffRowKind.Changed);
        Assert.Equal([new TextRange(8, 1)], row.OldChanges);
        Assert.Equal([new TextRange(8, 1)], row.NewChanges);
    }

    [Fact]
    public void Inline_rows_list_the_removed_lines_before_the_added_ones()
    {
        var document = DiffDocument.Compute("x\ny", "z");
        var rows = document.BuildRows(DiffViewMode.Inline, -1);

        Assert.Equal([DiffRowKind.Removed, DiffRowKind.Removed, DiffRowKind.Added], rows.Select(r => r.Kind));
        Assert.Equal([1, 2, null], rows.Select(r => r.OldNumber));
    }

    [Fact]
    public void Long_unchanged_runs_are_folded_around_the_context()
    {
        var old = string.Join('\n', Enumerable.Range(1, 20));
        var @new = old.Replace("10", "ten");
        var document = DiffDocument.Compute(old, @new);

        var rows = document.BuildRows(DiffViewMode.SideBySide, 2);
        // 1–7 folded, 8 9 context, the change, 11 12 context, 13–20 folded.
        Assert.Equal([DiffRowKind.Fold, DiffRowKind.Unchanged, DiffRowKind.Unchanged, DiffRowKind.Changed,
            DiffRowKind.Unchanged, DiffRowKind.Unchanged, DiffRowKind.Fold], rows.Select(r => r.Kind));
        Assert.Equal(7, rows[0].HiddenCount);

        var expanded = document.BuildRows(DiffViewMode.SideBySide, 2, new HashSet<int> { rows[0].Block });
        Assert.Equal(13, expanded.Count);
    }

    [Fact]
    public void Ignoring_whitespace_makes_reindented_lines_equal()
    {
        Assert.True(DiffDocument.Compute("if (a)\n  b();", "if (a)\n    b( );", ignoreWhitespace: false).ChangeCount > 0);
        Assert.True(DiffDocument.Compute("if (a)\n  b();", "if (a)\n\tb();", ignoreWhitespace: true).IsIdentical);
    }

    [Fact]
    public void Unified_diff_has_hunks_with_context()
    {
        var old = string.Join('\n', Enumerable.Range(1, 10));
        var @new = old.Replace("5", "five");
        var text = DiffDocument.Compute(old, @new).ToUnifiedDiff("a.txt", "b.txt", 2);

        Assert.Equal("--- a.txt\n+++ b.txt\n@@ -3,5 +3,5 @@\n 3\n 4\n-5\n+five\n 6\n 7\n", text);
        Assert.Equal("", DiffDocument.Compute("x", "x").ToUnifiedDiff());
    }

    [Fact]
    public void Dissimilar_lines_get_no_word_marks()
    {
        var (old, @new) = DiffDocument.WordChanges("return a;", "while (true) { Run(); }");

        Assert.Empty(old);
        Assert.Empty(@new);
    }

    [Fact]
    public void Lines_of_one_side_are_joined_in_either_order_and_cut_to_the_text()
    {
        var document = DiffDocument.Compute("a\nb\nc", "a\nB\nc\nd");

        Assert.Equal("b\nc", document.LinesText(DiffSide.Old, 2, 3));
        Assert.Equal("B\nc", document.LinesText(DiffSide.New, 3, 2));
        Assert.Equal("c\nd", document.LinesText(DiffSide.New, 3, 9));
        Assert.Equal("", document.LinesText(DiffSide.Old, 5, 6));
    }

    [Fact]
    public void A_click_on_a_number_gives_its_line_and_shift_click_a_range_of_the_same_side()
    {
        var view = new RiceDiffView { OldText = "one\ntwo\nthree", NewText = "one\n2\nthree\nfour", AllowLineClick = true };
        var raised = new List<DiffLineClickedEventArgs>();
        view.LineClicked += (_, e) => raised.Add(e);

        var single = view.ClickLine(DiffSide.New, 2);
        Assert.Equal((DiffSide.New, 2, 2, "2", "2"), (single!.Side, single.FirstLine, single.LastLine, single.Lines, single.Text));
        var range = view.ClickLine(DiffSide.New, 4, extend: true);
        Assert.Equal((2, 4, "2-4", "2\nthree\nfour"), (range!.FirstLine, range.LastLine, range.Lines, range.Text));
        Assert.Equal((DiffSide.New, 2, 4), view.SelectedLines);
        // From the same anchor the range turns around; another side starts anew.
        Assert.Equal("1-2", view.ClickLine(DiffSide.New, 1, extend: true)!.Lines);
        Assert.Equal("3", view.ClickLine(DiffSide.Old, 3, extend: true)!.Lines);
        Assert.Null(view.ClickLine(DiffSide.Old, 4));
        Assert.Equal(4, raised.Count);

        view.NewText = "other";
        Assert.Null(view.SelectedLines);
    }

    [Theory]
    // Side by side, 400 wide, numbers 30 wide (+16 for the sign): the left half is the old text.
    [InlineData(true, DiffRowKind.Changed, 5.0, DiffSide.Old, 7)]
    [InlineData(true, DiffRowKind.Changed, 40.0, DiffSide.Old, 7)]
    [InlineData(true, DiffRowKind.Changed, 210.0, DiffSide.New, 8)]
    [InlineData(true, DiffRowKind.Changed, 100.0, null, 0)]
    [InlineData(true, DiffRowKind.Added, 5.0, null, 0)]
    // Inline: two number columns; a removed row has only the old number, in either column.
    [InlineData(false, DiffRowKind.Unchanged, 5.0, DiffSide.Old, 7)]
    [InlineData(false, DiffRowKind.Unchanged, 35.0, DiffSide.New, 8)]
    [InlineData(false, DiffRowKind.Removed, 35.0, DiffSide.Old, 7)]
    [InlineData(false, DiffRowKind.Unchanged, 90.0, null, 0)]
    [InlineData(false, DiffRowKind.Fold, 5.0, null, 0)]
    public void A_click_hits_the_number_of_its_column(bool sideBySide, DiffRowKind kind, double x, DiffSide? side, int number)
    {
        var row = new DiffRow
        {
            Kind = kind,
            OldNumber = kind == DiffRowKind.Added ? null : 7,
            NewNumber = kind == DiffRowKind.Removed ? null : 8,
        };

        var hit = RiceDiffRowView.HitNumber(row, sideBySide, 400, 30, x);

        Assert.Equal(side is null ? null : (side.Value, number), hit);
    }

    [Theory]
    [InlineData("a\nb\nc\n", 1, 1, "x|y", "a\nx\ny\nc\n")]
    [InlineData("a\r\nb\r\nc", 2, 1, "z", "a\r\nb\r\nz")]
    [InlineData("a\nb", 2, 0, "c", "a\nb\nc")]
    [InlineData("a\nb\n", 0, 2, "", "\n")]
    [InlineData("", 0, 0, "first", "first")]
    public void Lines_are_replaced_keeping_the_line_breaks(string text, int start, int count, string replacement, string expected)
    {
        Assert.Equal(expected, DiffDocument.ReplaceLines(text, start, count, replacement.Split('|')));
    }

    [Theory]
    [InlineData("var name = Read();", 12, 11, 4)]
    [InlineData("var name = Read();", 11, 11, 4)]
    [InlineData("var name = Read();", 15, 15, 0)]
    [InlineData("var name = Read();", 3, 3, 0)]
    [InlineData("x_1 = 2", 1, 0, 3)]
    [InlineData("abc", 3, 3, 0)]
    public void The_word_at_a_column_is_its_identifier(string line, int column, int start, int length)
    {
        Assert.Equal(new TextRange(start, length), DiffDocument.WordAt(line, column));
    }

    [Fact]
    public void Reverting_a_change_puts_its_old_lines_into_the_new_text()
    {
        var view = new RiceDiffView { OldText = "a\nb\nc\nd\n", NewText = "a\nB\nB2\nc\nd\ne\n" };
        var edits = new List<DiffTextEditedEventArgs>();
        view.NewTextEdited += (_, e) => edits.Add(e);

        Assert.True(view.RevertChange(1));
        Assert.Equal("a\nB\nB2\nc\nd\n", view.NewText);
        Assert.True(view.RevertChange(0));
        Assert.Equal("a\nb\nc\nd\n", view.NewText);
        Assert.False(view.RevertChange(0));
        Assert.False(view.RevertChange(-1));
        Assert.Equal([(6, 1, 0), (2, 2, 1)], edits.Select(e => (e.FirstLine, e.RemovedLines, e.AddedLines)));
    }

    [Fact]
    public void The_split_ratio_moves_the_new_numbers_and_stays_within_its_bounds()
    {
        var row = new DiffRow { Kind = DiffRowKind.Changed, OldNumber = 7, NewNumber = 8 };

        Assert.Equal((DiffSide.New, 8), RiceDiffRowView.HitNumber(row, true, 400, 30, 125, ratio: 0.3));
        Assert.Null(RiceDiffRowView.HitNumber(row, true, 400, 30, 125));
        Assert.Equal(RiceDiffView.MinSplitRatio, new RiceDiffView { SplitRatio = 0 }.SplitRatio);
        Assert.Equal(0.5, new RiceDiffView { SplitRatio = double.NaN }.SplitRatio);
        Assert.Equal(3, new RiceDiffView { LineSpacing = 9 }.LineSpacing);
    }
}
