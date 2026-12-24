using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// Children placed side by side. Carries no structure tag.
/// </summary>
/// <param name="Children">The child blocks.</param>
public sealed record Row(NodeList<BlockNode> Children) : BlockNode
{
    /// <summary>Space between children.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Length Gap { get; init; }
}
