using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Layout;

/// <summary>Host settings for rendering. They are not part of the document.</summary>
public sealed record RenderOptions
{
    /// <summary>The font for text that names no font family.</summary>
    public TrueTypeFont? DefaultFont { get; init; }

    /// <summary>Reads external resources. By default nothing is read.</summary>
    public IResourceResolver ResourceResolver { get; init; } = DenyAllResourceResolver.Instance;

    /// <summary>Turns text into glyphs. Defaults to <see cref="OpenTypeTextShaper"/> for kerning and ligatures.</summary>
    public ITextShaper TextShaper { get; init; } = new OpenTypeTextShaper();
}
