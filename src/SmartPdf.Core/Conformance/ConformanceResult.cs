using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// The outcome of rendering with profiles.
/// </summary>
/// <param name="Pdf">The file, or <c>null</c> when an error would have made it non-conforming.</param>
/// <param name="Diagnostics">What preflight found.</param>
internal sealed record ConformanceResult(CosRevision? Pdf, IReadOnlyList<Diagnostic> Diagnostics);
