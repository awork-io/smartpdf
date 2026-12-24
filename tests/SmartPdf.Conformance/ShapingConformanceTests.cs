using System.Buffers.Binary;
using System.Text;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class ShapingConformanceTests
{
    private const string NotoSans = "NotoSans-Regular.ttf";

    private static readonly string[] Words =
    [
        "AVATAR", "To", "Wave", "LT", "VA", "We", "Yo,", "P.", "F,", "r.", "«AV»", "“To”", "‘Ta’",
        "fi", "fl", "ff", "ffi", "ffl", "office", "waffle", "fluffy", "affiliate", "shelf-life", "ﬁ ﬂ",
        "The quick brown fox jumps over the lazy dog.", "Zürich, Łódź, Ærøskøbing – naïve façade… 1,440.00 €",
        "Größenwahn — Straße №5 (§ 12) [a/b] {c}",
        "Αθήνα ΤΑΥ ΓΑ. Γεια σου κόσμε", "Москва ГА. Тула РЪ, Уф",
    ];

    [ValidatorFact("hb-shape")]
    [Spec("TXT-002/R3")]
    public void WordsAndCharacterPairs_MatchHarfBuzz()
    {
        // Precomposed letters and punctuation. The soft hyphen is left out: HarfBuzz hides it (see Non-Goals).
        string[] characters =
        [
            .. Range(0x20, 0x7E), .. Range(0xA1, 0xFF).Where(static c => c != "\u00AD"),
            .. "ŁłŒœŠšŸŽžĄąĘęŚśĞğİı–—‘’‚“”„†‡•…‰‹›€™".Select(static c => c.ToString()),
        ];
        var pairs = from first in characters from second in characters select first + second;

        AssertMatchesHarfBuzz(TestFonts.Bytes(NotoSans), [.. Words, .. pairs]);
    }

    [ValidatorFact("hb-shape")]
    [Spec("TXT-002/R3")]
    public void GreekAndCyrillicPairs_MatchHarfBuzz()
    {
        foreach (var (first, last) in new[] { (0x391, 0x3C9), (0x410, 0x44F) })
        {
            string[] letters = [.. Range(first, last).Where(static c => c != "\u03A2"), ".", ",", "-"];

            AssertMatchesHarfBuzz(TestFonts.Bytes(NotoSans), [.. from a in letters from b in letters select a + b]);
        }
    }

    [ValidatorFact("hb-shape")]
    [Spec("TXT-002/R3")]
    public void FeatureSettings_MatchHarfBuzz()
    {
        foreach (var features in new string[][] { ["-kern"], ["-liga"], ["smcp"], ["onum", "tnum"], ["kern=0", "liga=0"], ["+zero", "salt"] })
        {
            AssertMatchesHarfBuzz(TestFonts.Bytes(NotoSans), [.. Words, "0123456789"], features);
        }
    }

    [ValidatorFact("hb-shape")]
    [Spec("TXT-002/R3")]
    public void MonospaceFont_MatchesHarfBuzz() => AssertMatchesHarfBuzz(TestFonts.Bytes("DejaVuSansMono.ttf"), Words);

    [ValidatorFact("hb-shape")]
    [Spec("TXT-002/R3")]
    public void LegacyKernTable_MatchesHarfBuzz()
    {
        var noto = TestFonts.NotoSans;
        (char Left, char Right, short Value)[] pairs = [('A', 'V', -81), ('T', 'o', -120), ('V', 'A', -40), ('f', 'i', 33)];

        AssertMatchesHarfBuzz(WithKernTable(TestFonts.Bytes(NotoSans), noto, pairs), ["AVA", "To", "VAT", "fit", "AAVVTTo"]);
    }

    [ValidatorFact("pdftotext")]
    [Spec("TXT-002/R4")]
    public void Pdftotext_ReturnsTheOriginalCharacters()
    {
        // The second line shows the "fi" ligature glyph first for U+FB01, so the typed "fi" after it needs /ActualText.
        string[] lines =
        [
            "office waffle fluffy fi fl ff ffi ffl",
            "ﬁne fine, ﬂat flat",
            "AVATAR To Wave LT VA Yo, P. F,",
            "Cafe\u0301 f\u0301i zoe\u0308 final",
            "Zürich Łódź Ærø “office” – …",
            "Αθήνα Москва",
        ];

        PdfValidators.WithFile(Document(TestFonts.NotoSans, lines), path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", path, "-");

            Assert.True(exitCode == 0, error);
            Assert.Empty(error);
            Assert.Equal(lines, output.Split(['\n', '\f'], StringSplitOptions.RemoveEmptyEntries));
        });
    }

    [ValidatorFact("qpdf")]
    [Spec("TXT-002/R4")]
    public void ShapedDocument_PassesQpdfCheck() =>
        PdfValidators.AssertQpdfClean(Document(TestFonts.NotoSans, Words));

    private static IEnumerable<string> Range(int first, int last) =>
        Enumerable.Range(first, last - first + 1).Select(char.ConvertFromUtf32);

    private static void AssertMatchesHarfBuzz(byte[] fontData, string[] lines, params string[] features)
    {
        var font = TestFonts.Parse(fontData);
        var shaper = new OpenTypeTextShaper();
        var options = new ShapingOptions { Features = features };
        var directory = Directory.CreateTempSubdirectory("smartpdf-shaping-");
        try
        {
            var fontPath = Path.Combine(directory.FullName, "font.ttf");
            var textPath = Path.Combine(directory.FullName, "text.txt");
            File.WriteAllBytes(fontPath, fontData);
            File.WriteAllText(textPath, string.Join('\n', lines) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var (exitCode, output, error) = ValidatorToolchain.Run(
                PdfValidators.Tool("hb-shape"),
                "--no-glyph-names",
                $"--features={string.Join(',', features)}",
                $"--text-file={textPath}",
                fontPath);

            Assert.True(exitCode == 0, error);
            var expected = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(lines.Length, expected.Length);

            var differences = lines
                .Select((line, i) => (line, expected: expected[i], actual: Format(shaper.Shape(line, font, options))))
                .Where(static r => r.expected != r.actual)
                .Select(static r => $"'{r.line}': hb-shape {r.expected}, SmartPdf {r.actual}")
                .ToArray();

            Assert.True(
                differences.Length == 0,
                $"{differences.Length} of {lines.Length} lines differ ({string.Join(' ', features)}):\n{string.Join('\n', differences.Take(20))}");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // The format of hb-shape --no-glyph-names; its clusters count code points, and the corpus has no surrogates.
    private static string Format(GlyphRun run) => "[" + string.Join('|', run.Glyphs.Select(static g =>
    {
        var offset = g is { OffsetX: 0, OffsetY: 0 } ? string.Empty : $"@{g.OffsetX},{g.OffsetY}";
        return $"{g.GlyphId}={g.ClusterIndex}{offset}+{g.AdvanceX}";
    })) + "]";

    // Turns the font's GPOS table record into a kern table, so that only legacy kerning is left.
    private static byte[] WithKernTable(byte[] original, TrueTypeFont font, (char Left, char Right, short Value)[] pairs)
    {
        var sorted = pairs
            .Select(p => (Left: font.GetGlyphId(p.Left), Right: font.GetGlyphId(p.Right), p.Value))
            .OrderBy(static p => p.Left)
            .ThenBy(static p => p.Right)
            .ToArray();
        var kern = new List<int> { 0, 1, 0, 14 + (6 * sorted.Length), 1, sorted.Length, 0, 0, 0 };
        kern.AddRange(sorted.SelectMany(static p => new int[] { p.Left, p.Right, p.Value }));
        byte[] table = [.. kern.SelectMany(static v => new[] { (byte)(v >> 8), (byte)v })];

        byte[] data = [.. original, .. new byte[(4 - (original.Length % 4)) % 4], .. table];
        var count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        var records = Enumerable.Range(0, count).Select(i => data.AsSpan(12 + (16 * i), 16).ToArray()).ToList();
        var gpos = records.Single(static r => Encoding.ASCII.GetString(r, 0, 4) == "GPOS");
        "kern"u8.CopyTo(gpos);
        BinaryPrimitives.WriteUInt32BigEndian(gpos.AsSpan(8), (uint)(data.Length - table.Length));
        BinaryPrimitives.WriteUInt32BigEndian(gpos.AsSpan(12), (uint)table.Length);

        // The directory is sorted by tag.
        records.Sort(static (a, b) => a.AsSpan(0, 4).SequenceCompareTo(b.AsSpan(0, 4)));
        for (var i = 0; i < count; i++)
        {
            records[i].CopyTo(data.AsSpan(12 + (16 * i)));
        }

        return data;
    }

    private static CosRevision Document(TrueTypeFont font, string[] lines)
    {
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var fontReference = writer.Reserve();
        var embedded = new EmbeddedFont(font);
        var content = new ContentStreamBuilder();
        var shaper = new OpenTypeTextShaper();

        for (var i = 0; i < lines.Length; i++)
        {
            content.ShowGlyphRun(shaper.Shape(lines[i], font), embedded, "F1", 11, 40, 800 - (24 * i));
        }

        embedded.WriteTo(writer, fontReference);
        var contents = writer.WriteObject(content.ToStream());
        writer.WriteObject(page, new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(595), new CosInteger(842) },
            ["Resources"] = new CosDictionary { ["Font"] = new CosDictionary { ["F1"] = fontReference } },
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
