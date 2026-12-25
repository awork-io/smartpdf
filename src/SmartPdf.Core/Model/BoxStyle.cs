using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// Box properties. They never inherit; <see langword="null"/> means not set.
/// </summary>
public sealed record BoxStyle
{
    /// <summary>Space between the border and the content.</summary>
    public Edges? Padding { get; init; }

    /// <summary>Space outside the border.</summary>
    public Edges? Margin { get; init; }

    /// <summary>Background fill color.</summary>
    public Color? Background { get; init; }

    /// <summary>Border around the box.</summary>
    public Border? Border { get; init; }

    /// <summary>Radius of rounded corners.</summary>
    public Length? CornerRadius { get; init; }

    /// <summary>Fixed width.</summary>
    public Length? Width { get; init; }

    /// <summary>Fixed height.</summary>
    public Length? Height { get; init; }

    /// <summary>
    /// Whether the children are painted only inside the border, following the rounded corners of
    /// <see cref="CornerRadius"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Clip { get; init; }
}
