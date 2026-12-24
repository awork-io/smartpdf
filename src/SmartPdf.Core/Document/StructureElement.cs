using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// A node of the structure tree. Its kids are child elements and marked content, in reading order.
/// </summary>
internal sealed class StructureElement
{
    private readonly List<object> _kids = [];

    internal StructureElement(DocumentBuilder document, StructureRole role, string? alternateText)
    {
        Document = document;
        Role = role;
        AlternateText = alternateText;
    }

    internal DocumentBuilder Document { get; }

    internal StructureRole Role { get; }

    /// <summary>Gets the replacement text for content that is not text, such as a figure.</summary>
    internal string? AlternateText { get; }

    /// <summary>Gets or sets the element identifier, unique in the document and listed in <c>/IDTree</c>.</summary>
    internal string? Id { get; set; }

    /// <summary>Gets or sets the attribute object, such as the scope of a table header.</summary>
    internal CosDictionary? Attributes { get; set; }

    /// <summary>
    /// Gets the kids: <see cref="StructureElement"/>, <see cref="MarkedContentReference"/> or
    /// <see cref="AnnotationReference"/>.
    /// </summary>
    internal IReadOnlyList<object> Kids => _kids;

    internal StructureElement Add(StructureRole role, string? alternateText = null)
    {
        var child = new StructureElement(Document, role, alternateText);
        _kids.Add(child);
        return child;
    }

    internal void AddContent(MarkedContentReference content) => _kids.Add(content);

    internal void AddAnnotation(AnnotationReference annotation) => _kids.Add(annotation);
}
