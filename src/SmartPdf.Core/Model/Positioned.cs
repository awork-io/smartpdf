using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A block at exact coordinates in its frame: the page in <see cref="Section.Background"/> and
/// <see cref="Section.Foreground"/>, or the <see cref="LayerStack"/> whose layer holds it. It takes no space in the
/// flow. Outside a frame it is reported and placed like its child.
/// </summary>
/// <param name="Child">The block to place.</param>
public sealed record Positioned(BlockNode Child) : BlockNode
{
    /// <summary>The corner or centre of the frame that the offsets start from.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Anchor Anchor { get; init; }

    /// <summary>
    /// Distance from the anchored side edge into the frame; with <see cref="Model.Anchor.Center"/>, to the right.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Length X { get; init; }

    /// <summary>
    /// Distance from the anchored top or bottom edge into the frame; with <see cref="Model.Anchor.Center"/>, down.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Length Y { get; init; }

    /// <summary>Width of the block; as wide as its content if not set.</summary>
    public Length? Width { get; init; }

    /// <summary>Height of the block; as high as its content if not set. A box child fills it.</summary>
    public Length? Height { get; init; }

    /// <summary>Degrees the block is turned clockwise around its centre.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double Rotation { get; init; }
}
