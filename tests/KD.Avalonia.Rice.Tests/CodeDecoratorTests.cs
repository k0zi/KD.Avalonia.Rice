using KD.Avalonia.Rice.Controls.Code;
using KD.Avalonia.Rice.Controls.Markdowns;

namespace KD.Avalonia.Rice.Tests;

public class CodeDecoratorTests
{
    /// <summary>
    /// A small line based decorator: <c>/* … */</c> comments over several lines (state 1 inside one), <c>let</c> as a
    /// keyword, <c>TODO</c> squiggled with a tool tip.
    /// </summary>
    private sealed class ToyDecorator : CodeDecorator
    {
        public override int DecorateLine(ReadOnlySpan<char> line, int state, CodeLineBuilder output)
        {
            var i = 0;
            while (i < line.Length)
            {
                if (state == 1)
                {
                    var end = line[i..].IndexOf("*/");
                    var length = end < 0 ? line.Length - i : end + 2;
                    output.Add(i, length, CodeClassification.Comment);
                    i += length;
                    if (end >= 0)
                        state = 0;
                    continue;
                }
                if (line[i..].StartsWith("/*"))
                {
                    state = 1;
                    continue;
                }
                if (line[i..].StartsWith("let") && (i + 3 == line.Length || !char.IsLetter(line[i + 3])))
                {
                    output.Add(i, 3, CodeClassification.Keyword);
                    i += 3;
                    continue;
                }
                if (line[i..].StartsWith("TODO"))
                {
                    output.Decorate(i, 4, CodeDecorationKind.Squiggle, "RiceCodeWarningBrush", "Not done");
                    i += 4;
                    continue;
                }
                i++;
            }
            return state;
        }
    }

    private static List<(string Text, CodeClassification Kind)> Spans(string text, IReadOnlyList<CodeLine> lines)
    {
        var rows = text.Split('\n');
        return lines.SelectMany((line, i) => line.Spans.Select(s => (rows[i].Substring(s.Start, s.Length), s.Classification))).ToList();
    }

    [Fact]
    public void A_line_based_decorator_carries_a_block_comment_over_lines()
    {
        const string text = "let a /* one\ntwo\nthree */ let b\nlet c";
        var lines = new ToyDecorator().Decorate(text);

        Assert.Equal(4, lines.Count);
        Assert.Equal(
        [
            ("let", CodeClassification.Keyword), ("/* one", CodeClassification.Comment), ("two", CodeClassification.Comment),
            ("three */", CodeClassification.Comment), ("let", CodeClassification.Keyword), ("let", CodeClassification.Keyword),
        ], Spans(text, lines));
    }

    [Fact]
    public void Decorations_of_a_line_are_relative_to_it_and_cut_to_its_length()
    {
        var lines = new ToyDecorator().Decorate("x\n  TODO");
        var decoration = Assert.Single(lines[1].Decorations);

        Assert.Equal((2, 4, CodeDecorationKind.Squiggle, "Not done"), (decoration.Start, decoration.Length, decoration.Kind, decoration.ToolTip));
        Assert.True(lines[0].IsEmpty);
    }

    [Fact]
    public void Carriage_returns_are_not_part_of_a_line()
    {
        var lines = new ToyDecorator().Decorate("let\r\nlet\r\n");

        Assert.Equal(3, lines.Count);
        Assert.Equal(new CodeSpan(0, 3, CodeClassification.Keyword), Assert.Single(lines[1].Spans));
    }

    [Fact]
    public void The_built_in_decorator_colors_as_the_highlighter_did_with_comments_split_into_lines()
    {
        const string code = "/* a\nb */ var x = \"s\";\r\nint y = 42;";
        var lines = new RegexCodeDecorator("cs").Decorate(code);

        Assert.Equal(3, lines.Count);
        Assert.Equal(
        [
            ("/* a", CodeClassification.Comment), ("b */", CodeClassification.Comment), ("var", CodeClassification.Keyword),
            ("\"s\"", CodeClassification.String), ("int", CodeClassification.Keyword), ("42", CodeClassification.Number),
        ], Spans(code.Replace("\r", ""), lines));
        // Every token of the highlighter is there, cut at line ends.
        Assert.Equal(CodeHighlighter.Highlight(code, "cs").Count + 1, lines.Sum(l => l.Spans.Count));
    }

    [Fact]
    public void Languages_resolve_to_registered_then_built_in_then_none()
    {
        Assert.IsType<RegexCodeDecorator>(CodeDecorators.For("cs"));
        Assert.Same(CodeDecorators.For("json"), CodeDecorators.For("json"));
        Assert.Null(CodeDecorators.For("brainfuck"));
        Assert.Null(CodeDecorators.For(null));
        Assert.False(CodeDecorators.IsSupported("toy"));

        var changes = 0;
        void OnChanged(object? sender, EventArgs e) => changes++;
        CodeDecorators.Changed += OnChanged;
        try
        {
            CodeDecorators.Register("toy", () => new ToyDecorator());
            CodeDecorators.Register("Mermaid", () => new ToyDecorator());

            Assert.IsType<ToyDecorator>(CodeDecorators.For("TOY"));
            Assert.True(CodeDecorators.IsSupported("toy"));
            // Another name of a known language finds the registration.
            Assert.IsType<ToyDecorator>(CodeDecorators.For("mmd"));
        }
        finally
        {
            Assert.True(CodeDecorators.Unregister("toy"));
            Assert.True(CodeDecorators.Unregister("Mermaid"));
            CodeDecorators.Changed -= OnChanged;
        }
        Assert.False(CodeDecorators.Unregister("toy"));
        Assert.Null(CodeDecorators.For("toy"));
        Assert.IsType<RegexCodeDecorator>(CodeDecorators.For("mmd"));
        Assert.Equal(4, changes);
    }

    [Fact]
    public void After_an_edit_only_the_lines_whose_state_changed_are_decorated_again()
    {
        var cache = new CodeDecorationCache();
        var decorator = new ToyDecorator();
        var text = string.Join('\n', Enumerable.Range(0, 100).Select(i => $"let v{i}"));

        var first = cache.Update(text, decorator);
        Assert.Equal(100, cache.LinesDecorated);

        // An edit inside line 50: that line only.
        var edited = text.Replace("let v50", "let w50");
        var second = cache.Update(edited, decorator);
        Assert.Equal(101, cache.LinesDecorated);
        Assert.Same(first[49], second[49]);
        Assert.Same(first[51], second[51]);

        // Opening a comment: every line after it changes state, so all are decorated again and come out as comment.
        var opened = edited.Replace("let v10", "/* v10");
        var third = cache.Update(opened, decorator);
        Assert.Equal(101 + 90, cache.LinesDecorated);
        Assert.Equal(CodeClassification.Comment, Assert.Single(third[99].Spans).Classification);

        // Closing it in the next line: the lines after it start outside a comment again, unlike in the last version, so
        // they are decorated again and are keywords once more.
        var closed = opened.Replace("let v11", "*/ v11");
        var fourth = cache.Update(closed, decorator);
        Assert.Equal(CodeClassification.Keyword, Assert.Single(fourth[99].Spans).Classification);

        // Lines added at the end: the old last line ends the state the new ones start in.
        var before = cache.LinesDecorated;
        cache.Update(closed + "\nlet z", decorator);
        Assert.Equal(before + 2, cache.LinesDecorated);

        // The same text again: nothing to do.
        cache.Update(closed + "\nlet z", decorator);
        Assert.Equal(before + 2, cache.LinesDecorated);
    }

    [Fact]
    public void Classifications_fall_back_to_related_ones()
    {
        Assert.Equal("RiceCodeMethodBrush", CodeClassification.Method.BrushKey);
        Assert.Equal(CodeClassification.Type, CodeClassification.Method.Fallback);
        Assert.Equal(CodeClassification.Comment, CodeClassification.Excluded.Fallback);
        Assert.Equal(CodeClassification.Keyword, CodeClassification.Preprocessor.Fallback);
        Assert.Equal(new CodeClassification("Keyword.Control"), new CodeClassification("Keyword.Control.Flow").Fallback);
        Assert.Equal(CodeClassification.Keyword, new CodeClassification("Keyword.Control").Fallback);
        Assert.Null(CodeClassification.Keyword.Fallback);
        Assert.True(new CodeClassification("Comment.Doc").IsItalic);
        Assert.True(CodeClassification.Excluded.IsFaded);
    }

    [Fact]
    public void Segments_split_colored_pieces_where_decorations_start_and_end()
    {
        var line = new CodeLine([new CodeSpan(0, 6, CodeClassification.String)], [new CodeDecoration(4, 4, CodeDecorationKind.Faded)]);
        var segments = CodeTextRenderer.Segments([line], [0], CodeTextRenderer.Decorations([line], [0], null, 10), 10);

        Assert.Equal(
        [
            (0, 4, (CodeClassification?)CodeClassification.String, false),
            (4, 2, CodeClassification.String, true),
            (6, 2, null, true),
        ], segments.Select(s => (s.Start, s.Length, s.Classification, s.IsFaded)));
    }
}
