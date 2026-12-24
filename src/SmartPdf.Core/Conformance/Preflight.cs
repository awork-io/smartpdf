using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Content;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Imaging;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Finds, before writing, what would make a file fail the requested profiles. Paths are JSON Pointers
/// into the document model.
/// </summary>
internal static partial class Preflight
{
    internal static IReadOnlyList<Diagnostic> Check(DocumentBuilder document, ConformanceProfile profile)
    {
        var pdfA = profile.HasFlag(ConformanceProfile.PdfA2b);
        var pdfUA = profile.HasFlag(ConformanceProfile.PdfUA1);
        var diagnostics = new List<Diagnostic>();

        if (pdfUA && string.IsNullOrWhiteSpace(document.Title))
        {
            diagnostics.Add(Error("SPDF-UA-001", "/title", "PDF/UA-1 requires a document title.", "Set Title to a short name of the document."));
        }

        if (pdfUA && string.IsNullOrWhiteSpace(document.Language))
        {
            diagnostics.Add(Error("SPDF-UA-002", "/language", "PDF/UA-1 requires the document's natural language.", "Set Language to a BCP 47 tag such as en-US."));
        }

        else if (pdfUA && !LanguageTag().IsMatch(document.Language!))
        {
            diagnostics.Add(Error("SPDF-UA-006", "/language", $"'{document.Language}' is not a language tag.", "Use a BCP 47 tag such as en-US."));
        }

        if (document.Encrypt)
        {
            diagnostics.Add(pdfA
                ? Error("SPDF-A-001", "/encryption", "PDF/A-2b forbids encryption.", "Remove encryption or the PDF/A profile.")
                : Error("SPDF-SEC-001", "/encryption", "Encryption is not supported yet.", "Remove encryption."));
        }

        if (pdfUA)
        {
            var headingLevel = 0;
            CheckElements(document.Structure, "/structure", ref headingLevel, diagnostics);
        }

        CheckPages(document, pdfA, pdfUA, diagnostics);

        return diagnostics;
    }

    // Elements are visited in reading order, so headingLevel is the level of the previous heading.
    private static void CheckElements(StructureElement element, string path, ref int headingLevel, List<Diagnostic> diagnostics)
    {
        if (element.Role == StructureRole.Figure && string.IsNullOrWhiteSpace(element.AlternateText))
        {
            diagnostics.Add(Error(
                "SPDF-UA-004", path, "A figure has no alternative text.", "Describe the figure, or mark its content as an artifact if it is decorative."));
        }

        if (element.Role is >= StructureRole.H1 and <= StructureRole.H6)
        {
            var level = element.Role - StructureRole.H1 + 1;
            if (level > headingLevel + 1)
            {
                var message = headingLevel == 0 ? $"The first heading is H{level}." : $"Heading H{level} follows H{headingLevel}.";
                diagnostics.Add(Error("SPDF-UA-005", path, message, $"Use H{headingLevel + 1}; PDF/UA-1 does not allow skipped heading levels."));
            }

            headingLevel = level;
        }

        var index = 0;
        foreach (var child in element.Kids.OfType<StructureElement>())
        {
            CheckElements(child, string.Create(CultureInfo.InvariantCulture, $"{path}/{index++}"), ref headingLevel, diagnostics);
        }
    }

    private static void CheckPages(DocumentBuilder document, bool pdfA, bool pdfUA, List<Diagnostic> diagnostics)
    {
        var restricted = new HashSet<TrueTypeFont>();
        var images = new HashSet<RasterImage>();
        foreach (var page in document.Pages)
        {
            for (var i = 0; i < page.Painted.Count; i++)
            {
                var content = page.Painted[i];
                var path = string.Create(CultureInfo.InvariantCulture, $"/pages/{page.Index}/content/{i}");

                if (pdfUA && !content.IsMarked)
                {
                    diagnostics.Add(Error(
                        "SPDF-UA-003", path, "Content is neither tagged nor marked as an artifact.", "Paint it inside a structure element or an artifact."));
                }

                if (content.Image is { } image && images.Add(image))
                {
                    CheckImage(image, path, pdfA, diagnostics);
                }

                if (pdfA || pdfUA)
                {
                    CheckText(content, path, pdfUA, restricted, diagnostics);
                }
            }
        }
    }

    // Reported once per image, at its first use.
    private static void CheckImage(RasterImage image, string path, bool pdfA, List<Diagnostic> diagnostics)
    {
        if (pdfA && image.ColorSpace == ImageColorSpace.Cmyk && image.IccProfile.IsEmpty)
        {
            diagnostics.Add(Error(
                "SPDF-IMG-001", path, "PDF/A-2b does not allow a CMYK image without an ICC profile.", "Use an image with an embedded CMYK profile, or an RGB image.") with
            {
                RequirementId = "IMG-001/R4",
            });
        }

        if (image.HasIgnoredIccProfile)
        {
            diagnostics.Add(new Diagnostic
            {
                Code = "SPDF-IMG-002",
                Severity = DiagnosticSeverity.Warning,
                Path = path,
                Message = "The image's ICC profile is damaged, too new or for another color model, so it was not embedded.",
                FixHint = "Save the image again with a matching version 2 or 4 profile.",
                RequirementId = "IMG-001/R4",
            });
        }
    }

    private static void CheckText(
        PaintedContent content,
        string path,
        bool pdfUA,
        HashSet<TrueTypeFont> restricted,
        List<Diagnostic> diagnostics)
    {
        if (content.Run is not { } run)
        {
            return;
        }

        if (run.Font.IsRestrictedLicense && restricted.Add(run.Font))
        {
            diagnostics.Add(Error(
                "SPDF-FNT-002", path, $"The licence of font '{run.Font.PostScriptName}' forbids embedding.", "Use a font that may be embedded."));
        }

        // /ToUnicode must not contain these (ISO 14289-1 §7.21.7).
        var unmappable = run.Text.AsSpan().IndexOfAny('\0', '\uFEFF', '\uFFFE');
        if (pdfUA && unmappable >= 0)
        {
            var codePoint = CodePoint(new Rune(run.Text[unmappable]));
            diagnostics.Add(Error("SPDF-UA-007", path, $"Text contains {codePoint}, which PDF/UA-1 does not allow.", "Remove the character."));
        }

        var missing = run.Glyphs
            .Where(static glyph => glyph.GlyphId == 0)
            .SelectMany(glyph => run.GetClusterText(glyph.ClusterIndex).EnumerateRunes())
            .Distinct()
            .Select(static rune => CodePoint(rune))
            .ToArray();
        if (missing.Length > 0)
        {
            diagnostics.Add(Error(
                "SPDF-FNT-001", path, $"The font has no glyph for {string.Join(", ", missing)}.", "Use a font that covers these characters, or remove them."));
        }
    }

    private static string CodePoint(Rune rune) => string.Create(CultureInfo.InvariantCulture, $"U+{rune.Value:X4}");

    private static Diagnostic Error(string code, string path, string message, string fixHint) => new()
    {
        Code = code,
        Severity = DiagnosticSeverity.Error,
        Path = path,
        Message = message,
        FixHint = fixHint,
        RequirementId = "CNF-001/R5",
    };

    // The syntax PDF requires for /Lang (RFC 3066).
    [GeneratedRegex(@"^[a-zA-Z]{1,8}(-[a-zA-Z0-9]{1,8})*\z")]
    private static partial Regex LanguageTag();
}
