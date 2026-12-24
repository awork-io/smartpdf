using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Layout;

/// <summary>Collects diagnostics in order. Headers and footers are measured per page, so repeats are dropped.</summary>
internal sealed class DiagnosticBag
{
    private readonly List<Diagnostic> _items = [];
    private readonly HashSet<Diagnostic> _seen = [];

    internal IReadOnlyList<Diagnostic> Items => _items;

    internal void Add(Diagnostic diagnostic)
    {
        if (_seen.Add(diagnostic))
        {
            _items.Add(diagnostic);
        }
    }

    internal void AddRange(IEnumerable<Diagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            Add(diagnostic);
        }
    }

    internal void Error(string code, string path, string message, string fixHint, string requirement = "LAY-001/R4") =>
        Add(Create(code, DiagnosticSeverity.Error, path, message, fixHint) with { RequirementId = requirement });

    internal void Warning(string code, string path, string message, string fixHint) =>
        Add(Create(code, DiagnosticSeverity.Warning, path, message, fixHint));

    private static Diagnostic Create(string code, DiagnosticSeverity severity, string path, string message, string fixHint) => new()
    {
        Code = code,
        Severity = severity,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = "LAY-001/R4",
    };
}
