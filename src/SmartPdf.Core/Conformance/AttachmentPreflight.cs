using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Checks the files to embed. Paths are JSON Pointers into <c>/attachments</c>.
/// </summary>
internal static partial class AttachmentPreflight
{
    private static readonly HashSet<string> Relationships = new(["Data", "Source", "Alternative", "Supplement", "Unspecified"], StringComparer.Ordinal);

    internal static void Check(IReadOnlyList<EmbeddedFile> files, ConformanceProfile profile, List<Diagnostic> diagnostics)
    {
        // PDF/A-2b and PDF/A-4 only allow PDF/A files as attachments, and whether a file is one cannot be verified here.
        var forbidding = profile & (ConformanceProfile.PdfA2b | ConformanceProfile.PdfA4);
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var path = string.Create(CultureInfo.InvariantCulture, $"/attachments/{i}");
            void Report(string code, string property, string message, string fixHint) =>
                diagnostics.Add(Error(code, path + property, message, fixHint));

            if (forbidding != ConformanceProfile.None)
            {
                Report(
                    "SPDF-ATT-004", string.Empty, $"{ProfileNames.Of(forbidding)} only allows PDF/A files as attachments, which cannot be verified.",
                    "Use PdfA3b for documents with attachments, or remove them.");
            }

            if (string.IsNullOrWhiteSpace(file.Name) || file.Name.Any(static c => c is '/' or '\\' || char.IsControl(c)))
            {
                Report("SPDF-ATT-001", "/name", "The attachment needs a file name without path separators or control characters.", "Use a name such as factur-x.xml.");
            }
            else if (!names.Add(file.Name))
            {
                Report("SPDF-ATT-001", "/name", $"The attachment name '{file.Name}' is used twice.", "Give every attachment its own name.");
            }

            if (!MimeType().IsMatch(file.MimeType ?? string.Empty))
            {
                Report("SPDF-ATT-002", "/mimeType", $"'{file.MimeType}' is not a MIME type.", "Use type/subtype, such as text/xml or application/octet-stream.");
            }

            if (!Relationships.Contains(file.Relationship))
            {
                Report("SPDF-ATT-006", "/relationship", "The relationship is unknown.", "Use Data, Source, Alternative, Supplement or Unspecified.");
            }

            if (file.Data is null)
            {
                Report("SPDF-ATT-003", "/resourceName", file.DataError ?? "The attachment has no content.", "Add the file to Resources, or provide it through the resource resolver.");
            }

            if (profile.HasFlag(ConformanceProfile.PdfUA2))
            {
                if (string.IsNullOrWhiteSpace(file.Description))
                {
                    Report("SPDF-ATT-005", "/description", "PDF/UA-2 requires a description of every attachment.", "Set Description to what the file contains.");
                }

                Preflight.CheckPrivateUse(file.Name, path + "/name", diagnostics);
                Preflight.CheckPrivateUse(file.Description, path + "/description", diagnostics);
            }
        }
    }

    private static Diagnostic Error(string code, string path, string message, string fixHint) => new()
    {
        Code = code,
        Severity = DiagnosticSeverity.Error,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = "CNF-002/R5",
    };

    // The form PDF/A accepts for /Subtype of an embedded file.
    [GeneratedRegex(@"^[A-Za-z0-9_+.-]+/[A-Za-z0-9_+.-]+\z")]
    private static partial Regex MimeType();
}
