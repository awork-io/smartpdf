using SmartPdf.Core.Layout;

namespace SmartPdf.Svg;

/// <summary>
/// SVG support for hosts that use <c>SmartPdf.Core</c> directly. The <c>SmartPdf</c> package has it already.
/// </summary>
public static class SvgRenderOptionsExtensions
{
    /// <summary>Returns the options with SVG resources allowed as images.</summary>
    /// <param name="options">The options to copy.</param>
    /// <returns>A copy with <see cref="RenderOptions.VectorDecoder"/> set to <see cref="SvgVectorDecoder.Instance"/>.</returns>
    public static RenderOptions WithSvg(this RenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options with { VectorDecoder = SvgVectorDecoder.Instance };
    }
}
