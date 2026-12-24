using SmartPdf.Core.Fonts;

namespace SmartPdf.Tests.Fonts;

/// <summary>Font fixtures from <c>tests/fixtures/fonts</c> (see <c>tests/THIRD_PARTY.md</c>).</summary>
internal static class TestFonts
{
    /// <summary>Proportional, 1000 units per em, format 4 cmap, composite accents.</summary>
    internal static TrueTypeFont NotoSans { get; } = Parse(Bytes("NotoSans-Regular.ttf"));

    /// <summary>Monospace, 2048 units per em, format 12 cmap with non-BMP glyphs, 4 horizontal metrics.</summary>
    internal static TrueTypeFont DejaVuSansMono { get; } = Parse(Bytes("DejaVuSansMono.ttf"));

    internal static byte[] Bytes(string fileName) =>
        File.ReadAllBytes(Path.Combine(RepositoryLayout.Root, "tests", "fixtures", "fonts", fileName));

    internal static TrueTypeFont Parse(byte[] data) =>
        TrueTypeFont.TryParse(data, out var font, out var error) ? font : throw new InvalidOperationException(error);
}
