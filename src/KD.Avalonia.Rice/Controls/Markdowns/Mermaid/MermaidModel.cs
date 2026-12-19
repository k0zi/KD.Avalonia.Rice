using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Media;
using KD.Avalonia.Rice.Controls.Uml;

namespace KD.Avalonia.Rice.Controls.Markdowns;

public enum MermaidDiagramKind
{
    Unknown,
    Flowchart,
    Sequence,
    Class,
    State,
    EntityRelationship,
    Pie,
    Gantt,
    Mindmap,
}

/// <summary>A problem found while reading Mermaid text; <see cref="Line"/> is 1-based.</summary>
public sealed record MermaidDiagnostic(int Line, string Message)
{
    public override string ToString() => $"{Line}: {Message}";
}

/// <summary>
/// Mermaid text (the content of a <c>```mermaid</c> block or an <c>.mmd</c> file) read into a diagram. Sequence,
/// class and state diagrams become the UML models of <see cref="Uml"/> (<see cref="UmlSequenceDiagram"/>,
/// <see cref="UmlGraphDiagram"/>); the others are <see cref="MermaidDiagram"/>s. Reading never throws.
/// </summary>
public sealed class MermaidDocument
{
    internal MermaidDocument(MermaidDiagramKind kind, object? diagram, List<MermaidDiagnostic> diagnostics)
    {
        Kind = kind;
        Diagram = diagram;
        Diagnostics = diagnostics;
    }

    public MermaidDiagramKind Kind { get; }

    /// <summary>A <see cref="UmlDiagram"/> or a <see cref="MermaidDiagram"/>; null when the text is not a supported diagram.</summary>
    public object? Diagram { get; }

    public IReadOnlyList<MermaidDiagnostic> Diagnostics { get; }

    public static MermaidDocument Parse(string? text) => MermaidParser.Parse(text ?? "");

    public static MermaidDocument Load(string path) => Parse(File.ReadAllText(path));
}

/// <summary>A Mermaid diagram that has no UML model: flowchart, entity relationship, pie, gantt, mind map.</summary>
public abstract class MermaidDiagram : IUmlSceneSource
{
    public string? Title { get; set; }

    public abstract MermaidDiagramKind Kind { get; }

    UmlScene IUmlSceneSource.Build(UmlStyle style) => MermaidSceneBuilder.Build(this, style);
}

public enum MermaidDirection
{
    TopToBottom,
    BottomToTop,
    LeftToRight,
    RightToLeft,
}

// ---- flowchart ----

/// <summary>
/// Colors and line of a flowchart node or link, from <c>style</c>, <c>classDef</c> / <c>class</c> / <c>:::</c> and
/// <c>linkStyle</c>. Null values keep the theme's; the view shows them unless the theme is high contrast.
/// </summary>
public sealed record MermaidStyle
{
    /// <summary>Background of a node (<c>fill</c>).</summary>
    public Color? Fill { get; init; }

    /// <summary>Border of a node, the line of a link (<c>stroke</c>).</summary>
    public Color? Stroke { get; init; }

    /// <summary>Text color (<c>color</c>): the node's text, the link's label.</summary>
    public Color? Color { get; init; }

    /// <summary>Width of the border or line in pixels (<c>stroke-width</c>).</summary>
    public double? StrokeWidth { get; init; }

    /// <summary>Dashed border or line (<c>stroke-dasharray</c>).</summary>
    public bool? Dashed { get; init; }

    /// <summary>The values of <paramref name="other"/> over these.</summary>
    public MermaidStyle Merge(MermaidStyle? other) => other is null ? this : new MermaidStyle
    {
        Fill = other.Fill ?? Fill,
        Stroke = other.Stroke ?? Stroke,
        Color = other.Color ?? Color,
        StrokeWidth = other.StrokeWidth ?? StrokeWidth,
        Dashed = other.Dashed ?? Dashed,
    };

    /// <summary>
    /// Reads the CSS-like list of a styling statement: <c>fill:#f9f,stroke:#333,stroke-width:4px,color:#fff,stroke-dasharray: 5 5</c>.
    /// Colors are hex (<c>#rgb</c>, <c>#rrggbb</c>, <c>#rrggbbaa</c>), <c>rgb()</c> / <c>rgba()</c> or names; unknown properties are ignored.
    /// </summary>
    public static MermaidStyle Parse(string? text)
    {
        var style = new MermaidStyle();
        if (string.IsNullOrWhiteSpace(text))
            return style;
        foreach (Match m in Regex.Matches(text, @"([\w-]+)\s*:\s*((?:rgba?\([^)]*\)|[^,;])*)"))
        {
            var value = m.Groups[2].Value.Trim();
            switch (m.Groups[1].Value.ToLowerInvariant())
            {
                case "fill" or "background" or "background-color":
                    style = style with { Fill = ParseColor(value) ?? style.Fill };
                    break;
                case "stroke" or "border-color":
                    style = style with { Stroke = ParseColor(value) ?? style.Stroke };
                    break;
                case "color":
                    style = style with { Color = ParseColor(value) ?? style.Color };
                    break;
                case "stroke-width" or "border-width":
                    if (double.TryParse(value.Replace("px", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var width) && width >= 0)
                        style = style with { StrokeWidth = Math.Min(width, 12) };
                    break;
                case "stroke-dasharray":
                    style = style with { Dashed = value.Length > 0 && value != "0" && value != "none" };
                    break;
            }
        }
        return style;
    }

    private static Color? ParseColor(string value)
    {
        var rgb = Regex.Match(value, @"^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*([\d.]+)\s*)?\)$", RegexOptions.IgnoreCase);
        if (rgb.Success)
        {
            static byte Channel(string v) => (byte)Math.Clamp(int.Parse(v, CultureInfo.InvariantCulture), 0, 255);
            var alpha = rgb.Groups[4].Success && double.TryParse(rgb.Groups[4].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
                ? (byte)Math.Round(Math.Clamp(a, 0, 1) * 255) : (byte)255;
            return global::Avalonia.Media.Color.FromArgb(alpha, Channel(rgb.Groups[1].Value), Channel(rgb.Groups[2].Value), Channel(rgb.Groups[3].Value));
        }
        // CSS writes the alpha last (#rrggbbaa), Avalonia first (#aarrggbb).
        if (Regex.IsMatch(value, "^#[0-9a-fA-F]{8}$"))
            value = "#" + value[7..9] + value[1..7];
        return global::Avalonia.Media.Color.TryParse(value, out var color) ? color : null;
    }
}

public enum MermaidNodeShape
{
    Rectangle,
    Rounded,
    Stadium,
    Subroutine,
    Cylinder,
    Circle,
    DoubleCircle,
    Diamond,
    Hexagon,
    Parallelogram,
    ParallelogramAlt,
    Trapezoid,
    TrapezoidAlt,
    Asymmetric,
}

public sealed class MermaidNode(string id, string? text = null, MermaidNodeShape shape = MermaidNodeShape.Rectangle)
{
    public string Id { get; } = id;

    public string Text { get; set; } = text ?? id;

    public MermaidNodeShape Shape { get; set; } = shape;

    /// <summary>Classes given with <c>class</c> or <c>:::</c>, in order.</summary>
    public List<string> Classes { get; } = [];

    /// <summary>The node's colors: <c>classDef default</c>, its classes and its <c>style</c> merged; null for the theme's.</summary>
    public MermaidStyle? Style { get; set; }

    public override string ToString() => Text;
}

public enum MermaidLineStyle
{
    Solid,
    Dotted,
    Thick,
    Invisible,
}

public enum MermaidEdgeEnd
{
    None,
    Arrow,
    Circle,
    Cross,
}

public sealed class MermaidEdge(string from, string to)
{
    public string From { get; } = from;

    public string To { get; } = to;

    public string? Text { get; set; }

    public MermaidLineStyle Line { get; set; }

    public MermaidEdgeEnd FromEnd { get; set; }

    public MermaidEdgeEnd ToEnd { get; set; } = MermaidEdgeEnd.Arrow;

    /// <summary>Number of ranks the edge spans at least (<c>---&gt;</c> is 2).</summary>
    public int Length { get; set; } = 1;

    /// <summary>The link's line and label colors from <c>linkStyle</c> (its index or <c>default</c>); null for the theme's.</summary>
    public MermaidStyle? Style { get; set; }

    public override string ToString() => $"{From} → {To}";
}

public sealed class MermaidSubgraph(string id, string? title = null)
{
    public string Id { get; } = id;

    public string Title { get; set; } = title ?? id;

    public MermaidDirection? Direction { get; set; }

    /// <summary>Ids of the nodes directly in this subgraph.</summary>
    public List<string> Nodes { get; } = [];

    public List<MermaidSubgraph> Subgraphs { get; } = [];

    /// <summary>The box's colors from <c>style</c> or <c>class</c>; null for the theme's.</summary>
    public MermaidStyle? Style { get; set; }

    public override string ToString() => Title;
}

public sealed class MermaidFlowchart : MermaidDiagram
{
    public override MermaidDiagramKind Kind => MermaidDiagramKind.Flowchart;

    public MermaidDirection Direction { get; set; }

    public List<MermaidNode> Nodes { get; } = [];

    public List<MermaidEdge> Edges { get; } = [];

    /// <summary>Top level subgraphs; nested ones are in <see cref="MermaidSubgraph.Subgraphs"/>.</summary>
    public List<MermaidSubgraph> Subgraphs { get; } = [];

    /// <summary>The <c>classDef</c>s by name (<c>default</c> applies to every node).</summary>
    public Dictionary<string, MermaidStyle> ClassDefinitions { get; } = [];

    public MermaidNode? Find(string id) => Nodes.FirstOrDefault(n => n.Id == id);
}

// ---- entity relationship ----

public sealed class MermaidAttribute(string type, string name)
{
    public string Type { get; set; } = type;

    public string Name { get; set; } = name;

    /// <summary>PK, FK, UK (comma separated in the source).</summary>
    public List<string> Keys { get; } = [];

    public string? Comment { get; set; }
}

public sealed class MermaidEntity(string id, string? label = null)
{
    public string Id { get; } = id;

    public string Label { get; set; } = label ?? id;

    public List<MermaidAttribute> Attributes { get; } = [];

    public override string ToString() => Label;
}

public enum MermaidCardinality
{
    ZeroOrOne,
    ExactlyOne,
    ZeroOrMore,
    OneOrMore,
}

public sealed class MermaidRelationship(string from, string to)
{
    public string From { get; } = from;

    public string To { get; } = to;

    public MermaidCardinality FromCardinality { get; set; } = MermaidCardinality.ExactlyOne;

    public MermaidCardinality ToCardinality { get; set; } = MermaidCardinality.ExactlyOne;

    /// <summary>Solid line (<c>--</c>); a dashed line (<c>..</c>) is non-identifying.</summary>
    public bool IsIdentifying { get; set; } = true;

    public string? Label { get; set; }

    public override string ToString() => $"{From} → {To}";
}

public sealed class MermaidErDiagram : MermaidDiagram
{
    public override MermaidDiagramKind Kind => MermaidDiagramKind.EntityRelationship;

    public MermaidDirection Direction { get; set; }

    public List<MermaidEntity> Entities { get; } = [];

    public List<MermaidRelationship> Relationships { get; } = [];

    public MermaidEntity GetOrAdd(string id)
    {
        var entity = Entities.FirstOrDefault(e => e.Id == id);
        if (entity is null)
        {
            entity = new MermaidEntity(id);
            Entities.Add(entity);
        }
        return entity;
    }
}

// ---- pie ----

public sealed record MermaidPieSlice(string Label, double Value)
{
    public override string ToString() => Label;
}

public sealed class MermaidPie : MermaidDiagram
{
    public override MermaidDiagramKind Kind => MermaidDiagramKind.Pie;

    /// <summary>Shows the values next to the labels of the legend.</summary>
    public bool ShowData { get; set; }

    public List<MermaidPieSlice> Slices { get; } = [];
}

// ---- gantt ----

public sealed class MermaidGanttTask(string name)
{
    public string Name { get; set; } = name;

    public string? Id { get; set; }

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    public bool IsDone { get; set; }

    public bool IsActive { get; set; }

    public bool IsCritical { get; set; }

    public bool IsMilestone { get; set; }

    public override string ToString() => Name;
}

public sealed class MermaidGanttSection(string name)
{
    public string Name { get; set; } = name;

    public List<MermaidGanttTask> Tasks { get; } = [];

    public override string ToString() => Name;
}

public sealed class MermaidGantt : MermaidDiagram
{
    public override MermaidDiagramKind Kind => MermaidDiagramKind.Gantt;

    /// <summary>.NET format of the time axis labels; null chooses one by the time span.</summary>
    public string? AxisFormat { get; set; }

    public List<MermaidGanttSection> Sections { get; } = [];
}

// ---- mind map ----

public enum MermaidMindmapShape
{
    Default,
    Square,
    Rounded,
    Circle,
    Bang,
    Cloud,
    Hexagon,
}

public sealed class MermaidMindmapNode(string text, MermaidMindmapShape shape = MermaidMindmapShape.Default)
{
    public string Text { get; set; } = text;

    public MermaidMindmapShape Shape { get; set; } = shape;

    public List<MermaidMindmapNode> Children { get; } = [];

    public override string ToString() => Text;
}

public sealed class MermaidMindmap : MermaidDiagram
{
    public override MermaidDiagramKind Kind => MermaidDiagramKind.Mindmap;

    public MermaidMindmapNode? Root { get; set; }
}
