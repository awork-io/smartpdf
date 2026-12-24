namespace SmartPdf.Core.Model;

/// <summary>
/// An image from the document resources.
/// </summary>
/// <param name="ResourceName">Logical name of the image in <see cref="PdfDocument.Resources"/>.</param>
public sealed record Image(string ResourceName) : BlockNode
{
    /// <summary>Alternative text, or <see cref="AltText.Decorative"/>.</summary>
    public required AltText Alt { get; init; }

    /// <summary>Displayed width.</summary>
    public Length? Width { get; init; }

    /// <summary>Displayed height.</summary>
    public Length? Height { get; init; }
}
