using System.Buffers.Binary;
using System.Text;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;
using Xunit;
using static SmartPdf.Tests.Text.SyntheticLayout;

namespace SmartPdf.Tests.Text;

public sealed class RtlShapingTests
{
    // Glyphs of the synthetic font: A-Z are 1-26, U+0301 is 27, U+0323 is 28; every advance is 500.
    private const int A = 1, F = 6, I = 9, Z = 26, Acute = 27, DotBelow = 28;

    private static readonly TrueTypeFont Hebrew = TestFonts.Parse(TestFonts.Bytes("NotoSansHebrew-Regular.ttf"));
    private static readonly TrueTypeFont Arabic = TestFonts.Parse(TestFonts.Bytes("NotoSansArabic-Regular.ttf"));

    private readonly OpenTypeTextShaper _shaper = new();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [Spec("TXT-003/R2")]
    public void Anchors_ReadAllThreeFormats(int format)
    {
        var anchor = Core.Fonts.Anchor.Parse(new LayoutReader(SyntheticLayout.Anchor(-12, 700, format)), 0);

        Assert.Equal(new Core.Fonts.Anchor(-12, 700), anchor);
    }

    [Fact]
    [Spec("TXT-003/R2")]
    public void MarkToBase_PutsTheMarkAnchorOnTheBaseAnchor()
    {
        var font = MarkFont(("mark", 4, MarkToBase(
            Coverage(Acute, DotBelow),
            Coverage(A),
            [(0, SyntheticLayout.Anchor(100, 10)), (1, SyntheticLayout.Anchor(50, 0))],
            [[SyntheticLayout.Anchor(250, 700), SyntheticLayout.Anchor(300, -20)]])));

        // Both marks attach to the base, also the second one behind the first. The mark below comes first
        // (canonical order), whatever order the text has.
        Assert.Equal("[1=0+500|28=0@-250,-20+0|27=0@-350,690+0]", ShapedRunText.Of(_shaper.Shape("A\u0301\u0323", font)));

        // Right to left the mark is drawn before its base, so the advance of the base does not count.
        var rtl = new ShapingOptions { Direction = TextDirection.RightToLeft };
        Assert.Equal("[27=0@150,690+0|1=0+500]", ShapedRunText.Of(_shaper.Shape("A\u0301", font, rtl)));
    }

    [Fact]
    [Spec("TXT-003/R2")]
    public void MarkToBase_WithoutAnAnchorLeavesTheMarkAlone()
    {
        var font = MarkFont(("mark", 4, MarkToBase(Coverage(Acute), Coverage(A), [(0, SyntheticLayout.Anchor(1, 1))], [[null]])));

        Assert.Equal("[1=0+500|27=0+0]", ShapedRunText.Of(_shaper.Shape("A\u0301", font)));
    }

    [Fact]
    [Spec("TXT-003/R2")]
    public void MarkToMark_StacksOnThePreviousMark()
    {
        var font = MarkFont(
            ("mark", 4, MarkToBase(Coverage(Acute), Coverage(A), [(0, SyntheticLayout.Anchor(100, 0))], [[SyntheticLayout.Anchor(250, 700)]])),
            ("mkmk", 6, MarkToBase(Coverage(Acute), Coverage(Acute), [(0, SyntheticLayout.Anchor(100, 0))], [[SyntheticLayout.Anchor(110, 180)]])));

        Assert.Equal("[1=0+500|27=0@-350,700+0|27=0@-340,880+0]", ShapedRunText.Of(_shaper.Shape("A\u0301\u0301", font)));
    }

    [Fact]
    [Spec("TXT-003/R2")]
    public void MarkToLigature_UsesTheComponentTheMarkFollowed()
    {
        var gpos = Table(
            [("mark", [0])],
            [Lookup(5, 0, MarkToLigature(
                Coverage(Acute),
                Coverage(Z),
                [(0, SyntheticLayout.Anchor(0, 0))],
                [[[SyntheticLayout.Anchor(100, 600)], [SyntheticLayout.Anchor(400, 650)]]]))]);
        var font = Font(
            ("GDEF", MarkClasses()),
            ("GSUB", Table([("liga", [0])], [Lookup(4, 0x8, Ligatures(Coverage(F), [(Z, [I])]))])),
            ("GPOS", gpos));

        var run = _shaper.Shape("F\u0301I\u0301", font);

        Assert.Equal("[26=0+500|27=0@-400,600+0|27=0@-100,650+0]", ShapedRunText.Of(run));
    }

    [Fact]
    [Spec("TXT-003/R2")]
    public void ThousandsOfMarks_AreAttachedToTheirBase()
    {
        var font = MarkFont(("mark", 4, MarkToBase(
            Coverage(Acute), Coverage(A), [(0, SyntheticLayout.Anchor(0, 0))], [[SyntheticLayout.Anchor(250, 700)]])));

        var run = _shaper.Shape("A" + new string('\u0301', 50_000), font);

        Assert.Equal(new ShapedGlyph(Acute, 0, -250, 700, 0), run.Glyphs[^1]);
    }

    [Fact]
    [Spec("TXT-003/R2")]
    public void TruncatedOrCorruptedMarkTables_NeverThrow()
    {
        var gpos = Table(
            [("mark", [0, 1])],
            [
                Lookup(4, 0, MarkToBase(Coverage(Acute), Coverage(A), [(0, SyntheticLayout.Anchor(1, 2))], [[SyntheticLayout.Anchor(3, 4)]])),
                Lookup(5, 0, MarkToLigature(Coverage(Acute), Coverage(Z), [(0, SyntheticLayout.Anchor(1, 2))], [[[SyntheticLayout.Anchor(3, 4)]]])),
            ]);
        for (var length = 0; length < gpos.Length; length++)
        {
            Assert.NotEmpty(_shaper.Shape("AZ\u0301", MarkFontWith(gpos[..length])).Glyphs);
        }

        var original = TestFonts.Bytes("NotoSansArabic-Regular.ttf");
        var random = new Random(20261224);
        var (offset, size) = TableRecord(original, "GPOS");
        for (var round = 0; round < 400; round++)
        {
            var data = (byte[])original.Clone();
            for (var change = 0; change < 8; change++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(offset + random.Next(size - 1)), (ushort)random.Next(0x10000));
            }

            Assert.NotEmpty(_shaper.Shape("مُحَمَّد لَا", TestFonts.Parse(data)).Glyphs);
        }
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void ChainedContexts_ApplyTheirLookupsOnlyInContext()
    {
        // Lookup 1 turns F into Z, lookup 2 moves I; the context applies them to "F I" between A and A.
        var font = Font(
            ("GSUB", Table(
                [("calt", [0])],
                [
                    Lookup(6, 0, ChainContext([Coverage(A)], [Coverage(F), Coverage(I)], [Coverage(A)], (0, 1))),
                    Lookup(1, 0, SingleSubstitutionList(Coverage(F), Z)),
                ])),
            ("GPOS", Table(
                [("kern", [0])],
                [
                    Lookup(8, 0, ChainContext([Coverage(A)], [Coverage(I)], [], (0, 1))),
                    Lookup(1, 0, SinglePosition(Coverage(I), 0x4, -40)),
                ])));

        Assert.Equal("[1=0+500|26=1+500|9=2+500|1=3+500]", ShapedRunText.Of(_shaper.Shape("AFIA", font)));
        Assert.Equal("[6=0+500|9=1+500|1=2+500]", ShapedRunText.Of(_shaper.Shape("FIA", font)));
        Assert.Equal("[1=0+500|9=1+460]", ShapedRunText.Of(_shaper.Shape("AI", font)));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void ContextsThatApplyThemselves_Stop()
    {
        var context = ChainContext([], [Coverage(A)], [], [.. Enumerable.Repeat((0, 0), 40)]);
        var font = Font(("GSUB", Table([("calt", [0])], [Lookup(6, 0, context)])));

        Assert.Equal(1000, _shaper.Shape(new string('A', 1000), font).Glyphs.Count);
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void TruncatedContextTables_NeverThrow()
    {
        var gsub = Table(
            [("calt", [0])],
            [Lookup(6, 0, ChainContext([Coverage(A)], [Coverage(F)], [Coverage(A)], (0, 1))), Lookup(1, 0, SingleSubstitutionList(Coverage(F), Z))]);

        for (var length = 0; length < gsub.Length; length++)
        {
            Assert.Equal(3, _shaper.Shape("AFA", Font(("GSUB", gsub[..length]))).Glyphs.Count);
        }
    }

    [Theory]
    [InlineData("\u0627\u0654", "\u0623")]
    [InlineData("\u0648\u0654", "\u0624")]
    [InlineData("\u064A\u0654", "\u0626")]
    [InlineData("\u0627\u0653", "\u0622")]
    [Spec("TXT-003/R3")]
    public void Arabic_LettersWithHamzaOrMaddaAreComposed(string parts, string letter)
    {
        var run = _shaper.Shape(parts, Arabic);

        Assert.Equal(_shaper.Shape(letter, Arabic).Glyphs, run.Glyphs);
        Assert.Equal(parts, run.GetClusterText(0));
    }

    [Theory]
    [InlineData("بيت", "IMF")]
    [InlineData("دار", "SSS")]
    [InlineData("بَب", "I-F")]
    [InlineData("سلام", "IMFS")]
    [InlineData("ب\u200Cب", "S-S")]
    [InlineData("ب\u200D", "I-")]
    [InlineData("\u0640ب", "-F")]
    [InlineData("ءب", "-S")]
    [Spec("TXT-003/R3")]
    public void ArabicJoining_ChoosesTheFormOfEveryLetter(string text, string expected)
    {
        var forms = ArabicJoining.Forms([.. text.EnumerateRunes().Select(static r => r.Value)]);

        // S isolated, I initial, M medial, F final.
        Assert.Equal(expected, string.Concat(forms.Select(static f => "-SIMF"[(int)f])));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void Arabic_UsesPositionalFormsUnlessTheFeaturesAreOff()
    {
        var letters = "تيب".Select(c => Arabic.GetGlyphId(c)).ToArray();

        var joined = _shaper.Shape("بيت", Arabic);
        var apart = _shaper.Shape("بيت", Arabic, new ShapingOptions { Features = ["-init", "-medi", "-fina"] });

        Assert.Equal(letters, apart.Glyphs.Select(static g => g.GlyphId));
        Assert.Equal([2, 1, 0], joined.Glyphs.Select(static g => g.ClusterIndex));
        Assert.All(joined.Glyphs.Select(static g => g.GlyphId).Zip(letters), static p => Assert.NotEqual(p.First, p.Second));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void Arabic_LamAlefBecomesOneLigature()
    {
        var run = _shaper.Shape("لا", Arabic);

        Assert.Single(run.Glyphs);
        Assert.Equal("لا", run.GetClusterText(0));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void RightToLeftText_IsReturnedInVisualOrder()
    {
        var run = _shaper.Shape("שלום", Hebrew);

        Assert.Equal("םולש".Select(c => Hebrew.GetGlyphId(c)), run.Glyphs.Select(static g => g.GlyphId));
        Assert.Equal([3, 2, 1, 0], run.Glyphs.Select(static g => g.ClusterIndex));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void ExplicitDirection_ShapesOneRunThatWay()
    {
        var ltr = _shaper.Shape("שלום", Hebrew, new ShapingOptions { Direction = TextDirection.LeftToRight });

        Assert.Equal([0, 1, 2, 3], ltr.Glyphs.Select(static g => g.ClusterIndex));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void MixedText_IsReorderedByTheBidiAlgorithm()
    {
        var run = _shaper.Shape("abc אבג 12", Hebrew);

        Assert.Equal([0, 1, 2, 3, 8, 9, 7, 6, 5, 4], run.Glyphs.Select(static g => g.ClusterIndex));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void Brackets_AreMirroredInRightToLeftText()
    {
        var run = _shaper.Shape("(א)", Hebrew);

        Assert.Equal("(א)".Select(c => Hebrew.GetGlyphId(c)), run.Glyphs.Select(static g => g.GlyphId));
        Assert.Equal([2, 1, 0], run.Glyphs.Select(static g => g.ClusterIndex));
    }

    [Fact]
    [Spec("TXT-003/R3")]
    public void HebrewPoints_SitOnTheirLetterAndTakeNoSpace()
    {
        var run = _shaper.Shape("שָׁ", Hebrew);

        Assert.Equal(3, run.Glyphs.Count);
        Assert.All(run.Glyphs.Take(2), static g => Assert.Equal(0, g.AdvanceX));
        Assert.All(run.Glyphs.Take(2), static g => Assert.NotEqual(0, g.OffsetX));
        Assert.Equal(Hebrew.GetGlyphId('ש'), run.Glyphs[2].GlyphId);
    }

    [Theory]
    [InlineData("ב\u05B0\u05BC", "ב\u05BC\u05B0")]
    [InlineData("ש\u05B8\u05C1", "ש\u05C1\u05B8")]
    [InlineData("ب\u064E\u0651", "ب\u0651\u064E")]
    [Spec("TXT-003/R3")]
    public void MarkOrder_DoesNotChangeTheResult(string one, string other)
    {
        var font = one[0] > 0x600 ? Arabic : Hebrew;

        Assert.Equal(ShapedRunText.Of(_shaper.Shape(one, font)), ShapedRunText.Of(_shaper.Shape(other, font)));
    }

    [Theory]
    [InlineData('\u200C')]
    [InlineData('\u200F')]
    [InlineData('\u2067')]
    [Spec("TXT-003/R3")]
    public void JoinersAndBidiControls_AreInvisible(char control)
    {
        var run = _shaper.Shape($"ب{control}ب", Arabic);

        var glyph = Assert.Single(run.Glyphs, g => g.ClusterIndex == 1);
        Assert.Equal((Arabic.GetGlyphId(' '), 0, 0), (glyph.GlyphId, glyph.AdvanceX, glyph.OffsetX));
    }

    private static byte[] MarkClasses() => Gdef(ClassRanges((1, 26, 1), (Acute, DotBelow, 3)));

    private static TrueTypeFont MarkFont(params (string Tag, int Type, byte[] Subtable)[] lookups) => MarkFontWith(Table(
        [.. lookups.Select(static (l, i) => (l.Tag, new[] { i }))],
        [.. lookups.Select(static l => Lookup(l.Type, 0, l.Subtable))]));

    private static TrueTypeFont MarkFontWith(byte[] gpos) => Font(("GDEF", MarkClasses()), ("GPOS", gpos));

    private static TrueTypeFont Font(params (string Tag, byte[] Data)[] tables)
    {
        var font = new SyntheticFont
        {
            Cmap = SyntheticFont.CmapTable((3, 1, SyntheticFont.CmapFormat4(('A', 'Z', A), (0x301, 0x301, Acute), (0x323, 0x323, DotBelow)))),
        };
        for (var i = A; i <= DotBelow; i++)
        {
            font.Glyphs.Add(SyntheticFont.SimpleGlyph(0, 0, 400, 700));
        }

        foreach (var (tag, data) in tables)
        {
            font.Extra[tag] = data;
        }

        return TestFonts.Parse(font.Build());
    }

    private static (int Offset, int Length) TableRecord(byte[] font, string tag)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        for (var i = 0; i < count; i++)
        {
            var record = font.AsSpan(12 + (16 * i), 16);
            if (Encoding.ASCII.GetString(record[..4]) == tag)
            {
                return ((int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]), (int)BinaryPrimitives.ReadUInt32BigEndian(record[12..]));
            }
        }

        throw new InvalidOperationException($"No '{tag}' table.");
    }
}
