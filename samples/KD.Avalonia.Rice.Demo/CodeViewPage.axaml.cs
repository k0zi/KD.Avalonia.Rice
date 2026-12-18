using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using KD.Avalonia.Rice.Controls;
using KD.Avalonia.Rice.Controls.Code;

namespace KD.Avalonia.Rice.Demo;

public partial class CodeViewPage : UserControl
{
    private const string Log = """
        2026-12-17 09:41:02 INFO  Server started on port 8080
        2026-12-17 09:41:07 INFO  GET /api/orders 200 (12 ms)
        2026-12-17 09:42:13 WARN  Slow query on "orders" (1840 ms)
        2026-12-17 09:42:15 ERROR Order 1042 could not be saved
            at Shop.Orders.Save(Order order)
            at Shop.Api.OrdersController.Post(OrderDto dto)
        2026-12-17 09:42:16 INFO  Retrying order 1042
        2026-12-17 09:42:16 INFO  Order 1042 saved
        """;

    private const string Json = """
        {
          "name": "rice-demo",
          "version": "26.12.1",
          "private": true,
          "settings": { "theme": "ubuntu", "fontSize": 13 }
        }
        """;

    public CodeViewPage()
    {
        InitializeComponent();
        SampleSwitch.SelectionChanged += (_, _) => ShowSample();
        WrapCheck.IsCheckedChanged += (_, _) => View.TextWrapping = WrapCheck.IsChecked == true ? TextWrapping.Wrap : TextWrapping.NoWrap;
        ShowSample();
    }

    private void ShowSample()
    {
        var tag = (SampleSwitch.SelectedItem as RiceSegmentedItem)?.Tag as string ?? "cs";
        View.Decorations = null;
        switch (tag)
        {
            case "log":
                View.Language = null;
                View.Decorator = new LogDecorator();
                View.Text = Log;
                Info.Text = "LogDecorator: timestamps and levels colored, a WARN squiggled, an ERROR line tinted, and the stack trace after it faded (a state carried from line to line).";
                break;
            case "json":
                View.Decorator = null;
                View.Language = "json";
                View.Text = Json;
                Info.Text = "The built in decorator of the language (Language = \"json\").";
                break;
            default:
                var code = CodeEditorPage.Samples["cs"].Replace("Increment", "Incremnt");
                View.Decorator = null;
                View.Language = "cs";
                View.Text = code;
                View.Decorations = Marks(code);
                Info.Text = "Decorations: the hits of \"_count\" behind the text, a squiggle under \"Incremnt\" and a warning under 100 (point at them), the unused using faded.";
                break;
        }
    }

    // Marks like an IDE's: search hits, an error, a warning and an unused using.
    private static List<CodeDecoration> Marks(string code)
    {
        var marks = new List<CodeDecoration>();
        for (var i = code.IndexOf("_count", StringComparison.Ordinal); i >= 0; i = code.IndexOf("_count", i + 1, StringComparison.Ordinal))
            marks.Add(new CodeDecoration(i, "_count".Length, CodeDecorationKind.Background));
        var typo = code.IndexOf("Incremnt", StringComparison.Ordinal);
        marks.Add(new CodeDecoration(typo, "Incremnt".Length, CodeDecorationKind.Squiggle)
        {
            ToolTip = "CS1061: 'Counter' does not contain a definition for 'Incremnt'",
        });
        var limit = code.IndexOf("100", StringComparison.Ordinal);
        marks.Add(new CodeDecoration(limit, 3, CodeDecorationKind.Squiggle, "RiceCodeWarningBrush") { ToolTip = "Magic number: name it" });
        var usingLine = code.IndexOf("using Avalonia.Controls;", StringComparison.Ordinal);
        marks.Add(new CodeDecoration(usingLine, "using Avalonia.Controls;".Length, CodeDecorationKind.Faded) { ToolTip = "Unnecessary using directive" });
        return marks;
    }
}

/// <summary>
/// A decorator of its own for a log: the timestamp as a number, the level as a keyword, quoted text as a string. A WARN
/// line is squiggled, an ERROR line tinted, and the indented lines after an ERROR (its stack trace) are faded: the
/// state 1 carries "inside a stack trace" from line to line.
/// </summary>
public sealed class LogDecorator : CodeDecorator
{
    private static readonly IBrush ErrorTint = new ImmutableSolidColorBrush(Colors.Red, 0.12);

    public override int DecorateLine(ReadOnlySpan<char> line, int state, CodeLineBuilder output)
    {
        if (state == 1 && line.Length > 0 && char.IsWhiteSpace(line[0]))
        {
            output.Decorate(0, line.Length, CodeDecorationKind.Faded);
            return 1;
        }
        if (line.Length < 25)
            return 0;
        output.Add(0, 19, CodeClassification.Number);
        var level = line[20..25].Trim().ToString();
        output.Add(20, level.Length, CodeClassification.Keyword);
        var quote = line.IndexOf('"');
        var end = quote >= 0 ? line[(quote + 1)..].IndexOf('"') : -1;
        if (end >= 0)
            output.Add(quote, end + 2, CodeClassification.String);
        switch (level)
        {
            case "WARN":
                output.Decorate(26, line.Length - 26, CodeDecorationKind.Squiggle, "RiceCodeWarningBrush", "Slow queries are logged over 1 s");
                return 0;
            case "ERROR":
                output.Add(new CodeDecoration(0, line.Length, CodeDecorationKind.Background) { Brush = ErrorTint });
                return 1;
            default:
                return 0;
        }
    }
}
