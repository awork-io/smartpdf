using System.Diagnostics.CodeAnalysis;

namespace SmartPdf.Core.Model;

/// <summary>
/// Blocks on top of each other. <paramref name="Primary"/> gives the size and the place in the flow; the layers are
/// drawn behind and in front of it. Carries no structure tag, and is never split across pages.
/// </summary>
/// <param name="Primary">The block that the others are layered around.</param>
[SuppressMessage("Naming", "CA1711", Justification = "It is a stack of layers, not a collection.")]
public sealed record LayerStack(BlockNode Primary) : BlockNode
{
    /// <summary>Layers behind <see cref="Primary"/>, the first one at the back.</summary>
    public NodeList<BlockNode> Background { get; init => field = value ?? []; } = [];

    /// <summary>Layers in front of <see cref="Primary"/>, the last one on top.</summary>
    public NodeList<BlockNode> Foreground { get; init => field = value ?? []; } = [];
}
