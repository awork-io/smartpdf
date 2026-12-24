using SmartPdf.Core.Text;

namespace SmartPdf.Core.Content;

/// <summary>
/// One visible thing a content stream paints.
/// </summary>
/// <param name="Run">The glyph run for text, <c>null</c> for graphics.</param>
/// <param name="IsMarked">Whether it is inside a tagged sequence or an artifact.</param>
internal sealed record PaintedContent(GlyphRun? Run, bool IsMarked);
