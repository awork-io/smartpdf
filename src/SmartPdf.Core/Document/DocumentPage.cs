using SmartPdf.Core.Content;
using SmartPdf.Core.Imaging;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Document;

/// <summary>
/// One page. Content is painted inside <see cref="BeginElement"/> or <see cref="BeginArtifact"/> and
/// <see cref="End"/>.
/// </summary>
internal sealed class DocumentPage
{
    private readonly DocumentBuilder _document;
    private readonly ContentStreamBuilder _content = new();
    private readonly List<StructureElement> _elements = [];
    private readonly SortedSet<int> _fonts = [];
    private readonly SortedSet<int> _images = [];
    private readonly SortedSet<int> _forms = [];
    private readonly List<PageAnnotation> _annotations = [];

    internal DocumentPage(DocumentBuilder document, int index, double width, double height)
    {
        _document = document;
        Index = index;
        Width = width;
        Height = height;
    }

    internal int Index { get; }

    internal double Width { get; }

    internal double Height { get; }

    internal ContentStreamBuilder Content => _content;

    internal IReadOnlyList<PaintedContent> Painted => _content.Painted;

    /// <summary>Gets the element that owns each marked content identifier, indexed by MCID.</summary>
    internal IReadOnlyList<StructureElement> MarkedElements => _elements;

    /// <summary>Gets the indices of the document fonts used on this page.</summary>
    internal IReadOnlyCollection<int> FontIndices => _fonts;

    /// <summary>Gets the indices of the document images drawn on this page.</summary>
    internal IReadOnlyCollection<int> ImageIndices => _images;

    /// <summary>Gets the indices of the document form XObjects drawn on this page.</summary>
    internal IReadOnlyCollection<int> FormIndices => _forms;

    /// <summary>Gets the links and form fields of this page, in the order of <c>/Annots</c>.</summary>
    internal IReadOnlyList<PageAnnotation> Annotations => _annotations;

    /// <summary>Adds a clickable area that belongs to the given <c>/Link</c> element.</summary>
    internal void AddLink(LinkAnnotation link) => Add(link);

    /// <summary>Adds a form field that belongs to the given <c>/Form</c> element, and draws it.</summary>
    internal void AddWidget(FormWidget widget) => Add(widget with { Appearance = AppearanceBuilder.Build(widget, _document) });

    internal void BeginElement(StructureElement element)
    {
        if (element.Document != _document)
        {
            throw new ArgumentException("The element belongs to another document.", nameof(element));
        }

        var mcid = _elements.Count;
        _content.BeginMarkedContent(element.Role.ToString(), mcid);
        _elements.Add(element);
        element.AddContent(new MarkedContentReference(Index, mcid));
    }

    internal void BeginArtifact() => _content.BeginArtifact();

    internal void End() => _content.EndMarkedContent();

    /// <summary>Shows a glyph run with its baseline origin at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    internal void ShowText(GlyphRun run, double fontSize, double x, double y)
    {
        var (index, name, font) = _document.Font(run.Font);
        _fonts.Add(index);
        _content.ShowGlyphRun(run, font, name, fontSize, x, y);
    }

    /// <summary>Draws an image into a box given by its lower left corner and size.</summary>
    internal void DrawImage(RasterImage image, double x, double y, double width, double height)
    {
        var (index, name) = _document.Image(image);
        _images.Add(index);
        _content.DrawImage(image, name, x, y, width, height);
    }

    /// <summary>
    /// Draws a vector graphic, added with <see cref="DocumentBuilder.AddForm"/>, into a box given by its lower left
    /// corner and size.
    /// </summary>
    internal void DrawForm(int formIndex, double x, double y, double width, double height)
    {
        var (name, graphic) = _document.Form(formIndex);
        _forms.Add(formIndex);
        _content.DrawForm(name, x, y, width / graphic.Width, height / graphic.Height, (graphic as ITextVectorGraphic)?.Runs);
    }

    internal void FillRectangle(double x, double y, double width, double height) => _content.FillRectangle(x, y, width, height);

    private void Add(PageAnnotation annotation)
    {
        if (annotation.Element.Document != _document)
        {
            throw new ArgumentException("The element belongs to another document.", nameof(annotation));
        }

        annotation.Element.AddAnnotation(new AnnotationReference(Index, _annotations.Count));
        _annotations.Add(annotation);
    }
}
