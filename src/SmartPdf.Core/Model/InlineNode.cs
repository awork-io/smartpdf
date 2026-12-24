using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A node that flows inside a line of text.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TextRun), "text")]
[JsonDerivedType(typeof(Strong), "strong")]
[JsonDerivedType(typeof(Emphasis), "emphasis")]
[JsonDerivedType(typeof(Link), "link")]
[JsonDerivedType(typeof(PageNumber), "pageNumber")]
[JsonDerivedType(typeof(PageCount), "pageCount")]
public abstract record InlineNode
{
    private protected InlineNode()
    {
    }

    /// <summary>
    /// Converts a string to a <see cref="TextRun"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    public static implicit operator InlineNode(string text) => new TextRun(text);
}
