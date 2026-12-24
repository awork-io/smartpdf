using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Content;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Imaging;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Finds, before writing, what would make a file fail the requested profiles. Paths are JSON Pointers
/// into the document model.
/// </summary>
internal static partial class Preflight
{
    private const ConformanceProfile Archival = ConformanceProfile.PdfA2b | ConformanceProfile.PdfA3b | ConformanceProfile.PdfA4;

    private const ConformanceProfile Accessible = ConformanceProfile.PdfUA1 | ConformanceProfile.PdfUA2;

    internal static IReadOnlyList<Diagnostic> Check(DocumentBuilder document, ConformanceProfile profile)
    {
        var diagnostics = new List<Diagnostic>();

        // Checking against rules that exclude each other would only add noise.
        if (!CanCombine(profile))
        {
            diagnostics.Add(Error(
                "SPDF-CNF-001", "/conformance", $"{ProfileNames.Of(profile)} cannot be combined in one file.",
                "Use at most one PDF/A and one PDF/UA profile. PdfA4 and PdfUA2 (PDF 2.0) do not mix with the older profiles.") with
            {
                RequirementId = "CNF-002/R5",
            });
            return diagnostics;
        }

        var pdfA = profile & Archival;
        var pdfUA = profile & Accessible;

        if (pdfUA != ConformanceProfile.None && string.IsNullOrWhiteSpace(document.Title))
        {
            diagnostics.Add(Error("SPDF-UA-001", "/title", $"{ProfileNames.Of(pdfUA)} requires a document title.", "Set Title to a short name of the document."));
        }

        if (pdfUA != ConformanceProfile.None && string.IsNullOrWhiteSpace(document.Language))
        {
            diagnostics.Add(Error("SPDF-UA-002", "/language", $"{ProfileNames.Of(pdfUA)} requires the document's natural language.", "Set Language to a BCP 47 tag such as en-US."));
        }

        else if (pdfUA != ConformanceProfile.None && !LanguageTag().IsMatch(document.Language!))
        {
            diagnostics.Add(Error("SPDF-UA-006", "/language", $"'{document.Language}' is not a language tag.", "Use a BCP 47 tag such as en-US."));
        }

        if (document.Encryption is not null)
        {
            CheckEncryption(pdfA, pdfUA, diagnostics);
        }

        if (pdfUA != ConformanceProfile.None)
        {
            var headingLevel = 0;
            CheckElements(document.Structure, "/structure", pdfUA, ref headingLevel, diagnostics);
        }

        CheckPages(document, pdfA, pdfUA, diagnostics);
        AttachmentPreflight.Check(document.Attachments, profile, diagnostics);
        FormPreflight.Check(document, pdfUA, diagnostics);
        FacturXPreflight.Check(document, profile, diagnostics);

        return diagnostics;
    }

    // Encrypted files are PDF 2.0, and PDF/UA-1 files must be PDF 1.7.
    private static void CheckEncryption(ConformanceProfile pdfA, ConformanceProfile pdfUA, List<Diagnostic> diagnostics)
    {
        if (pdfA != ConformanceProfile.None)
        {
            diagnostics.Add(Error(
                "SPDF-A-001", "/encryption", $"{ProfileNames.Of(pdfA)} forbids encryption.", "Remove encryption or the PDF/A profile."));
        }

        if (pdfUA == ConformanceProfile.PdfUA1)
        {
            diagnostics.Add(Error(
                "SPDF-SEC-001", "/encryption", $"An encrypted file is PDF 2.0, which {ProfileNames.Of(pdfUA)} does not allow.",
                "Use PdfUA2 instead, or remove encryption."));
        }
    }

    // A file declares one part of each standard, and PDF 2.0 profiles exclude those based on PDF 1.7.
    private static bool CanCombine(ConformanceProfile profile)
    {
        const ConformanceProfile Pdf17 = ConformanceProfile.PdfA2b | ConformanceProfile.PdfA3b | ConformanceProfile.PdfUA1;
        const ConformanceProfile Pdf20 = ConformanceProfile.PdfA4 | ConformanceProfile.PdfUA2;

        return BitOperations.PopCount((uint)(profile & Archival)) <= 1
            && BitOperations.PopCount((uint)(profile & Accessible)) <= 1
            && ((profile & Pdf17) == ConformanceProfile.None || (profile & Pdf20) == ConformanceProfile.None);
    }

    // Elements are visited in reading order, so headingLevel is the level of the previous heading.
    private static void CheckElements(
        StructureElement element,
        string path,
        ConformanceProfile pdfUA,
        ref int headingLevel,
        List<Diagnostic> diagnostics)
    {
        if (pdfUA == ConformanceProfile.PdfUA2)
        {
            CheckPrivateUse(element.AlternateText, path, diagnostics);
            foreach (var annotation in element.Kids.OfType<AnnotationReference>())
            {
                var description = element.Document.Pages[annotation.PageIndex].Annotations[annotation.Index] switch
                {
                    LinkAnnotation link => link.Contents,
                    FormWidget widget => widget.Tooltip,
                    _ => null,
                };
                CheckPrivateUse(description, path, diagnostics);
            }
        }

        if (element.Role == StructureRole.Figure && string.IsNullOrWhiteSpace(element.AlternateText))
        {
            diagnostics.Add(Error(
                "SPDF-UA-004", path, "A figure has no alternative text.", "Describe the figure, or mark its content as an artifact if it is decorative."));
        }

        // PDF/UA-2 has no rule about skipped levels.
        if (pdfUA == ConformanceProfile.PdfUA1 && element.Role is >= StructureRole.H1 and <= StructureRole.H6)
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
            CheckElements(child, string.Create(CultureInfo.InvariantCulture, $"{path}/{index++}"), pdfUA, ref headingLevel, diagnostics);
        }
    }

    private static void CheckPages(DocumentBuilder document, ConformanceProfile pdfA, ConformanceProfile pdfUA, List<Diagnostic> diagnostics)
    {
        var refused = new HashSet<TrueTypeFont>();
        var images = new HashSet<RasterImage>();
        foreach (var page in document.Pages)
        {
            for (var i = 0; i < page.Painted.Count; i++)
            {
                var content = page.Painted[i];
                var path = string.Create(CultureInfo.InvariantCulture, $"/pages/{page.Index}/content/{i}");

                if (pdfUA != ConformanceProfile.None && !content.IsMarked)
                {
                    diagnostics.Add(Error(
                        "SPDF-UA-003", path, "Content is neither tagged nor marked as an artifact.", "Paint it inside a structure element or an artifact."));
                }

                if (content.Image is { } image && images.Add(image))
                {
                    CheckImage(image, path, pdfA, diagnostics);
                }

                if (content.Run is { } run)
                {
                    CheckLicense(run.Font, path, refused, diagnostics);
                    if ((pdfA | pdfUA) != ConformanceProfile.None)
                    {
                        CheckText(run, path, pdfUA, diagnostics);
                    }
                }
            }

            // The text of a field's appearance, which is not part of the page's content.
            foreach (var widget in page.Annotations.OfType<FormWidget>())
            {
                // An empty field embeds its font too, for what a reader types.
                if (widget is VariableTextWidget field)
                {
                    CheckLicense(field.Font, widget.Path, refused, diagnostics);
                }

                foreach (var content in widget.Appearance!.Normal.Painted)
                {
                    if (content.Run is { } run)
                    {
                        CheckLicense(run.Font, widget.Path, refused, diagnostics);
                        if ((pdfA | pdfUA) != ConformanceProfile.None)
                        {
                            CheckText(run, widget.Path, pdfUA, diagnostics);
                        }
                    }
                }
            }
        }
    }

    // Reported once per image, at its first use.
    private static void CheckImage(RasterImage image, string path, ConformanceProfile pdfA, List<Diagnostic> diagnostics)
    {
        if (pdfA != ConformanceProfile.None && image.ColorSpace == ImageColorSpace.Cmyk && image.IccProfile.IsEmpty)
        {
            diagnostics.Add(Error(
                "SPDF-IMG-001", path, $"{ProfileNames.Of(pdfA)} does not allow a CMYK image without an ICC profile.", "Use an image with an embedded CMYK profile, or an RGB image.") with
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

    private static void CheckText(GlyphRun run, string path, ConformanceProfile pdfUA, List<Diagnostic> diagnostics)
    {
        // /ToUnicode must not contain these (ISO 14289-1 §7.21.7, ISO 14289-2 §8.4.5.8).
        var unmappable = run.Text.AsSpan().IndexOfAny('\0', '\uFEFF', '\uFFFE');
        if (pdfUA != ConformanceProfile.None && unmappable >= 0)
        {
            var codePoint = CodePoint(new Rune(run.Text[unmappable]));
            diagnostics.Add(Error("SPDF-UA-007", path, $"Text contains {codePoint}, which {ProfileNames.Of(pdfUA)} does not allow.", "Remove the character."));
        }

        if (pdfUA == ConformanceProfile.PdfUA2)
        {
            CheckPrivateUse(run.Text, path, diagnostics);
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

    // Holds for every file, with or without a profile. Reported once per font, at its first use.
    private static void CheckLicense(TrueTypeFont font, string path, HashSet<TrueTypeFont> refused, List<Diagnostic> diagnostics)
    {
        if (font.CanEmbedSubset || !refused.Add(font))
        {
            return;
        }

        var reason = font switch
        {
            { IsRestrictedLicense: true } => "forbids embedding",
            { ForbidsSubsetting: true } => "forbids subsetting, and SmartPdf only embeds subsets",
            _ => "only allows embedding bitmaps, and SmartPdf embeds outlines",
        };
        diagnostics.Add(Error(
            "SPDF-FNT-002", path, $"The licence of font '{font.PostScriptName}' {reason}.", "Use a font whose licence allows embedding a subset."));
    }

    // Characters without a public meaning cannot be read aloud (ISO 14289-2 §8.4.3).
    internal static void CheckPrivateUse(string? text, string path, List<Diagnostic> diagnostics)
    {
        foreach (var rune in (text ?? string.Empty).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.PrivateUse)
            {
                diagnostics.Add(Error(
                    "SPDF-UA-008", path, $"Text contains the private use character {CodePoint(rune)}, which PDF/UA-2 does not allow.",
                    "Use a standard character, or an image with alternative text.") with
                {
                    RequirementId = "CNF-002/R5",
                });
                return;
            }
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
