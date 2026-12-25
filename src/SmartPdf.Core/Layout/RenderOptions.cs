using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Layout;

/// <summary>Host settings for rendering. They are not part of the document.</summary>
public sealed record RenderOptions
{
    /// <summary>The font for text that names no font family.</summary>
    public TrueTypeFont? DefaultFont { get; init; }

    /// <summary>
    /// The font for bold text that names no font family (headings, strong text and <see cref="FontWeight.Bold"/>);
    /// <see cref="DefaultFont"/> if not set.
    /// </summary>
    public TrueTypeFont? DefaultBoldFont { get; init; }

    /// <summary>
    /// The font for italic text that names no font family (emphasized text and <see cref="FontStyle.Italic"/>);
    /// <see cref="DefaultFont"/> if not set. Bold italic text uses the bold font.
    /// </summary>
    public TrueTypeFont? DefaultItalicFont { get; init; }

    /// <summary>
    /// Returns options whose text without a font family uses your own typeface, such as a brand font. All three default
    /// fonts are replaced, so that two typefaces are never mixed by accident.
    /// </summary>
    /// <param name="regular">The font for normal text.</param>
    /// <param name="bold">The font for bold text; <paramref name="regular"/> if not set.</param>
    /// <param name="italic">The font for italic text; <paramref name="regular"/> if not set.</param>
    /// <returns>A copy of these options.</returns>
    public RenderOptions WithFonts(TrueTypeFont regular, TrueTypeFont? bold = null, TrueTypeFont? italic = null)
    {
        ArgumentNullException.ThrowIfNull(regular);
        return this with { DefaultFont = regular, DefaultBoldFont = bold, DefaultItalicFont = italic };
    }

    /// <summary>Reads external resources. By default nothing is read.</summary>
    public IResourceResolver ResourceResolver { get; init; } = DenyAllResourceResolver.Instance;

    /// <summary>Turns text into glyphs. Defaults to <see cref="OpenTypeTextShaper"/> for kerning and ligatures.</summary>
    public ITextShaper TextShaper { get; init; } = new OpenTypeTextShaper();

    /// <summary>
    /// Reads image resources that are neither JPEG nor PNG, such as SVG; none by default. The <c>SmartPdf</c> package
    /// sets the SVG decoder.
    /// </summary>
    public IVectorGraphicDecoder? VectorDecoder { get; init; }

    /// <summary>
    /// Password encryption of the file; none by default. The file is then PDF 2.0. It cannot be combined with a
    /// PDF/A profile or with PDF/UA-1.
    /// </summary>
    public PdfEncryption? Encryption { get; init; }

    /// <summary>
    /// The most pages a document may have; unlimited if not set. A document that needs more is reported and not
    /// written.
    /// </summary>
    public int? MaxPages { get; init; }

    /// <summary>Ends the render with <see cref="OperationCanceledException"/> when cancelled.</summary>
    public CancellationToken CancellationToken { get; init; }
}
