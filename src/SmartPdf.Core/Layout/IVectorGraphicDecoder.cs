using System.Diagnostics.CodeAnalysis;
using SmartPdf.Core.Content;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>
/// Reads image resources that are neither JPEG nor PNG as vector graphics. <c>SmartPdf.Svg</c> implements it for SVG.
/// </summary>
public interface IVectorGraphicDecoder
{
    /// <summary>Reads one resource. It does not throw for bad data.</summary>
    /// <param name="data">The bytes of the resource.</param>
    /// <param name="graphic">The graphic, when the result is <see langword="true"/>.</param>
    /// <param name="diagnostics">
    /// What could not be read or was dropped, with paths inside the graphic. Empty when the data is not in the format
    /// of this decoder.
    /// </param>
    /// <returns>Whether the graphic can be used.</returns>
    bool TryDecode(ReadOnlySpan<byte> data, [NotNullWhen(true)] out IVectorGraphic? graphic, out NodeList<Diagnostic> diagnostics);

    /// <summary>
    /// Reads a graphic during a render. Override it to use the host settings, such as the default fonts for text; by
    /// default they are not used.
    /// </summary>
    /// <param name="data">The bytes of the resource.</param>
    /// <param name="options">The settings of the render.</param>
    /// <param name="graphic">The graphic, when the result is <see langword="true"/>.</param>
    /// <param name="diagnostics">Problems in the data; the layout adds the path of the image to each.</param>
    /// <returns><see langword="false"/> when the graphic cannot be used.</returns>
    bool TryDecode(
        ReadOnlySpan<byte> data,
        RenderOptions options,
        [NotNullWhen(true)] out IVectorGraphic? graphic,
        out NodeList<Diagnostic> diagnostics) => TryDecode(data, out graphic, out diagnostics);
}
