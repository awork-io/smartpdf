using System.Text.Json;
using SmartPdf.Core.Cos;
using SmartPdf.Tests;
using SmartPdf.Tests.Cos;
using UglyToad.PdfPig;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class CosConformanceTests
{
    [Theory]
    [Spec("COS-001/R2")]
    [Spec("COS-001/R4")]
    [InlineData(PdfVersion.Pdf17)]
    [InlineData(PdfVersion.Pdf20)]
    public void MinimalDocument_ParsesWithPdfPig(PdfVersion version)
    {
        using var document = PdfDocument.Open(SamplePdf.Create(version).Bytes.ToArray(), SamplePdf.Parsing(version));

        Assert.Equal(1, document.NumberOfPages);
        var box = document.GetPage(1).MediaBox.Bounds;
        Assert.Equal(SamplePdf.PageWidth, box.Width, 3);
        Assert.Equal(SamplePdf.PageHeight, box.Height, 3);
        Assert.Equal(3, document.GetPage(1).Operations.Count);
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-001/R2")]
    [Spec("COS-001/R4")]
    public void MinimalDocument_PassesQpdfCheck()
    {
        PdfValidators.AssertQpdfClean(SamplePdf.Create(PdfVersion.Pdf17));
        PdfValidators.AssertQpdfClean(SamplePdf.Create(PdfVersion.Pdf20));
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-001/R3")]
    public void EscapedNamesAndStrings_RoundTripThroughQpdf()
    {
        const string Name = "A B#/%()<>[]{}~";
        var all = Enumerable.Range(0, 256).Select(static i => (byte)i).ToArray();

        var revision = SamplePdf.Create(extendCatalog: (writer, catalog) =>
        {
            var probe = writer.WriteObject(new CosDictionary
            {
                [Name] = new CosName(Name),
                ["Auto"] = new CosString(all),
                ["Literal"] = new CosString(all, CosStringFormat.Literal),
            });
            catalog["Probe"] = probe;
        });

        PdfValidators.AssertQpdfClean(revision);
        PdfValidators.WithFile(revision, path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("qpdf"), "--json=2", "--json-key=qpdf", path);
            Assert.True(exitCode == 0, error);

            using var json = JsonDocument.Parse(output);
            var probe = json.RootElement.GetProperty("qpdf")[1].GetProperty("obj:5 0 R").GetProperty("value");
            var expected = "b:" + Convert.ToHexStringLower(all);
            Assert.Equal("/" + Name, probe.GetProperty("/" + Name).GetString());
            Assert.Equal(expected, probe.GetProperty("/Auto").GetString());
            Assert.Equal(expected, probe.GetProperty("/Literal").GetString());
        });
    }

    [ValidatorFact("qpdf")]
    [Spec("COS-001/R2")]
    [Spec("COS-001/R6")]
    public void IncrementalUpdateAndPatchedPlaceholder_PassQpdfCheck()
    {
        var byteRange = new CosPlaceholder(40);
        var original = SamplePdf.Create();
        var writer = CosWriter.CreateIncrementalUpdate(original);
        writer.WriteObject(new CosDictionary { ["ByteRange"] = byteRange });
        var updated = writer.Finish();
        writer.Patch(byteRange, new CosArray { new CosInteger(0), new CosInteger(updated.Bytes.Length) });

        PdfValidators.AssertQpdfClean(updated);
    }
}
