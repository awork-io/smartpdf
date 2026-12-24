namespace SmartPdf.Core.Model;

/// <summary>
/// How an attached file relates to the document (<c>/AFRelationship</c>, ISO 32000-2 §7.11.3).
/// Member names are the PDF names.
/// </summary>
public enum AttachmentRelationship
{
    /// <summary>The data the visible content was derived from, for example the values behind a chart.</summary>
    Data,

    /// <summary>The source the document was created from.</summary>
    Source,

    /// <summary>Another representation of the whole document, such as the XML form of an invoice.</summary>
    Alternative,

    /// <summary>Additional material that supplements the document.</summary>
    Supplement,

    /// <summary>The relationship is not known or fits no other value.</summary>
    Unspecified,
}
