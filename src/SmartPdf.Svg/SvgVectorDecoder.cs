using System.Diagnostics.CodeAnalysis;
using System.Text;
using SmartPdf.Core.Content;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Svg.Writing;

namespace SmartPdf.Svg;

/// <summary>Lets the layout engine use SVG resources as images. It accepts UTF-8 and, with a byte order mark, UTF-16.</summary>
public sealed class SvgVectorDecoder : IVectorGraphicDecoder
{
    private SvgVectorDecoder()
    {
    }

    /// <summary>Gets the decoder. It has no state.</summary>
    public static SvgVectorDecoder Instance { get; } = new();

    /// <summary>Reads SVG markup. It does not throw for bad markup. Without render options, <c>text</c> has no font.</summary>
    /// <param name="data">The bytes of the resource.</param>
    /// <param name="graphic">The graphic, when the result is <see langword="true"/>.</param>
    /// <param name="diagnostics">
    /// The diagnostics of <see cref="SvgDocument.TryParse"/> and of the text; empty when the data does not start like XML.
    /// </param>
    /// <returns><see langword="false"/> when the data is not SVG or has an error.</returns>
    public bool TryDecode(ReadOnlySpan<byte> data, [NotNullWhen(true)] out IVectorGraphic? graphic, out NodeList<Diagnostic> diagnostics) =>
        TryDecode(data, new RenderOptions(), out graphic, out diagnostics);

    /// <summary>Reads SVG markup whose <c>text</c> is painted in the default fonts of the render options.</summary>
    /// <param name="data">The bytes of the resource.</param>
    /// <param name="options">The host settings: fonts and text shaper.</param>
    /// <param name="graphic">The graphic, when the result is <see langword="true"/>.</param>
    /// <param name="diagnostics">
    /// The diagnostics of <see cref="SvgDocument.TryParse"/> and of the text; empty when the data does not start like XML.
    /// </param>
    /// <returns><see langword="false"/> when the data is not SVG or has an error.</returns>
    public bool TryDecode(
        ReadOnlySpan<byte> data,
        RenderOptions options,
        [NotNullWhen(true)] out IVectorGraphic? graphic,
        out NodeList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(options);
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
            var text = SvgTextLayout.Create(svg.Commands, new SvgWriteOptions
            {
                Font = options.DefaultFont,
                BoldFont = options.DefaultBoldFont,
                ItalicFont = options.DefaultItalicFont,
                TextShaper = options.TextShaper,
            });
            diagnostics = [.. diagnostics, .. text.Diagnostics];
            graphic = new SvgVectorGraphic(svg, text);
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
