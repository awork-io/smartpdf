using System.Text;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests;
using SmartPdf.Tests.Fonts;
using Xunit;

namespace SmartPdf.Conformance;

public sealed class BidiConformanceTests
{
    private const string Hebrew = "NotoSansHebrew-Regular.ttf";
    private const string Arabic = "NotoSansArabic-Regular.ttf";

    private static readonly string[] HebrewLines =
    [
        "שלום", "שלום עולם", "בְּרֵאשִׁית בָּרָא אֱלֹהִים", "וַיְהִי־אוֹר", "יְרוּשָׁלַיִם", "(שלום) [עולם] {אב} «גד»",
        "מלך ך ם ן ף ץ", "שָׁלוֹם שֳׂ", "װ ױ ײ", "צה״ל ג׳", "ש\u05BC\u05C1\u05B8", "ש\u05B8\u05C1\u05BC",
        "אֵ֖ת הַשָּׁמַ֖יִם", "לֹֽא׃", "א, ב. ג! ד?",
    ];

    private static readonly string[] ArabicLines =
    [
        "بيت", "السلام عليكم", "مرحبا بالعالم", "مُحَمَّدٌ رَسُولُ", "لا إله إلا الله", "لَا لَأَ لِإِ لُآ", "ٱلْعَرَبِيَّةُ",
        "بِسْمِ ٱللَّهِ ٱلرَّحْمَٰنِ ٱلرَّحِيمِ", "ـبـ تـــم", "پیتزا گچ ژاله", "می\u200Cخواهم", "ب\u200D ب", "(مرحبا) [بكم]",
        "نعم، لا؛ كيف؟", "يَٰٓأَيُّهَا", "ءَأَنتُمْ", "ؤ ئ ة ى", "ہے ھ ڈ ڑ ں",
    ];

    private static readonly (string Font, string Text)[] PlainLines =
    [
        (Hebrew, "שלום עולם"),
        (Hebrew, "ספר גדול מאוד"),
        (Arabic, "مرحبا بكم"),
        (Arabic, "بيت كبير جدا"),
    ];

    private static readonly (string Font, string Text)[] ClusteredLines =
    [
        (Hebrew, "בְּרֵאשִׁית בָּרָא"),
        (Hebrew, "מחיר 42 (כולל) מעמ"),
        (Arabic, "السلام عليكم"),
        (Arabic, "مُحَمَّد لا إله"),
        (Arabic, "مرحبا 2026 بكم"),
    ];

    [ValidatorFact("hb-shape")]
    [Spec("TXT-003/R3")]
    public void Hebrew_MatchesHarfBuzz()
    {
        var letters = Range(0x5D0, 0x5EA);
        string[] points = [.. Range(0x5B0, 0x5BC), .. Range(0x5C1, 0x5C2), "\u05C7", "\u0591", "\u05A3", "\u05BD"];

        AssertMatchesHarfBuzz(Hebrew,
        [
            .. HebrewLines,
            .. from a in letters from b in letters select a + b,
            .. from letter in letters from point in points select letter + point,

            // Two points on one letter, in both orders, and a point on a neighbour.
            .. from first in points from second in points select "ש" + first + second,
            .. from point in points select "א" + point + "ל" + point,
        ]);
    }

    [ValidatorFact("hb-shape")]
    [Spec("TXT-003/R3")]
    public void ArabicJoiningAndLigatures_MatchHarfBuzz()
    {
        string[] letters = [.. Range(0x621, 0x64A), "\u067E", "\u0686", "\u0698", "\u06A9", "\u06AF", "\u06CC", "\u0671"];

        AssertMatchesHarfBuzz(Arabic,
        [
            .. ArabicLines,
            .. from a in letters from b in letters select a + b,
            .. from a in letters from b in letters select "ب" + a + b,
        ]);
    }

    [ValidatorFact("hb-shape")]
    [Spec("TXT-003/R3")]
    public void ArabicMarks_MatchHarfBuzz()
    {
        string[] letters = [.. Range(0x621, 0x63A), .. Range(0x641, 0x64A)];
        string[] marks = [.. Range(0x64B, 0x655), "\u0670"];
        string[] ligatures = ["لا", "لأ", "لإ", "لآ"];

        // A letter that already has a hamza or madda gets no second one: HarfBuzz takes such a letter apart
        // first, which SmartPdf does not do (see Non-Goals).
        var onLetters = from letter in letters
                        from mark in marks
                        where !IsSecondHamza(letter[^1], mark[0])
                        select (letter, mark);

        AssertMatchesHarfBuzz(Arabic,
        [
            .. onLetters.Select(static p => p.letter + p.mark),
            .. onLetters.Select(static p => "ب" + p.letter + p.mark + "ب"),
            .. from first in marks from second in marks select "ب" + first + second,
            .. from first in marks from second in marks from third in marks where first != second select "ب" + first + second + third,

            // Marks on the components of a ligature.
            .. from ligature in ligatures from mark in marks select ligature[..1] + mark + ligature[1..],
            .. from ligature in ligatures
               from mark in marks
               where !IsSecondHamza(ligature[^1], mark[0])
               select "ب" + ligature[..1] + mark + ligature[1..] + mark,
            .. from mark in marks select "ل\u0651" + mark + "ا",
        ]);
    }

    private static bool IsSecondHamza(char letter, char mark) =>
        letter is >= '\u0622' and <= '\u0626' && mark is >= '\u0653' and <= '\u0655';

    [ValidatorFact("qpdf")]
    [Spec("TXT-003/R4")]
    public void HebrewAndArabicDocument_PassesQpdfCheck() =>
        PdfValidators.AssertQpdfClean(Document([.. PlainLines, .. ClusteredLines]));

    [ValidatorFact("pdftotext")]
    [Spec("TXT-003/R4")]
    public void Pdftotext_ReturnsPlainWordsInLogicalOrder() =>
        Assert.Equal(PlainLines.Select(static l => l.Text), Extract(Document(PlainLines)));

    // Poppler orders the characters of a ligature or of a letter with its marks by position and reverses them
    // with the rest of the line, although the /ActualText is in logical order. It also moves spaces at numbers
    // and points. So only the characters themselves are compared here.
    [ValidatorFact("pdftotext")]
    [Spec("TXT-003/R4")]
    public void Pdftotext_ReturnsEveryCharacterOfLigaturesPointsAndNumbers()
    {
        var extracted = Extract(Document(ClusteredLines));

        Assert.Equal(ClusteredLines.Select(static l => Characters(l.Text)), extracted.Select(Characters));

        static string Characters(string line) => string.Concat(line.Where(static c => c != ' ').Order());
    }

    // The lines of the text, without the embedding controls that Poppler puts around right-to-left text.
    private static string[] Extract(CosRevision revision)
    {
        string[] lines = [];
        PdfValidators.WithFile(revision, path =>
        {
            var (exitCode, output, error) = ValidatorToolchain.Run(PdfValidators.Tool("pdftotext"), "-enc", "UTF-8", path, "-");

            Assert.True(exitCode == 0, error);
            Assert.Empty(error);
            lines =
            [
                .. output
                    .Split(['\n', '\f'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(static line => string.Concat(line.Where(static c => c is not ((>= '\u202A' and <= '\u202E') or '\u200E' or '\u200F')))),
            ];
        });
        return lines;
    }

    private static string[] Range(int first, int last) =>
        [.. Enumerable.Range(first, last - first + 1).Select(char.ConvertFromUtf32)];

    private static void AssertMatchesHarfBuzz(string fontName, string[] lines)
    {
        var fontData = TestFonts.Bytes(fontName);
        var font = TestFonts.Parse(fontData);
        var shaper = new OpenTypeTextShaper();
        var options = new ShapingOptions { Direction = TextDirection.RightToLeft };
        var directory = Directory.CreateTempSubdirectory("smartpdf-bidi-");
        try
        {
            var fontPath = Path.Combine(directory.FullName, "font.ttf");
            var textPath = Path.Combine(directory.FullName, "text.txt");
            File.WriteAllBytes(fontPath, fontData);
            File.WriteAllText(textPath, string.Join('\n', lines) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var (exitCode, output, error) = ValidatorToolchain.Run(
                PdfValidators.Tool("hb-shape"), "--no-glyph-names", "--direction=rtl", $"--text-file={textPath}", fontPath);

            Assert.True(exitCode == 0, error);
            var expected = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(lines.Length, expected.Length);

            var differences = lines
                .Select((line, i) => (line, expected: expected[i], actual: Format(shaper.Shape(line, font, options))))
                .Where(static r => r.expected != r.actual)
                .Select(static r => $"'{r.line}' ({string.Join(' ', r.line.Select(static c => $"{(int)c:X4}"))}): hb-shape {r.expected}, SmartPdf {r.actual}")
                .ToArray();

            Assert.True(
                differences.Length == 0,
                $"{differences.Length} of {lines.Length} lines differ ({fontName}):\n{string.Join('\n', differences.Take(20))}");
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

    private static CosRevision Document((string Font, string Text)[] lines)
    {
        var writer = new CosWriter();
        var catalog = writer.Reserve();
        var pages = writer.Reserve();
        var page = writer.Reserve();
        var fonts = lines.Select(static l => l.Font).Distinct().Select((name, i) => (
            name,
            Resource: $"F{i + 1}",
            Reference: writer.Reserve(),
            Embedded: new EmbeddedFont(TestFonts.Parse(TestFonts.Bytes(name))))).ToDictionary(static f => f.name);
        var content = new ContentStreamBuilder();
        var shaper = new OpenTypeTextShaper();

        for (var i = 0; i < lines.Length; i++)
        {
            var font = fonts[lines[i].Font];
            content.ShowGlyphRun(shaper.Shape(lines[i].Text, font.Embedded.Font), font.Embedded, font.Resource, 14, 40, 800 - (32 * i));
        }

        var resources = new CosDictionary();
        foreach (var font in fonts.Values)
        {
            font.Embedded.WriteTo(writer, font.Reference);
            resources[font.Resource] = font.Reference;
        }

        var contents = writer.WriteObject(content.ToStream());
        writer.WriteObject(page, new CosDictionary
        {
            ["Type"] = new CosName("Page"),
            ["Parent"] = pages,
            ["MediaBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(595), new CosInteger(842) },
            ["Resources"] = new CosDictionary { ["Font"] = resources },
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
