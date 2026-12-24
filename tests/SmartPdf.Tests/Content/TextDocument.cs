using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;

namespace SmartPdf.Tests.Content;

/// <summary>One A4 page with one line of text per entry, top to bottom.</summary>
internal static class TextDocument
{
    internal static CosRevision Create(params (TrueTypeFont Font, string Text)[] lines)
    {
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var fonts = new Dictionary<TrueTypeFont, (CosName Name, CosIndirectReference Reference, EmbeddedFont Embedded)>();
        var content = new ContentStreamBuilder();
        var shaper = new BasicTextShaper();

        for (var i = 0; i < lines.Length; i++)
        {
            var (font, text) = lines[i];
            if (!fonts.TryGetValue(font, out var resource))
            {
                resource = ($"F{fonts.Count + 1}", writer.Reserve(), new EmbeddedFont(font));
                fonts.Add(font, resource);
            }

            content.ShowGlyphRun(shaper.Shape(text, font), resource.Embedded, resource.Name, 14, 56, 780 - (28 * i));
        }

        var fontResources = new CosDictionary();
        foreach (var (name, reference, embedded) in fonts.Values)
        {
            embedded.WriteTo(writer, reference);
            fontResources[name] = reference;
        }

        var contents = writer.WriteObject(content.ToStream());
        writer.WriteObject(page, new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(595), new CosInteger(842) },
            ["Resources"] = new CosDictionary { ["Font"] = fontResources },
            ["Contents"] = contents,
        });
        writer.WriteObject(pages, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray { page },
            ["Count"] = new CosInteger(1),
        });
        writer.WriteObject(catalog, new CosDictionary { ["Type"] = new CosName("Catalog"), ["Pages"] = pages });

        return writer.Finish(new CosDictionary { ["Root"] = catalog });
    }
}
