using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A bulleted or numbered list.
/// </summary>
/// <param name="Items">The items in order.</param>
public sealed record List(NodeList<ListItem> Items) : BlockNode
{
    /// <summary>Whether the items are numbered.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Ordered { get; init; }

    /// <summary>The number of the first item of an ordered list; one if not set.</summary>
    public int? Start { get; init; }

    /// <summary>Distance from the marker to the content; never less than the widest marker needs.</summary>
    public Length? Indent { get; init; }

    /// <summary>Space between items.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Length Gap { get; init; }

    /// <summary>Text style of the markers and items.</summary>
    public TextStyle? Style { get; init; }
}
