using System.Globalization;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Checks the form fields. Paths are JSON Pointers into the field's node.
/// </summary>
internal static class FormPreflight
{
    internal static void Check(DocumentBuilder document, ConformanceProfile pdfUA, List<Diagnostic> diagnostics)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var widget in document.Pages.SelectMany(static page => page.Annotations).OfType<FormWidget>())
        {
            void Report(string code, string property, string message, string fixHint, string requirement = "DOC-003/R1") =>
                diagnostics.Add(new Diagnostic
                {
                    Code = code,
                    Severity = DiagnosticSeverity.Error,
                    Path = widget.Path + property,
                    Message = message,
                    FixHint = fixHint,
                    RequirementId = requirement,
                });

            // A period separates the parts of a full field name (ISO 32000-1 §12.7.3.2).
            if (string.IsNullOrWhiteSpace(widget.Name) || widget.Name.Any(static c => c == '.' || char.IsControl(c)))
            {
                Report("SPDF-FRM-001", "/name", "The field needs a name without periods or control characters.", "Use a name such as customer-name.");
            }
            else if (!names.Add(widget.Name))
            {
                Report("SPDF-FRM-001", "/name", $"The field name '{widget.Name}' is used twice.", "Give every field its own name.");
            }

            switch (widget)
            {
                case TextWidget { MaxLength: < 1 }:
                    Report("SPDF-FRM-002", "/maxLength", "A maximum length is at least 1.", "Raise MaxLength or remove it.");
                    break;
                case TextWidget { Value: { } value } text:
                    var length = value.EnumerateRunes().Count();
                    if (length > text.MaxLength)
                    {
                        Report(
                            "SPDF-FRM-002", "/value",
                            string.Create(CultureInfo.InvariantCulture, $"The value has {length} characters, more than MaxLength {text.MaxLength}."),
                            "Shorten the value or raise MaxLength.");
                    }
                    else if (!text.Multiline && value.Contains('\r', StringComparison.Ordinal))
                    {
                        Report("SPDF-FRM-002", "/value", "A single-line field cannot hold line breaks.", "Set Multiline or remove the line breaks.");
                    }

                    break;
                case ChoiceWidget choice:
                    CheckOptions(choice, Report);
                    break;
            }

            if (pdfUA != ConformanceProfile.None && string.IsNullOrWhiteSpace(widget.Tooltip))
            {
                Report("SPDF-FRM-004", "/label", $"{ProfileNames.Of(pdfUA)} requires a label for every field.", "Set Label.", "DOC-003/R2");
            }

            if (pdfUA == ConformanceProfile.PdfUA2)
            {
                CheckPrivateUse(widget, diagnostics);
            }
        }
    }

    private static void CheckOptions(ChoiceWidget choice, Action<string, string, string, string, string> report)
    {
        void Report(string property, string message, string fixHint) => report("SPDF-FRM-003", property, message, fixHint, "DOC-003/R1");

        if (choice.Options.Count == 0)
        {
            Report("/options", "A dropdown needs options.", "Add at least one option.");
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < choice.Options.Count; i++)
        {
            var option = choice.Options[i];
            if (string.IsNullOrWhiteSpace(option) || !seen.Add(option))
            {
                Report(
                    string.Create(CultureInfo.InvariantCulture, $"/options/{i}"), "The option is empty or used twice.",
                    "Give every option its own text.");
            }
        }

        if (choice.Selected is { } selected && !choice.Options.Contains(selected, StringComparer.Ordinal))
        {
            Report("/selected", $"'{selected}' is not one of the options.", "Select one of the options or remove Selected.");
        }
    }

    private static void CheckPrivateUse(FormWidget widget, List<Diagnostic> diagnostics)
    {
        Preflight.CheckPrivateUse(widget.Name, widget.Path + "/name", diagnostics);
        if (widget is TextWidget text)
        {
            Preflight.CheckPrivateUse(text.Value, widget.Path + "/value", diagnostics);
        }
        else if (widget is ChoiceWidget choice)
        {
            foreach (var option in choice.Options)
            {
                Preflight.CheckPrivateUse(option, widget.Path + "/options", diagnostics);
            }
        }
    }
}
