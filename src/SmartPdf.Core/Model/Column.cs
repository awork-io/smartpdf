using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// Children stacked vertically. Carries no structure tag.
/// </summary>
/// <param name="Children">The child blocks.</param>
public sealed record Column(NodeList<BlockNode> Children) : BlockNode
{
    /// <summary>Space between children.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Length Gap { get; init; }
}
