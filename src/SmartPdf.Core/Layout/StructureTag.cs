using SmartPdf.Core.Cos;
using SmartPdf.Core.Document;

namespace SmartPdf.Core.Layout;

/// <summary>The structure element a fragment belongs to.</summary>
/// <param name="Key">Identifies the element, so that a node split across pages stays one element.</param>
/// <param name="NodePath">JSON Pointer to the node, for diagnostics.</param>
/// <param name="Role">The structure type.</param>
internal sealed record StructureTag(string Key, string NodePath, StructureRole Role)
{
    /// <summary>An element between this one and the enclosing fragment's, such as <c>THead</c>.</summary>
    internal StructureTag? Parent { get; init; }

    internal CosDictionary? Attributes { get; init; }

    /// <summary>The element identifier, which header associations refer to.</summary>
    internal string? Id { get; init; }
}
