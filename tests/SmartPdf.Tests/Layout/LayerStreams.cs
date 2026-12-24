using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;

namespace SmartPdf.Tests.Layout;

/// <summary>Reads page content streams back.</summary>
internal static class LayerStreams
{
    internal static string Page(RenderResult result, int page)
    {
        var revision = new CosRevision(result.Pdf, 0, 0, [], []);
        var contents = PdfObjects.Reference(PdfStructure.Pages(result)[page].Body, "Contents");
        return CosText.Latin1(PdfObjects.Stream(revision, contents));
    }
}
