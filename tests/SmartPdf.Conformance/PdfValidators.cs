using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Conformance;

/// <summary>Runs external validators against a finished document.</summary>
internal static class PdfValidators
{
    /// <summary>Writes the document to a temporary file for the duration of <paramref name="action"/>.</summary>
    internal static void WithFile(CosRevision revision, Action<string> action)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".pdf");
        File.WriteAllBytes(path, revision.Bytes.ToArray());
        try
        {
            action(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    internal static string Tool(string name)
    {
        var tool = ValidatorToolchain.FindTool(name);
        Assert.True(tool is not null, $"{name} is required but not on PATH.");
        return tool;
    }

    /// <summary>qpdf exits 3 on warnings (for example damaged xref offsets), so only 0 is clean.</summary>
    internal static void AssertQpdfClean(CosRevision revision) => WithFile(revision, static path =>
    {
        var (exitCode, output, error) = ValidatorToolchain.Run(Tool("qpdf"), "--check", path);

        Assert.True(exitCode == 0, output + error);
        Assert.DoesNotContain("WARNING", output + error, StringComparison.OrdinalIgnoreCase);
    });
}
