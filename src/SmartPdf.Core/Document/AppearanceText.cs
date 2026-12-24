using SmartPdf.Core.Content;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Document;

/// <summary>
/// Glyphs of a field's appearance, with their baseline origin relative to the lower left corner of the widget.
/// </summary>
/// <param name="Run">The shaped glyphs.</param>
/// <param name="FontSize">Font size in points.</param>
/// <param name="X">Left end of the baseline.</param>
/// <param name="Y">Height of the baseline.</param>
/// <param name="Color">Text color.</param>
internal sealed record AppearanceText(GlyphRun Run, double FontSize, double X, double Y, ContentColor Color);
