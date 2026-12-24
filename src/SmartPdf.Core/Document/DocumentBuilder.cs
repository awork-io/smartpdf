using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Imaging;

namespace SmartPdf.Core.Document;

/// <summary>
/// Collects pages, fonts, images, structure and metadata, and writes them as one PDF 1.7 file.
/// </summary>
internal sealed class DocumentBuilder
{
    private readonly List<DocumentPage> _pages = [];
    private readonly Dictionary<TrueTypeFont, int> _fontIndices = [];
    private readonly List<EmbeddedFont> _fonts = [];
    private readonly Dictionary<RasterImage, int> _imageIndices = [];
    private readonly List<RasterImage> _images = [];

    internal DocumentBuilder() => Structure = new StructureElement(this, StructureRole.Document, alternateText: null);

    internal string? Title { get; set; }

    /// <summary>Gets or sets the default natural language as a BCP 47 tag.</summary>
    internal string? Language { get; set; }

    internal string? Author { get; set; }

    internal string? CreatorTool { get; set; }

    internal DateTimeOffset? Created { get; set; }

    internal DateTimeOffset? Modified { get; set; }

    /// <summary>Gets or sets a request to encrypt the file. Not supported yet; preflight reports it.</summary>
    internal bool Encrypt { get; set; }

    /// <summary>Gets the root <c>/Document</c> element of the structure tree.</summary>
    internal StructureElement Structure { get; }

    internal IReadOnlyList<DocumentPage> Pages => _pages;

    internal DocumentPage AddPage(double width, double height)
    {
        var page = new DocumentPage(this, _pages.Count, width, height);
        _pages.Add(page);
        return page;
    }

    /// <summary>Returns the document-wide record of a font, adding it on first use.</summary>
    internal (int Index, CosName ResourceName, EmbeddedFont Embedded) Font(TrueTypeFont font)
    {
        if (!_fontIndices.TryGetValue(font, out var index))
        {
            index = _fonts.Count;
            _fontIndices.Add(font, index);
            _fonts.Add(new EmbeddedFont(font));
        }

        return (index, FontName(index), _fonts[index]);
    }

    /// <summary>Returns the document-wide index and name of an image, adding it on first use.</summary>
    internal (int Index, CosName ResourceName) Image(RasterImage image)
    {
        if (!_imageIndices.TryGetValue(image, out var index))
        {
            index = _images.Count;
            _imageIndices.Add(image, index);
            _images.Add(image);
        }

        return (index, ImageName(index));
    }

    internal CosRevision Write(DocumentSettings settings)
    {
        var writer = new CosWriter(PdfVersion.Pdf17);
        var catalog = writer.Reserve();
        var pageTree = writer.Reserve();
        CosIndirectReference[] pages = [.. _pages.Select(_ => writer.Reserve())];
        CosIndirectReference[] fonts = [.. _fonts.Select(_ => writer.Reserve())];
        CosIndirectReference[] images = [.. _images.Select(_ => writer.Reserve())];
        var tagged = settings.PdfUA1 || Structure.Kids.Count > 0;

        for (var i = 0; i < _pages.Count; i++)
        {
            WritePage(writer, _pages[i], pages[i], pageTree, fonts, images, tagged);
        }

        for (var i = 0; i < _fonts.Count; i++)
        {
            _fonts[i].WriteTo(writer, fonts[i]);
        }

        for (var i = 0; i < _images.Count; i++)
        {
            ImageXObject.Write(writer, images[i], _images[i]);
        }

        // Uncompressed, so that tools can find the metadata without a PDF parser.
        var metadata = new CosStream(XmpMetadata.Create(this, settings));
        metadata.Dictionary["Type"] = new CosName("Metadata");
        metadata.Dictionary["Subtype"] = new CosName("XML");

        var root = new CosDictionary
        {
            ["Type"] = new CosName("Catalog"),
            ["Pages"] = pageTree,
            ["Metadata"] = writer.WriteObject(metadata),
        };
        if (!string.IsNullOrWhiteSpace(Language))
        {
            root["Lang"] = CosString.FromText(Language);
        }

        if (settings.PdfA2b)
        {
            root["OutputIntents"] = new CosArray { OutputIntent.Write(writer) };
        }

        if (tagged)
        {
            root["MarkInfo"] = new CosDictionary { ["Marked"] = CosBoolean.True };
            root["StructTreeRoot"] = StructureTreeWriter.Write(writer, Structure, _pages, pages);
        }

        // Without a title there is nothing to show in the window title bar.
        if (!string.IsNullOrWhiteSpace(Title))
        {
            root["ViewerPreferences"] = new CosDictionary { ["DisplayDocTitle"] = CosBoolean.True };
        }

        writer.WriteObject(pageTree, new CosDictionary
        {
            ["Type"] = new CosName("Pages"),
            ["Kids"] = new CosArray(pages),
            ["Count"] = new CosInteger(pages.Length),
        });
        writer.WriteObject(catalog, root);

        return writer.Finish(new CosDictionary { ["Root"] = catalog });
    }

    private static CosName FontName(int index) => new($"F{index + 1}");

    private static CosName ImageName(int index) => new($"Im{index + 1}");

    private static void WritePage(
        CosWriter writer,
        DocumentPage page,
        CosIndirectReference reference,
        CosIndirectReference pageTree,
        CosIndirectReference[] fonts,
        CosIndirectReference[] images,
        bool tagged)
    {
        var resources = new CosDictionary();
        if (page.FontIndices.Count > 0)
        {
            var used = new CosDictionary();
            foreach (var index in page.FontIndices)
            {
                used[FontName(index)] = fonts[index];
            }

            resources["Font"] = used;
        }

        if (page.ImageIndices.Count > 0)
        {
            var used = new CosDictionary();
            foreach (var index in page.ImageIndices)
            {
                used[ImageName(index)] = images[index];
            }

            resources["XObject"] = used;
        }

        if (page.Content.GraphicsStates.Count > 0)
        {
            resources["ExtGState"] = page.Content.GraphicsStates;
        }

        var dictionary = new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pageTree,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosReal(page.Width), new CosReal(page.Height) },
            ["Resources"] = resources,
            ["Contents"] = writer.WriteObject(page.Content.ToStream()),
        };
        if (tagged && page.MarkedElements.Count > 0)
        {
            dictionary["StructParents"] = new CosInteger(page.Index);
            dictionary["Tabs"] = new CosName("S");
        }

        writer.WriteObject(reference, dictionary);
    }
}
