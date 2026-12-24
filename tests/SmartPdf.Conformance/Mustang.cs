using System.Xml.Linq;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Runs the Mustangproject validator on a CII XML file or a hybrid PDF.</summary>
internal static class Mustang
{
    /// <summary>
    /// Validates the bytes. A PDF gets PDF/A, XMP, XSD and Schematron checks; XML gets XSD and Schematron checks.
    /// </summary>
    /// <returns>The overall status and every error the report lists, at any level.</returns>
    internal static (bool Valid, IReadOnlyList<string> Errors, string Report) Validate(ReadOnlyMemory<byte> bytes, string extension)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + extension);
        File.WriteAllBytes(path, bytes.ToArray());
        try
        {
            var (_, output, error) = ValidatorToolchain.Run(
                PdfValidators.Tool("mustang"), "--action", "validate", "--source", path, "--disable-file-logging");

            var start = output.IndexOf("<?xml", StringComparison.Ordinal);
            Assert.True(start >= 0, "Mustang wrote no report: " + output + error);
            var report = XDocument.Parse(output[start..]).Root!;
            var status = (string?)report.Element("summary")?.Attribute("status");
            Assert.True(status is "valid" or "invalid", "Mustang gave no verdict: " + output);

            return (
                status == "valid",
                [.. report.Descendants().Where(static e => e.Name.LocalName is "error" or "exception").Select(static e => e.Value.Trim())],
                output);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
