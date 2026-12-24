using SmartPdf.Core.Model;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Layout;

/// <summary>Glyphs with one style. <paramref name="X"/> and <paramref name="Baseline"/> are relative until placed.</summary>
/// <param name="X">Left end of the baseline.</param>
/// <param name="Baseline">Distance of the baseline from the top.</param>
/// <param name="Run">The shaped glyphs.</param>
/// <param name="FontSize">Font size in points.</param>
/// <param name="Color">Text color.</param>
/// <param name="Source">The inline node the text came from.</param>
internal sealed record SpanFragment(double X, double Baseline, GlyphRun Run, double FontSize, Color Color, InlineSpan Source);
