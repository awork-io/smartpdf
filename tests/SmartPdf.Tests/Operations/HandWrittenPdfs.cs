using System.Text;
using SmartPdf.Tests.Cos;

namespace SmartPdf.Tests.Operations;

/// <summary>Inputs with structures SmartPdf does not write.</summary>
internal static class HandWrittenPdfs
{
    /// <summary>Two pages that take their boxes, rotation and resources from the page tree.</summary>
    internal static byte[] InheritedAttributes()
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R] /Count 2 /MediaBox [0 0 300 400] /CropBox [10 20 290 380] /Rotate 90 /Resources 7 0 R >>");
        pdf.Add(3, "<< /Type /Pages /Parent 2 0 R /Kids [4 0 R 5 0 R] /Count 2 >>");
        pdf.Add(4, "<< /Type /Page /Parent 3 0 R /Contents 6 0 R >>");
        pdf.Add(5, "<< /Type /Page /Parent 3 0 R /Rotate 0 /Contents [6 0 R] >>");
        pdf.AddStream(6, string.Empty, "10 10 m 50 50 l S"u8);
        pdf.Add(7, "<< /ExtGState << /G0 << /ca 0.5 >> >> >>");
        pdf.FinishTable();
        return pdf.ToArray();
    }

    /// <summary>
    /// Three pages with named destinations of both kinds, a link to page 3 and one to page 1, and bookmarks: an open
    /// item with a child, and a closed one.
    /// </summary>
    internal static byte[] NamedDestinations()
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R /Dests << /old [4 0 R /Fit] >> /Names << /Dests 20 0 R >> /Outlines 10 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R] /Count 3 /MediaBox [0 0 200 200] >>");
        pdf.Add(3, "<< /Type /Page /Parent 2 0 R /Annots [6 0 R 7 0 R] >>");
        pdf.Add(4, "<< /Type /Page /Parent 2 0 R >>");
        pdf.Add(5, "<< /Type /Page /Parent 2 0 R >>");
        pdf.Add(6, "<< /Type /Annot /Subtype /Link /Rect [0 0 10 10] /Dest (third) >>");
        pdf.Add(7, "<< /Type /Annot /Subtype /Link /Rect [0 20 10 30] /A << /S /GoTo /D /old >> >>");
        pdf.Add(10, "<< /Type /Outlines /First 11 0 R /Last 13 0 R /Count 3 >>");
        pdf.Add(11, "<< /Title (One) /Parent 10 0 R /Next 13 0 R /First 12 0 R /Last 12 0 R /Count 1 /Dest [3 0 R /Fit] >>");
        pdf.Add(12, "<< /Title (Two) /Parent 11 0 R /Dest /old >>");
        pdf.Add(13, "<< /Title (Three) /Parent 10 0 R /Prev 11 0 R /First 14 0 R /Last 14 0 R /Count -1 /A << /S /GoTo /D (third) >> >>");
        pdf.Add(14, "<< /Title (Web) /Parent 13 0 R /A << /S /URI /URI (https://example.com/) >> >>");
        pdf.Add(20, "<< /Kids [21 0 R] >>");
        pdf.Add(21, "<< /Names [(third) << /D [5 0 R /XYZ 0 200 null] >>] /Limits [(third) (third)] >>");
        pdf.FinishTable();
        return pdf.ToArray();
    }

    /// <summary>A page whose resources start a chain of <paramref name="length"/> objects.</summary>
    internal static byte[] ReferenceChain(int length)
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        pdf.Add(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /Properties << /P 10 0 R >> >> >>");
        for (var i = 0; i < length; i++)
        {
            pdf.Add(10 + i, i + 1 < length ? $"<< /Next {11 + i} 0 R >>" : "<< /Last true >>");
        }

        pdf.FinishTable();
        return pdf.ToArray();
    }

    /// <summary>One page of the given size with the given content.</summary>
    internal static byte[] Page(string content, string entries = "/MediaBox [0 0 200 300]")
    {
        var pdf = new TestPdf();
        pdf.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
        pdf.Add(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        pdf.Add(3, $"<< /Type /Page /Parent 2 0 R {entries} /Contents 4 0 R >>");
        pdf.AddStream(4, string.Empty, Encoding.Latin1.GetBytes(content));
        pdf.FinishTable();
        return pdf.ToArray();
    }
}
