using System.IO.Compression;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Tests.Cos;

namespace SmartPdf.Tests.Content;

/// <summary>Reads objects back from SmartPdf output, which is regular enough for text matching.</summary>
internal static class PdfObjects
{
    internal static string Dictionary(CosRevision revision, int number)
    {
        var body = Body(CosText.Latin1(revision.Bytes), number);
        var stream = body.IndexOf("\nstream\n", StringComparison.Ordinal);
        return stream < 0 ? body : body[..stream];
    }

    internal static byte[] Stream(CosRevision revision, int number)
    {
        using var inflated = new MemoryStream();
        using (var zlib = new ZLibStream(new MemoryStream(RawStream(revision, number)), CompressionMode.Decompress))
        {
            zlib.CopyTo(inflated);
        }

        return inflated.ToArray();
    }

    /// <summary>The stream bytes as stored, before any filter is undone.</summary>
    internal static byte[] RawStream(CosRevision revision, int number)
    {
        var body = Body(CosText.Latin1(revision.Bytes), number);
        var start = body.IndexOf("\nstream\n", StringComparison.Ordinal) + 8;
        return CosText.Bytes(body[start..body.LastIndexOf("\nendstream", StringComparison.Ordinal)]);
    }

    /// <summary>Follows <c>/Key n 0 R</c> or <c>/Key [n 0 R]</c>.</summary>
    internal static int Reference(string dictionary, string key) =>
        int.Parse(Regex.Match(dictionary, $@"/{key} \[?(\d+) 0 R").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

    private static string Body(string pdf, int number)
    {
        var header = $"\n{number} 0 obj\n";
        var start = pdf.IndexOf(header, StringComparison.Ordinal) + header.Length;
        return pdf[start..pdf.IndexOf("\nendobj\n", start, StringComparison.Ordinal)];
    }
}
