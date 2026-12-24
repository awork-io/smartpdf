using System.Xml.Linq;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Runs veraPDF with one flavour and returns its failed rules.</summary>
internal static class VeraPdf
{
    /// <returns>Failed rules as <c>clause/testNumber</c>; empty means the document is compliant.</returns>
    internal static IReadOnlyList<string> Failures(CosRevision revision, string flavour)
    {
        IReadOnlyList<string> failures = [];
        PdfValidators.WithFile(revision, path =>
        {
            var (_, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("verapdf"), "--flavour", flavour, "--format", "mrr", path);

            var report = XDocument.Parse(output).Descendants("validationReport").SingleOrDefault();
            Assert.True(report is not null, "veraPDF did not validate the file: " + output + error);
            var details = report.Element("details")!;
            Assert.True((int)details.Attribute("passedRules")! > 0, "veraPDF checked no rules: " + output);
            failures =
            [
                .. details.Elements("rule")
                    .Where(static rule => (string?)rule.Attribute("status") == "failed")
                    .Select(static rule => $"{(string)rule.Attribute("clause")!}/{(string)rule.Attribute("testNumber")!}"),
            ];
            Assert.Equal(failures.Count == 0, (bool)report.Attribute("isCompliant")!);
        });

        return failures;
    }
}
