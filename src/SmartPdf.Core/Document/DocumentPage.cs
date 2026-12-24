using SmartPdf.Core.Content;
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

    internal void FillRectangle(double x, double y, double width, double height) => _content.FillRectangle(x, y, width, height);
}
