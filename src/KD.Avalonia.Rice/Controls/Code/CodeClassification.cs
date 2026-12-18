using KD.Avalonia.Rice.Controls.Markdowns;

namespace KD.Avalonia.Rice.Controls.Code;

/// <summary>
/// What a colored piece of code is: a keyword, a type, a comment, … The color comes from the
/// <c>RiceCode{Name}Brush</c> resource of the theme (<see cref="BrushKey"/>). A name of its own is fine too: a name with
/// a dot (<c>Keyword.Control</c>) takes the color of the part before the dot when the theme has none for it, and the
/// well known names fall back to a related one (<see cref="Fallback"/>); without any, the text keeps its color.
/// </summary>
public readonly record struct CodeClassification(string Name)
{
    public static readonly CodeClassification Keyword = new(nameof(Keyword));
    public static readonly CodeClassification Type = new(nameof(Type));
    public static readonly CodeClassification String = new(nameof(String));
    public static readonly CodeClassification Number = new(nameof(Number));
    public static readonly CodeClassification Comment = new(nameof(Comment));
    public static readonly CodeClassification Operator = new(nameof(Operator));
    public static readonly CodeClassification Tag = new(nameof(Tag));
    public static readonly CodeClassification Attribute = new(nameof(Attribute));
    public static readonly CodeClassification Preprocessor = new(nameof(Preprocessor));
    public static readonly CodeClassification Method = new(nameof(Method));
    public static readonly CodeClassification Parameter = new(nameof(Parameter));
    public static readonly CodeClassification Variable = new(nameof(Variable));
    public static readonly CodeClassification Field = new(nameof(Field));
    public static readonly CodeClassification Property = new(nameof(Property));
    public static readonly CodeClassification Namespace = new(nameof(Namespace));
    public static readonly CodeClassification Constant = new(nameof(Constant));

    /// <summary>Code left out (a false <c>#if</c> block): drawn faded.</summary>
    public static readonly CodeClassification Excluded = new(nameof(Excluded));

    /// <summary>The theme resource of the color: <c>RiceCode{Name}Brush</c>.</summary>
    public string BrushKey => "RiceCode" + Name + "Brush";

    /// <summary>Comments are drawn italic.</summary>
    public bool IsItalic => Name == nameof(Comment) || Name.StartsWith(nameof(Comment) + ".", StringComparison.Ordinal);

    /// <summary>Excluded code is drawn faded.</summary>
    public bool IsFaded => Name == nameof(Excluded);

    /// <summary>
    /// The classification whose color is used when the theme has none for this one: the part before the last dot of
    /// the name, else for the well known names a related one (a method is colored as a type, a preprocessor directive
    /// as a keyword, a constant as a number, excluded code as a comment); null: the text color.
    /// </summary>
    public CodeClassification? Fallback
    {
        get
        {
            if (string.IsNullOrEmpty(Name))
                return null;
            var dot = Name.LastIndexOf('.');
            if (dot > 0)
                return new CodeClassification(Name[..dot]);
            return Name switch
            {
                nameof(Method) or nameof(Namespace) => Type,
                nameof(Preprocessor) => Keyword,
                nameof(Constant) => Number,
                nameof(Excluded) => Comment,
                nameof(Field) or nameof(Parameter) => Variable,
                _ => null,
            };
        }
    }

    /// <summary>The classification of a token of <see cref="CodeHighlighter"/>.</summary>
    public static CodeClassification From(CodeTokenKind kind) => kind switch
    {
        CodeTokenKind.Keyword => Keyword,
        CodeTokenKind.Type => Type,
        CodeTokenKind.String => String,
        CodeTokenKind.Number => Number,
        CodeTokenKind.Comment => Comment,
        CodeTokenKind.Operator => Operator,
        CodeTokenKind.Tag => Tag,
        _ => Attribute,
    };

    public override string ToString() => Name;
}
