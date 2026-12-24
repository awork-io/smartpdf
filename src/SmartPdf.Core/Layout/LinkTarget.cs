namespace SmartPdf.Core.Layout;

/// <summary>Where a text leads to.</summary>
/// <param name="Path">JSON Pointer to the link node.</param>
/// <param name="Uri">The target outside the document, in printable ASCII.</param>
/// <param name="Contents">Description for screen readers.</param>
internal sealed record LinkTarget(string Path, string? Uri, string Contents)
{
    /// <summary>The block in the document the text leads to, if there is no <see cref="Uri"/>.</summary>
    internal string? TargetId { get; init; }
}
