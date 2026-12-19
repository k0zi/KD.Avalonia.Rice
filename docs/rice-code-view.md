# RiceCodeView and code decorators

`RiceCodeView` shows code read only: syntax colors, marked ranges with tool tips, line numbers, selection and copy. Use
it for previews, hovers, logs and snippets. The colors come from a **code decorator**, the same one the
[code editor](rice-code-editor.md), the [diff view](rice-diff.md) and the code blocks of the [Markdown view](rice-markdown.md)
use: the built in one of the language, or one of your own.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/code-view-dark.png" />
  <img src="images/code-view.png" alt="RiceCodeView" width="800" />
</picture>

```xml
xmlns:code="clr-namespace:KD.Avalonia.Rice.Controls.Code;assembly=KD.Avalonia.Rice"

<code:RiceCodeView Text="{Binding Snippet}" Language="cs" FirstLineNumber="120" />
```

## Properties

| Member | Default | Description |
|--------|---------|-------------|
| `Text` | `null` | The code (`\n` or `\r\n` line breaks). |
| `Language` | `null` | Language of the colors, as in a Markdown info string (`cs`, `xaml`, `json`, `py`, …); the decorator comes from `CodeDecorators.For(Language)`. |
| `Decorator` | `null` | A `CodeDecorator` of its own; wins over `Language`. |
| `Decorations` | `null` | `IReadOnlyList<CodeDecoration>`: ranges to mark, counted from the start of the text. |
| `ShowLineNumbers` | `true` | Line numbers on the left. |
| `FirstLineNumber` | `1` | Number of the first line, for a part of a file. |
| `TextWrapping` | `NoWrap` | `Wrap`: long lines wrap; wrapped rows get no number. |
| `SelectionBrush` | `RiceSelectedRowBrush` | Behind the selection; the selected code keeps its colors. |
| `SelectedText`, `SelectAll()`, `Copy()` | | The selection (Ctrl+A, Ctrl+C work too). |
| `ActualDecorator` | | The decorator in use; null: plain text. |

## Decorations

A `CodeDecoration` marks `Length` characters from `Start`:

| `Kind` | Draws | Default brush |
|--------|-------|---------------|
| `Background` | A rounded box behind the text (search hits) | `RiceCodeMatchBrush` |
| `Underline` | A straight line under the text | `RiceCodeInfoBrush` |
| `Squiggle` | A wavy line under the text (errors, warnings) | `RiceCodeErrorBrush` |
| `Strikethrough` | A line through the text (obsolete code) | `RiceForegroundBrush` |
| `Faded` | The text at half strength (unused or excluded code) | – |

`BrushKey` names another theme resource (`RiceCodeWarningBrush` for a warning), `Brush` gives a brush of its own, and
`ToolTip` shows while the pointer rests on the range (also in `RiceCodeEditor`).

```csharp
view.Decorations =
[
    new CodeDecoration(error.Start, error.Length, CodeDecorationKind.Squiggle) { ToolTip = error.Message },
    new CodeDecoration(warning.Start, warning.Length, CodeDecorationKind.Squiggle, "RiceCodeWarningBrush") { ToolTip = warning.Message },
    new CodeDecoration(hit, term.Length, CodeDecorationKind.Background),
];
```

## Writing a decorator

A `CodeDecorator` works a line at a time. `DecorateLine` gets a line (without its line break) and the state the line
before ended in, adds colored pieces (`output.Add(start, length, classification)`) and marked ranges
(`output.Decorate(...)` or `output.Add(decoration)`), and returns the state the line ends in. A construct over several
lines is carried as that number, so after an edit in `RiceCodeEditor` only the lines from the edit on are decorated
again, and only until a line starts in the state it started in before.

```csharp
public sealed class IniDecorator : CodeDecorator
{
    // State 1: inside a value continued with a trailing backslash.
    public override int DecorateLine(ReadOnlySpan<char> line, int state, CodeLineBuilder output)
    {
        if (state == 0 && line.TrimStart().StartsWith(";"))
        {
            output.Add(0, line.Length, CodeClassification.Comment);
            return 0;
        }
        if (state == 0 && line.StartsWith("["))
        {
            output.Add(0, line.Length, CodeClassification.Tag);
            return 0;
        }
        var equals = state == 0 ? line.IndexOf('=') : -1;
        if (equals > 0)
            output.Add(0, equals, CodeClassification.Attribute);
        output.Add(equals + 1, line.Length - equals - 1, CodeClassification.String);
        return line.EndsWith("\\") ? 1 : 0;
    }
}
```

Set `NeedsWholeText` (and override `Decorate(string)`) for a decorator that needs the whole text at once, like the
built in `RegexCodeDecorator`, which colors with patterns over several lines.

### Classifications and colors

A piece is colored by its `CodeClassification`, from the theme resource `RiceCode{Name}Brush`: `Keyword`, `Type`,
`String`, `Number`, `Comment` (italic), `Operator`, `Tag`, `Attribute`, `Preprocessor`, `Method`, `Parameter`,
`Variable`, `Field`, `Property`, `Namespace`, `Constant` and `Excluded` (faded). A name of your own works too: without a
brush for it, `Keyword.Control` falls back to `Keyword`, `Method` to `Type`, `Constant` to `Number`, `Excluded` to
`Comment`; with no brush at all the piece keeps the text color. Every Rice theme has all the brushes above, readable at
7:1 in the High Contrast theme.

### Registering a decorator for a language

```csharp
CodeDecorators.Register("ini", () => new IniDecorator());
CodeDecorators.Register("csharp", () => new MyRoslynDecorator()); // covers "cs" and "c#" too
```

Every code control without a `Decorator` of its own then colors the language with it, code blocks of the Markdown view
included; the controls already showing code decorate it again. `CodeDecorators.For(language)` gives the registered
decorator, else the built in `RegexCodeDecorator` (C#, XML / XAML / HTML, JSON, JavaScript / TypeScript, Python, bash,
SQL, YAML, PlantUML, Mermaid, .NET IL), else null; `Unregister` takes a registration back.

## Styling

Background `RiceMarkdownCodeBrush` (like the editor and the Markdown code blocks), numbers in `RiceForegroundMutedBrush`,
the border in the accent color while the selection has the focus. Template parts: `PART_Text` (a `SelectableTextBlock`),
`PART_Gutter` (`RiceCodeGutter`), `PART_ScrollViewer`.
