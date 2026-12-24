using SmartPdf.Core.Imaging;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Content;

/// <summary>
/// One visible thing a content stream paints.
/// </summary>
/// <param name="Run">The glyph run for text, <c>null</c> for graphics and images.</param>
/// <param name="IsMarked">Whether it is inside a tagged sequence or an artifact.</param>
/// <param name="Image">The image, <c>null</c> for text and graphics.</param>
internal sealed record PaintedContent(GlyphRun? Run, bool IsMarked, RasterImage? Image = null);
