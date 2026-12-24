using System.Globalization;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Checks that a document which identifies itself as a Factur-X invoice can be one.
/// </summary>
internal static class FacturXPreflight
{
    internal static void Check(DocumentBuilder document, ConformanceProfile profile, List<Diagnostic> diagnostics)
    {
        if (document.FacturX is not { } invoice)
        {
            return;
        }

        void Report(string code, string path, string message, string fixHint) => diagnostics.Add(new Diagnostic
        {
            Code = code,
            Severity = DiagnosticSeverity.Error,
            Path = path,
            Message = message,
            FixHint = fixHint,
            RequirementId = "DOC-003/R4",
        });

        if (!profile.HasFlag(ConformanceProfile.PdfA3b))
        {
            Report("SPDF-FX-001", "/facturX", "A Factur-X invoice is a PDF/A-3b file.", "Add PdfA3b to Conformance.");
        }

        if (invoice.ConformanceLevel is null)
        {
            Report("SPDF-FX-003", "/facturX/conformanceLevel", "The conformance level is unknown.", "Use Minimum, BasicWL, Basic, EN16931, Extended or XRechnung.");
        }

        if (string.IsNullOrWhiteSpace(invoice.Version))
        {
            Report("SPDF-FX-003", "/facturX/version", "The version is missing.", "Use 1.0.");
        }

        if (string.IsNullOrWhiteSpace(invoice.DocumentType))
        {
            Report("SPDF-FX-003", "/facturX/documentType", "The document type is missing.", "Use INVOICE.");
        }

        var found = false;
        for (var i = 0; i < document.Attachments.Count; i++)
        {
            var file = document.Attachments[i];
            if (!string.Equals(file.Name, invoice.DocumentFileName, StringComparison.Ordinal))
            {
                continue;
            }

            found = true;
            var path = string.Create(CultureInfo.InvariantCulture, $"/attachments/{i}");
            if (file.MimeType is not ("text/xml" or "application/xml"))
            {
                Report("SPDF-FX-003", path + "/mimeType", "The invoice attachment is XML.", "Use text/xml.");
            }

            if (file.Relationship is not ("Alternative" or "Data" or "Source"))
            {
                Report("SPDF-FX-003", path + "/relationship", "The relationship does not fit an invoice.", "Use Alternative, Data or Source.");
            }
        }

        if (!found)
        {
            Report(
                "SPDF-FX-002", "/facturX/documentFileName", $"There is no attachment named '{invoice.DocumentFileName}'.",
                "Attach the invoice XML under this name.");
        }
    }
}
