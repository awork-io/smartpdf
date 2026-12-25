using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Imaging;

namespace SmartPdf.Core.Document;

/// <summary>
/// Collects pages, fonts, images, structure and metadata, and writes them as one PDF file.
/// </summary>
internal sealed class DocumentBuilder
{
    private readonly List<DocumentPage> _pages = [];
    private readonly Dictionary<TrueTypeFont, int> _fontIndices = [];
    private readonly List<EmbeddedFont> _fonts = [];
    private readonly Dictionary<RasterImage, int> _imageIndices = [];
    private readonly List<RasterImage> _images = [];
    private readonly Dictionary<IVectorGraphic, int> _formIndices = new(ReferenceEqualityComparer.Instance);
    private readonly List<IVectorGraphic> _forms = [];

    internal DocumentBuilder() => Structure = new StructureElement(this, StructureRole.Document, alternateText: null);

    internal string? Title { get; set; }

    /// <summary>Gets or sets the default natural language as a BCP 47 tag.</summary>
    internal string? Language { get; set; }

    internal string? Author { get; set; }

    internal string? CreatorTool { get; set; }

    internal string? Subject { get; set; }

    internal string? Keywords { get; set; }

    /// <summary>Gets or sets the producer of a file that SmartPdf only rewrites.</summary>
    internal string? Producer { get; set; }

    internal DateTimeOffset? Created { get; set; }

    internal DateTimeOffset? Modified { get; set; }

    /// <summary>Gets or sets the token that ends <see cref="Write"/>.</summary>
    internal CancellationToken CancellationToken { get; set; }

    /// <summary>Gets or sets the password encryption of the file, which makes it PDF 2.0.</summary>
    internal PdfEncryption? Encryption { get; set; }

    /// <summary>Gets the root <c>/Document</c> element of the structure tree.</summary>
    internal StructureElement Structure { get; }

    internal IReadOnlyList<DocumentPage> Pages => _pages;

    /// <summary>Gets the files to embed.</summary>
    internal List<EmbeddedFile> Attachments { get; } = [];

    /// <summary>Gets or sets the Factur-X identification of an attached invoice.</summary>
    internal FacturXIdentification? FacturX { get; set; }

    /// <summary>Gets the bookmarks in reading order.</summary>
    internal List<OutlineEntry> Outlines { get; } = [];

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

    /// <summary>
    /// Returns the document-wide index of a vector graphic, adding it on first use. It is written once, as a form
    /// XObject.
    /// </summary>
    internal int AddForm(IVectorGraphic graphic)
    {
        if (!_formIndices.TryGetValue(graphic, out var index))
        {
            index = _forms.Count;
            _formIndices.Add(graphic, index);
            _forms.Add(graphic);

            // Its fonts need their objects before the form is written.
            foreach (var run in (graphic as ITextVectorGraphic)?.Runs ?? [])
            {
                Font(run.Font);
            }
        }

        return index;
    }

    /// <summary>Returns the graphic and name of a form that <see cref="AddForm"/> added.</summary>
    internal (CosName ResourceName, IVectorGraphic Graphic) Form(int index) => (FormName(index), _forms[index]);

    internal CosRevision Write(DocumentSettings settings)
    {
        CancellationToken.ThrowIfCancellationRequested();
        var transform = Encryption is null ? null : new CosEncryptionTransform(Encryption);
        var writer = new CosWriter(settings.Pdf20 || transform is not null ? PdfVersion.Pdf20 : PdfVersion.Pdf17, transform);
        var catalog = writer.Reserve();
        var pageTree = writer.Reserve();
        CosIndirectReference[] pages = [.. _pages.Select(_ => writer.Reserve())];
        CosIndirectReference[] fonts = [.. _fonts.Select(_ => writer.Reserve())];
        CosIndirectReference[] images = [.. _images.Select(_ => writer.Reserve())];
        CosIndirectReference[] forms = [.. _forms.Select(_ => writer.Reserve())];
        var tagged = settings.PdfUA || Structure.Kids.Count > 0;
        CosIndirectReference[][] annotations = [.. _pages.Select(p => p.Annotations.Select(_ => writer.Reserve()).ToArray())];

        // Pages take the first keys of the parent tree, annotations the ones after them.
        var annotationKey = _pages.Count;
        var fields = new CosArray();
        var formFonts = new CosDictionary();

        // Links within the document name structure elements, so they are written after the structure tree.
        var internalLinks = new List<(LinkAnnotation Link, CosIndirectReference Reference, int? StructParent)>();
        for (var i = 0; i < _pages.Count; i++)
        {
            CancellationToken.ThrowIfCancellationRequested();
            WritePage(writer, _pages[i], pages[i], pageTree, fonts, images, forms, annotations[i], tagged);
            for (var a = 0; a < _pages[i].Annotations.Count; a++)
            {
                int? structParent = tagged ? annotationKey++ : null;
                switch (_pages[i].Annotations[a])
                {
                    case LinkAnnotation { Destination: not null } link:
                        internalLinks.Add((link, annotations[i][a], structParent));
                        break;
                    case LinkAnnotation link:
                        WriteLink(writer, link, annotations[i][a], Uri(link), structParent);
                        break;
                    case FormWidget widget:
                        WriteField(writer, widget, annotations[i][a], pages[i], fonts, formFonts, structParent);
                        fields.Add(annotations[i][a]);
                        break;
                }
            }
        }

        // Forms come before fonts: their text adds to the glyphs to embed.
        for (var i = 0; i < _forms.Count; i++)
        {
            if (_forms[i] is ITextVectorGraphic text)
            {
                text.WriteFormXObject(writer, forms[i], font =>
                {
                    var (index, name, embedded) = Font(font);
                    return (name, fonts[index], embedded);
                });
            }
            else
            {
                _forms[i].WriteFormXObject(writer, forms[i]);
            }
        }

        for (var i = 0; i < _fonts.Count; i++)
        {
            CancellationToken.ThrowIfCancellationRequested();
            _fonts[i].WriteTo(writer, fonts[i]);
        }

        for (var i = 0; i < _images.Count; i++)
        {
            CancellationToken.ThrowIfCancellationRequested();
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

        if (settings.PdfA)
        {
            root["OutputIntents"] = new CosArray { OutputIntent.Write(writer) };
        }

        IReadOnlyDictionary<StructureElement, CosIndirectReference>? elements = null;
        if (tagged)
        {
            var tree = StructureTreeWriter.Write(writer, Structure, _pages, pages, annotations, settings.Pdf20);
            root["MarkInfo"] = new CosDictionary { ["Marked"] = CosBoolean.True };
            root["StructTreeRoot"] = tree.Root;
            elements = tree.Elements;
        }

        foreach (var (link, reference, structParent) in internalLinks)
        {
            WriteLink(writer, link, reference, GoTo(link.Destination!, pages, settings.PdfUA2 ? elements : null), structParent);
        }

        if (Outlines.Count > 0)
        {
            root["Outlines"] = OutlineWriter.Write(writer, Outlines, pages, settings.PdfUA2 ? elements : null);
        }

        EmbeddedFileWriter.Write(writer, root, Attachments, Modified);

        if (fields.Count > 0)
        {
            var form = new CosDictionary { ["Fields"] = fields };
            if (formFonts.Count > 0)
            {
                form["DR"] = new CosDictionary { ["Font"] = formFonts };
            }

            root["AcroForm"] = form;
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

    private static CosName FormName(int index) => new($"Fm{index + 1}");

    private static void WritePage(
        CosWriter writer,
        DocumentPage page,
        CosIndirectReference reference,
        CosIndirectReference pageTree,
        CosIndirectReference[] fonts,
        CosIndirectReference[] images,
        CosIndirectReference[] forms,
        CosIndirectReference[] annotations,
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

        if (page.ImageIndices.Count > 0 || page.FormIndices.Count > 0)
        {
            var used = new CosDictionary();
            foreach (var index in page.ImageIndices)
            {
                used[ImageName(index)] = images[index];
            }

            foreach (var index in page.FormIndices)
            {
                used[FormName(index)] = forms[index];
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
        };

        // A page with nothing painted, such as one that only holds form fields, has no content stream.
        var contents = page.Content.ToStream();
        if (!contents.Data.IsEmpty)
        {
            dictionary["Contents"] = writer.WriteObject(contents);
        }

        if (annotations.Length > 0)
        {
            dictionary["Annots"] = new CosArray(annotations);
        }

        if (tagged && page.MarkedElements.Count > 0)
        {
            dictionary["StructParents"] = new CosInteger(page.Index);
        }

        if (tagged && (page.MarkedElements.Count > 0 || annotations.Length > 0))
        {
            dictionary["Tabs"] = new CosName("S");
        }

        writer.WriteObject(reference, dictionary);
    }

    // The font of a field goes into its appearance and into the form's default resources, which /DA names.
    private void WriteField(
        CosWriter writer,
        FormWidget widget,
        CosIndirectReference reference,
        CosIndirectReference page,
        CosIndirectReference[] fonts,
        CosDictionary formFonts,
        int? structParent)
    {
        var used = new CosDictionary();
        CosName? fontName = null;
        if (widget is VariableTextWidget field)
        {
            var (index, name, embedded) = Font(field.Font);
            fontName = name;
            used[name] = fonts[index];
            formFonts[name] = fonts[index];
            FormWriter.AddFillableGlyphs(field, embedded);
        }

        FormWriter.Write(writer, widget, reference, page, used, fontName, structParent);
    }

    private static CosDictionary Uri(LinkAnnotation link) => new() { ["S"] = new CosName("URI"), ["URI"] = CosString.FromText(link.Uri!) };

    // PDF/UA-2 wants the structure element next to the page (ISO 14289-2 §8.8, ISO 32000-2 §12.6.4.2).
    private CosDictionary GoTo(
        LinkDestination destination,
        CosIndirectReference[] pages,
        IReadOnlyDictionary<StructureElement, CosIndirectReference>? elements)
    {
        // A null zoom keeps the zoom of the reader.
        CosArray To(CosIndirectReference target) =>
            new() { target, new CosName("XYZ"), new CosReal(destination.X), new CosReal(destination.Y), CosNull.Instance };

        var action = new CosDictionary { ["S"] = new CosName("GoTo"), ["D"] = To(pages[destination.PageIndex]) };
        if (elements is not null)
        {
            action["SD"] = To(elements[destination.Element ?? Structure]);
        }

        return action;
    }

    // PDF/A requires the Print flag (4); PDF/UA requires /Contents and the link element.
    private static void WriteLink(
        CosWriter writer,
        LinkAnnotation link,
        CosIndirectReference reference,
        CosDictionary action,
        int? structParent)
    {
        var dictionary = new CosDictionary
        {
            ["Type"] = new CosName("Annot"),
            ["Subtype"] = new CosName("Link"),
            ["Rect"] = new CosArray
            {
                new CosReal(link.X), new CosReal(link.Y), new CosReal(link.X + link.Width), new CosReal(link.Y + link.Height),
            },
            ["F"] = new CosInteger(4),
            ["Border"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(0) },
            ["A"] = action,
            ["Contents"] = CosString.FromText(link.Contents),
        };
        if (structParent is { } key)
        {
            dictionary["StructParent"] = new CosInteger(key);
        }

        writer.WriteObject(reference, dictionary);
    }
}
