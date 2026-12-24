using SmartPdf.Core.Fonts;
using SmartPdf.Core.Layout;

namespace SmartPdf.Fonts;

/// <summary>
/// Noto Sans Regular, Bold and Italic, embedded in this assembly. They cover Latin, Greek and Cyrillic.
/// The fonts are licensed under the SIL Open Font License 1.1 (see <c>OFL.txt</c> in the package).
/// </summary>
public static class DefaultFonts
{
    // One per font, so that a host that only needs one does not parse the others.
    private static readonly Lazy<TrueTypeFont> LazyRegular = new(static () => Load("NotoSans-Regular.ttf"));
    private static readonly Lazy<TrueTypeFont> LazyBold = new(static () => Load("NotoSans-Bold.ttf"));
    private static readonly Lazy<TrueTypeFont> LazyItalic = new(static () => Load("NotoSans-Italic.ttf"));

    /// <summary>Noto Sans Regular.</summary>
    public static TrueTypeFont Regular => LazyRegular.Value;

    /// <summary>Noto Sans Bold.</summary>
    public static TrueTypeFont Bold => LazyBold.Value;

    /// <summary>Noto Sans Italic.</summary>
    public static TrueTypeFont Italic => LazyItalic.Value;

    /// <summary>
    /// Render options that paint text without a font family in Noto Sans, headings and strong text in bold, and emphasis in italic.
    /// </summary>
    /// <returns>New options; add host settings with a <c>with</c> expression.</returns>
    public static RenderOptions CreateRenderOptions() =>
        new() { DefaultFont = Regular, DefaultBoldFont = Bold, DefaultItalicFont = Italic };

    private static TrueTypeFont Load(string name)
    {
        using var stream = typeof(DefaultFonts).Assembly.GetManifestResourceStream("SmartPdf.Fonts." + name)
            ?? throw new InvalidOperationException($"The embedded font {name} is missing.");
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        return TrueTypeFont.TryParse(data, out var font, out var error) ? font : throw new InvalidOperationException(error);
    }
}
