namespace SmartPdf.Core.Model;

/// <summary>
/// Default text styles per semantic node type. A node's own style wins over the theme.
/// </summary>
public sealed record Theme
{
    /// <summary>Base style of all text in the document.</summary>
    public TextStyle? Text { get; init; }

    /// <summary>Style of paragraphs.</summary>
    public TextStyle? Paragraph { get; init; }

    /// <summary>Style of level 1 headings.</summary>
    public TextStyle? Heading1 { get; init; }

    /// <summary>Style of level 2 headings.</summary>
    public TextStyle? Heading2 { get; init; }

    /// <summary>Style of level 3 headings.</summary>
    public TextStyle? Heading3 { get; init; }

    /// <summary>Style of level 4 headings.</summary>
    public TextStyle? Heading4 { get; init; }

    /// <summary>Style of level 5 headings.</summary>
    public TextStyle? Heading5 { get; init; }

    /// <summary>Style of level 6 headings.</summary>
    public TextStyle? Heading6 { get; init; }

    /// <summary>Style of strong text.</summary>
    public TextStyle? Strong { get; init; }

    /// <summary>Style of emphasized text.</summary>
    public TextStyle? Emphasis { get; init; }

    /// <summary>Style of links; they are blue if no color is set.</summary>
    public TextStyle? Link { get; init; }

    /// <summary>Named styles. A text node picks one with its <c>StyleName</c>.</summary>
    public StyleMap Styles { get; init => field = value ?? []; } = [];
}
