using System.Diagnostics.CodeAnalysis;
using System.Text;
using SmartPdf.Core.Content;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg;

/// <summary>Lets the layout engine use SVG resources as images. It accepts UTF-8 and, with a byte order mark, UTF-16.</summary>
public sealed class SvgVectorDecoder : IVectorGraphicDecoder
{
    private SvgVectorDecoder()
    {
    }

    /// <summary>Gets the decoder. It has no state.</summary>
    public static SvgVectorDecoder Instance { get; } = new();

    /// <summary>Reads SVG markup. It does not throw for bad markup.</summary>
    /// <param name="data">The bytes of the resource.</param>
    /// <param name="graphic">The graphic, when the result is <see langword="true"/>.</param>
    /// <param name="diagnostics">
    /// The diagnostics of <see cref="SvgDocument.TryParse"/>; empty when the data does not start like XML.
    /// </param>
    /// <returns><see langword="false"/> when the data is not SVG or has an error.</returns>
    public bool TryDecode(ReadOnlySpan<byte> data, [NotNullWhen(true)] out IVectorGraphic? graphic, out NodeList<Diagnostic> diagnostics)
    {
        graphic = null;
        diagnostics = [];

        // Anything else, such as a damaged raster image, is not reported as broken XML.
        var markup = Text(data);
        if (!markup.AsSpan().TrimStart("\uFEFF \t\r\n").StartsWith('<'))
        {
            return false;
        }

        var usable = SvgDocument.TryParse(markup, out var svg);
        diagnostics = svg.Diagnostics;
        if (usable)
        {
            graphic = new SvgVectorGraphic(svg);
        }

        return usable;
    }

    private static string Text(ReadOnlySpan<byte> data) => data switch
    {
        [0xFF, 0xFE, .. var rest] => Encoding.Unicode.GetString(rest),
        [0xFE, 0xFF, .. var rest] => Encoding.BigEndianUnicode.GetString(rest),
        _ => Encoding.UTF8.GetString(data),
    };
}
