using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Cos;
using UglyToad.PdfPig;
using Xunit;
using PdfFile = UglyToad.PdfPig.PdfDocument;

namespace SmartPdf.Tests.Operations;

/// <summary>Inputs for the document operations and ways to read their results back.</summary>
internal static class OperationDocuments
{
    /// <summary>A document with one page per block, rendered with the zero-config facade.</summary>
    internal static RenderResult Render(params BlockNode[] pages)
    {
        var content = pages.SelectMany(static (block, i) => i == 0 ? new[] { block } : [new PageBreak(), block]);
        return Rendered(new Section { Content = [.. content] });
    }

    internal static RenderResult Rendered(params Section[] sections) =>
        Pdf.Render(new SmartPdf.Core.Model.PdfDocument { Title = "Input", Language = "en", Sections = [.. sections] });

    /// <summary>One page per text.</summary>
    internal static ReadOnlyMemory<byte> Pages(params string[] texts)
    {
        var result = Render([.. texts.Select(static text => new Paragraph(text))]);
        Assert.Empty(result.Diagnostics);
        return result.Pdf;
    }

    internal static ReadOnlyMemory<byte> Succeeded(OperationResult result)
    {
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(static d => $"{d.Code} {d.Path} {d.Message}")));
        Assert.False(result.Pdf.IsEmpty);
        Assert.NotNull(result.Revision);
        return result.Pdf;
    }

    /// <summary>The words of every page, as PdfPig reads them.</summary>
    internal static string[] Texts(ReadOnlyMemory<byte> pdf)
    {
        using var file = PdfFile.Open(pdf.ToArray());
        return [.. file.GetPages().Select(static page => string.Join(' ', page.GetWords().Select(static word => word.Text)))];
    }

    internal static CosDocument Open(ReadOnlyMemory<byte> pdf) => TestPdf.Open(pdf.ToArray());

    internal static CosDictionary Dictionary(CosDocument document, CosDictionary owner, string key)
    {
        Assert.True(owner.TryGetValue(key, out var value), $"/{key} is missing.");
        var resolved = document.Resolve(value);
        return resolved is CosStream stream ? stream.Dictionary : Assert.IsType<CosDictionary>(resolved);
    }

    internal static CosArray Array(CosDocument document, CosDictionary owner, string key)
    {
        Assert.True(owner.TryGetValue(key, out var value), $"/{key} is missing.");
        return Assert.IsType<CosArray>(document.Resolve(value));
    }

    internal static CosDictionary[] Annotations(CosDocument document, int page) =>
        document.Pages[page].Dictionary.TryGetValue("Annots", out var value)
            ? [.. Assert.IsType<CosArray>(document.Resolve(value)).Select(a => Assert.IsType<CosDictionary>(document.Resolve(a)))]
            : [];

    /// <summary>The decoded content of a page, its streams concatenated.</summary>
    internal static string PageContent(CosDocument document, int page) =>
        string.Concat(document.Pages[page].Contents.Select(stream => Decoded(document, stream)));

    internal static string Decoded(CosDocument document, CosStream stream)
    {
        Assert.True(document.TryDecodeStream(stream, out var data, out var error), error);
        return Encoding.Latin1.GetString(data.Span);
    }

    /// <summary>The index of the page a destination array names.</summary>
    internal static int TargetPage(CosDocument document, CosObject destination)
    {
        var array = Assert.IsType<CosArray>(document.Resolve(destination));
        var reference = Assert.IsType<CosIndirectReference>(array[0]);
        var index = document.Pages.ToList().FindIndex(page => page.Reference.Equals(reference));
        Assert.True(index >= 0, $"{reference} is not a page.");
        return index;
    }

    /// <summary>The bookmarks as <c>Title@page</c>, children in parentheses; <c>-</c> before a closed item's children.</summary>
    internal static string Outlines(CosDocument document)
    {
        if (!document.Root.ContainsKey("Outlines"))
        {
            return string.Empty;
        }

        return Items(Dictionary(document, document.Root, "Outlines"));

        string Items(CosDictionary parent)
        {
            var items = new List<string>();
            var next = parent.TryGetValue("First", out var first) ? first : null;
            while (next is not null)
            {
                var item = Assert.IsType<CosDictionary>(document.Resolve(next));
                var title = DecodeText(Assert.IsType<CosString>(document.Resolve(item["Title"])));
                var action = item.ContainsKey("A") ? Dictionary(document, item, "A") : null;
                var page = item.TryGetValue("Dest", out var destination)
                    ? $"@{TargetPage(document, destination) + 1}"
                    : action?.TryGetValue("D", out var target) == true ? $"@{TargetPage(document, target) + 1}" : string.Empty;
                var closed = item.TryGetValue("Count", out var count) && count is CosInteger { Value: < 0 } ? "-" : string.Empty;
                var children = item.ContainsKey("First") ? $"{closed}({Items(item)})" : string.Empty;
                items.Add(title + page + children);
                next = item.TryGetValue("Next", out var following) ? following : null;
            }

            return string.Join(',', items);
        }
    }

    internal static string DecodeText(CosString text) => text.Bytes.Span.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF])
        ? Encoding.BigEndianUnicode.GetString(text.Bytes.Span[2..])
        : Encoding.Latin1.GetString(text.Bytes.Span);
}
