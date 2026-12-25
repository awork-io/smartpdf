using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Svg.Parsing;

/// <summary>
/// Collects the diagnostics of one parse, without repeats (an element can be drawn many times with <c>use</c>).
/// </summary>
internal sealed class SvgDiagnosticCollector
{
    internal const string NotXml = "SPDF-SVG-001";
    internal const string NotSvg = "SPDF-SVG-002";
    internal const string InvalidSize = "SPDF-SVG-003";
    internal const string DefaultSize = "SPDF-SVG-004";
    internal const string DroppedElement = "SPDF-SVG-010";
    internal const string DroppedFeature = "SPDF-SVG-011";
    internal const string InvalidValue = "SPDF-SVG-012";
    internal const string InvalidPath = "SPDF-SVG-013";
    internal const string BrokenReference = "SPDF-SVG-014";
    internal const string LimitExceeded = "SPDF-SVG-015";
    internal const string NoTextFont = "SPDF-SVG-016";
    internal const string MissingGlyph = "SPDF-SVG-017";

    private const int Maximum = 200;

    private readonly List<Diagnostic> _diagnostics = [];
    private readonly HashSet<Diagnostic> _seen = [];

    internal NodeList<Diagnostic> ToList() => [.. _diagnostics];

    internal void Warning(string code, string path, string message, string fixHint) =>
        Add(DiagnosticSeverity.Warning, code, path, message, fixHint);

    internal void Error(string code, string path, string message, string fixHint) =>
        Add(DiagnosticSeverity.Error, code, path, message, fixHint);

    private void Add(DiagnosticSeverity severity, string code, string path, string message, string fixHint)
    {
        var diagnostic = new Diagnostic
        {
            Code = code,
            Severity = severity,
            Path = path,
            Message = message,
            FixHint = fixHint,
            RequirementId = "SVG-001/R2",
        };

        // Errors are always kept, so that a failed parse stays visibly failed.
        if ((_diagnostics.Count < Maximum || severity == DiagnosticSeverity.Error) && _seen.Add(diagnostic))
        {
            _diagnostics.Add(diagnostic);
        }
    }
}
