namespace SmartPdf.Core.Model;

/// <summary>
/// A styled container. Carries no structure tag.
/// </summary>
/// <param name="Children">The child blocks.</param>
public sealed record Box(NodeList<BlockNode> Children) : BlockNode
{
    /// <summary>Padding, margin, background, border and size.</summary>
    public BoxStyle? Style { get; init; }
}
