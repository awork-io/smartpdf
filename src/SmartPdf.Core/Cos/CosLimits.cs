namespace SmartPdf.Core.Cos;

/// <summary>
/// Bounds that keep the work for untrusted input finite.
/// </summary>
internal static class CosLimits
{
    /// <summary>Nesting of arrays and dictionaries, depth of the page tree and length of an <c>/Extends</c> chain.</summary>
    internal const int MaxDepth = 64;

    /// <summary>Values in one object, counting every nested item.</summary>
    internal const int MaxValuesPerObject = 1 << 20;

    /// <summary>Cross-reference sections, one per revision of the file.</summary>
    internal const int MaxCrossReferenceSections = 256;

    /// <summary>Cross-reference entries of all sections, and content streams of all pages.</summary>
    internal const int MaxEntries = 1 << 21;

    /// <summary>Objects that may be loading at once, for example through indirect <c>/Length</c> values.</summary>
    internal const int MaxLoadDepth = 16;

    /// <summary>References followed from one indirect object to the next.</summary>
    internal const int MaxReferenceChain = 32;

    /// <summary>Filters applied to one stream.</summary>
    internal const int MaxFilters = 8;

    /// <summary>Decompressed size of one stream.</summary>
    internal const int MaxDecodedStreamLength = 64 << 20;

    /// <summary>Decompressed size of all cross-reference and object streams of a document.</summary>
    internal const int MaxDecodedDocumentLength = 256 << 20;

    // What one operation on existing PDFs may write: pages that share large objects multiply when copied apart.
    internal const int MaxOutputLength = 1 << 30;
}
