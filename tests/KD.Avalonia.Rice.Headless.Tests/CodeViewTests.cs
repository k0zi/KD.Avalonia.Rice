using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Controls.Code;
using KD.Avalonia.Rice.Controls.Diffs;
using KD.Avalonia.Rice.Controls.Markdowns;

namespace KD.Avalonia.Rice.Headless.Tests;

/// <summary>The code controls on screen with a decorator: colors, decorations, line numbers, tool tips, themes.</summary>
public class CodeViewTests
{
    /// <summary><c>let</c> a keyword, <c>/* … */</c> comments over lines, <c>TODO</c> squiggled with a tool tip.</summary>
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
                    state = end < 0 ? 1 : 0;
                }
                else if (line[i..].StartsWith("/*"))
                    state = 1;
                else if (line[i..].StartsWith("let"))
                {
                    output.Add(i, 3, CodeClassification.Keyword);
                    i += 3;
                }
                else if (line[i..].StartsWith("TODO"))
                {
                    output.Decorate(i, 4, CodeDecorationKind.Squiggle, toolTip: "Not done");
                    i += 4;
                }
                else
                    i++;
            }
            return state;
        }
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 600, Height = 400, Content = content };
        window.Show();
        Settle(window);
        return window;
    }

    private static void Settle(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static IBrush? Resource(Control control, string key) =>
        control.TryFindResource(key, control.ActualThemeVariant, out var value) ? value as IBrush : null;

    /// <summary>The foreground of the text run over character <paramref name="index"/>.</summary>
    private static IBrush? BrushAt(TextLayout layout, int index)
    {
        foreach (var line in layout.TextLines)
        {
            var position = line.FirstTextSourceIndex;
            foreach (var run in line.TextRuns)
            {
                if (index >= position && index < position + run.Length)
                    return run.Properties?.ForegroundBrush;
                position += run.Length;
            }
        }
        return null;
    }

    private static Color Color(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    /// <summary>Whether a pixel in <paramref name="area"/> of <paramref name="visual"/> has (about) <paramref name="color"/>.</summary>
    private static bool HasColorNear(Window window, Visual visual, Rect area, Color color)
    {
        using var frame = window.CaptureRenderedFrame()!;
        var size = frame.PixelSize;
        var stride = size.Width * 4;
        var bytes = new byte[stride * size.Height];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect(size), handle.AddrOfPinnedObject(), bytes.Length, stride);
        }
        finally
        {
            handle.Free();
        }
        var bgra = frame.Format is not { } format || format == PixelFormat.Bgra8888;
        var topLeft = visual.TranslatePoint(area.TopLeft, window)!.Value;
        for (var y = (int)topLeft.Y; y < (int)(topLeft.Y + area.Height); y++)
        {
            for (var x = (int)topLeft.X; x < (int)(topLeft.X + area.Width); x++)
            {
                if (x < 0 || y < 0 || x >= size.Width || y >= size.Height)
                    continue;
                var offset = y * stride + x * 4;
                var (r, g, b) = bgra ? (bytes[offset + 2], bytes[offset + 1], bytes[offset]) : (bytes[offset], bytes[offset + 1], bytes[offset + 2]);
                if (Math.Abs(r - color.R) < 40 && Math.Abs(g - color.G) < 40 && Math.Abs(b - color.B) < 40)
                    return true;
            }
        }
        return false;
    }

    [AvaloniaFact]
    public void The_code_view_colors_with_the_theme_brushes_of_the_languages_decorator()
    {
        var view = new RiceCodeView { Text = "var x = 1; // note", Language = "cs" };
        var window = Show(view);
        var layout = view.TextPart!.TextLayout;

        Assert.IsType<RegexCodeDecorator>(view.ActualDecorator);
        Assert.Same(Resource(view, "RiceCodeKeywordBrush"), BrushAt(layout, 0));
        Assert.Same(Resource(view, "RiceCodeNumberBrush"), BrushAt(layout, 8));
        Assert.Equal(FontStyle.Italic, layout.TextLines[0].TextRuns.Last().Properties!.Typeface.Style);
        window.Close();
    }

    [AvaloniaFact]
    public void A_decorator_of_its_own_wins_over_the_language()
    {
        var view = new RiceCodeView { Text = "let a\n/* b\nc */ let d", Language = "cs", Decorator = new ToyDecorator() };
        var window = Show(view);
        var lines = view.TextPart!.DecoratedLines;

        Assert.IsType<ToyDecorator>(view.ActualDecorator);
        Assert.Equal(CodeClassification.Comment, Assert.Single(lines[1].Spans).Classification);
        Assert.Equal(CodeClassification.Keyword, lines[2].Spans[1].Classification);
        Assert.Same(Resource(view, "RiceCodeCommentBrush"), BrushAt(view.TextPart.TextLayout, "let a\n/*".Length));
        window.Close();
    }

    [AvaloniaFact]
    public void Decorations_are_drawn_behind_and_under_the_text()
    {
        var text = "alpha beta gamma";
        var view = new RiceCodeView
        {
            Text = text,
            ShowLineNumbers = false,
            Decorations =
            [
                new CodeDecoration(0, 5, CodeDecorationKind.Background) { Brush = Brushes.Red },
                new CodeDecoration(11, 5, CodeDecorationKind.Squiggle) { Brush = Brushes.Blue },
            ],
        };
        var window = Show(view);
        var block = view.TextPart!;
        var alpha = block.TextLayout.HitTestTextRange(0, 5).First();
        var gamma = block.TextLayout.HitTestTextRange(11, 5).First();

        Assert.True(HasColorNear(window, block, alpha, Colors.Red));
        Assert.True(HasColorNear(window, block, new Rect(gamma.X, gamma.Bottom - 6, gamma.Width, 6), Colors.Blue));
        // Not where there is no decoration.
        var beta = block.TextLayout.HitTestTextRange(6, 4).First();
        Assert.False(HasColorNear(window, block, beta, Colors.Red));
        Assert.False(HasColorNear(window, block, new Rect(beta.X, beta.Bottom - 6, beta.Width, 6), Colors.Blue));
        window.Close();
    }

    [AvaloniaFact]
    public void Faded_text_is_drawn_at_half_strength()
    {
        var view = new RiceCodeView { Text = "kept gone", Decorations = [new CodeDecoration(5, 4, CodeDecorationKind.Faded)] };
        var window = Show(view);
        var layout = view.TextPart!.TextLayout;

        var normal = Assert.IsAssignableFrom<ISolidColorBrush>(BrushAt(layout, 0));
        var faded = Assert.IsAssignableFrom<ISolidColorBrush>(BrushAt(layout, 6));
        Assert.Equal(normal.Color, faded.Color);
        Assert.Equal(normal.Opacity * 0.5, faded.Opacity, 3);
        window.Close();
    }

    [AvaloniaFact]
    public void The_tool_tip_of_a_decoration_shows_under_the_pointer()
    {
        var view = new RiceCodeView { Text = "let x = TODO", Decorator = new ToyDecorator() };
        var window = Show(view);
        var block = view.TextPart!;
        var todo = block.TextLayout.HitTestTextRange(8, 4).First();
        var let = block.TextLayout.HitTestTextRange(0, 3).First();

        window.MouseMove(block.TranslatePoint(todo.Center, window)!.Value);
        Assert.Equal("Not done", ToolTip.GetTip(view));
        window.MouseMove(block.TranslatePoint(let.Center, window)!.Value);
        Assert.Null(ToolTip.GetTip(view));
        window.Close();
    }

    [AvaloniaFact]
    public void Line_numbers_start_at_the_first_line_number_and_text_can_be_selected()
    {
        var view = new RiceCodeView { Text = "a\nb\nc" };
        var window = Show(view);
        var gutter = view.GetVisualDescendants().OfType<RiceCodeGutter>().Single();
        var narrow = gutter.Bounds.Width;

        view.FirstLineNumber = 9998;
        Settle(window);
        Assert.Equal(9998, gutter.FirstNumber);
        Assert.True(gutter.Bounds.Width > narrow);

        view.SelectAll();
        Assert.Equal("a\nb\nc", view.SelectedText);

        view.ShowLineNumbers = false;
        Settle(window);
        Assert.False(gutter.IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void A_theme_change_recolors_the_code()
    {
        var app = Application.Current!;
        var view = new RiceCodeView { Text = "var x", Language = "cs" };
        var window = Show(view);
        try
        {
            app.RequestedThemeVariant = ThemeVariant.Light;
            Settle(window);
            var light = Color(BrushAt(view.TextPart!.TextLayout, 0));
            app.RequestedThemeVariant = ThemeVariant.Dark;
            Settle(window);
            var dark = Color(BrushAt(view.TextPart.TextLayout, 0));

            Assert.NotEqual(light, dark);
            Assert.Equal(Color(Resource(view, "RiceCodeKeywordBrush")), dark);
        }
        finally
        {
            app.RequestedThemeVariant = ThemeVariant.Default;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_registered_decorator_colors_its_language_everywhere_and_controls_follow_registrations()
    {
        var view = new RiceCodeView { Text = "let a", Language = "toylang" };
        var markdown = new MarkdownView { Markdown = "```toylang\nlet b\n```" };
        var window = Show(new StackPanel { Children = { view, markdown } });
        Assert.Null(view.ActualDecorator);

        try
        {
            CodeDecorators.Register("toylang", () => new ToyDecorator());
            Settle(window);

            Assert.IsType<ToyDecorator>(view.ActualDecorator);
            Assert.Same(Resource(view, "RiceCodeKeywordBrush"), BrushAt(view.TextPart!.TextLayout, 0));
            var block = markdown.GetVisualDescendants().OfType<SelectableTextBlock>().Single(b => b.Inlines?.Count > 0);
            var run = block.Inlines!.OfType<Run>().First(r => r.Text == "let");
            Assert.Same(Resource(view, "RiceCodeKeywordBrush"), run.Foreground);
        }
        finally
        {
            CodeDecorators.Unregister("toylang");
        }
        Settle(window);
        Assert.Null(view.ActualDecorator);
        window.Close();
    }

    [AvaloniaFact]
    public void The_diff_view_colors_both_sides_with_its_decorator()
    {
        var diff = new RiceDiffView { OldText = "let a\nTODO", NewText = "let a\nlet b TODO", Decorator = new ToyDecorator() };
        var window = Show(diff);

        Assert.IsType<ToyDecorator>(diff.ActualDecorator);
        Assert.Equal(CodeClassification.Keyword, Assert.Single(diff.LineOf(true, 1).Spans).Classification);
        Assert.Equal(2, diff.LineOf(false, 2).Spans.Count + diff.LineOf(false, 2).Decorations.Count);
        Assert.True(diff.LineOf(false, 9).IsEmpty);

        // Another decorator keeps the diff and colors it again.
        var document = diff.Document;
        diff.Decorator = null;
        diff.Language = "cs";
        Settle(window);
        Assert.Same(document, diff.Document);
        Assert.IsType<RegexCodeDecorator>(diff.ActualDecorator);
        Assert.True(diff.LineOf(true, 1).IsEmpty);
        window.Close();
    }

    [AvaloniaFact]
    public void The_editor_takes_a_decorator_decorations_and_colors_only_what_an_edit_changed()
    {
        var text = string.Join('\n', Enumerable.Range(0, 200).Select(i => $"let v{i} = {i}"));
        var editor = new RiceCodeEditor { Text = text, Decorator = new ToyDecorator(), Decorations = [new CodeDecoration(0, 3, CodeDecorationKind.Underline)] };
        var window = Show(editor);
        var presenter = editor.GetVisualDescendants().OfType<RiceCodeTextPresenter>().Single();

        Assert.Same(Resource(editor, "RiceCodeKeywordBrush"), BrushAt(presenter.TextLayout, 0));
        Assert.Single(presenter.DrawnDecorations);
        Assert.Equal(2, editor.GetVisualDescendants().OfType<RiceCodeDecorationLayer>().Count(l => l.Presenter == presenter));
        var decorated = presenter.Cache.LinesDecorated;

        editor.CaretIndex = text.IndexOf("v100", StringComparison.Ordinal);
        editor.SelectedText = "w";
        Settle(window);
        Assert.Equal(decorated + 1, presenter.Cache.LinesDecorated);
        window.Close();
    }
}
