using System.Buffers.Binary;
using System.Text;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Text;
using SmartPdf.Tests.Fonts;
using Xunit;
using static SmartPdf.Tests.Text.SyntheticLayout;

namespace SmartPdf.Tests.Text;

public sealed class OpenTypeShaperTests
{
    // Glyphs of the synthetic font: A-Z are 1-26, U+0301 is 27, U+0323 is 28; every advance is 500.
    private const int A = 1, F = 6, I = 9, L = 12, X = 24, Y = 25, Z = 26, Acute = 27, DotBelow = 28;

    private readonly OpenTypeTextShaper _shaper = new();

    [Fact]
    [Spec("TXT-002/R1")]
    public void NotoSans_LayoutTablesListTheirScriptsAndFeatures()
    {
        var tables = TestFonts.NotoSans.LayoutTables;

        Assert.NotNull(tables.Gdef?.GlyphClasses);
        Assert.Null(tables.Kern);
        Assert.Contains("liga", Tags(tables.Gsub!));
        Assert.Contains("kern", Tags(tables.Gpos!));

        static IEnumerable<string> Tags(LayoutTable table) =>
            table.SelectLanguageSystem("latn")!.Features.Select(i => table.Features[i].Tag);
    }

    [Fact]
    [Spec("TXT-002/R1")]
    public void CoverageAndClassDefinitions_ReadBothFormats()
    {
        var list = CoverageTable.Parse(new LayoutReader(Coverage(3, 7, 9)), 0);
        var ranges = CoverageTable.Parse(new LayoutReader(CoverageRanges((3, 5, 0), (9, 9, 3))), 0);
        var classList = ClassDefTable.Parse(new LayoutReader(ClassDef(4, 1, 0, 2)), 0);
        var classRanges = ClassDefTable.Parse(new LayoutReader(ClassRanges((4, 6, 1), (8, 9, 2))), 0);

        Assert.Equal([0, 1, 2, -1], new ushort[] { 3, 7, 9, 4 }.Select(list.IndexOf));
        Assert.Equal([0, 2, 3, -1], new ushort[] { 3, 5, 9, 6 }.Select(ranges.IndexOf));
        Assert.Equal([1, 0, 2, 0], new ushort[] { 4, 5, 6, 7 }.Select(classList.ClassOf));
        Assert.Equal([1, 0, 2, 0], new ushort[] { 6, 7, 9, 3 }.Select(classRanges.ClassOf));
    }

    [Fact]
    [Spec("TXT-002/R1")]
    public void ValueRecords_ReadOnlyTheFieldsOfTheirFormat()
    {
        byte[] data = U16(1, 2, 3, 4, 5);

        Assert.Equal(10, ValueRecord.Size(0x1F));
        Assert.Equal(new ValueRecord(1, 2, 3), ValueRecord.Read(data, 0, 0x17));
        Assert.Equal(new ValueRecord(0, 1, 0), ValueRecord.Read(data, 0, 0x2));
        Assert.Equal(new ValueRecord(0, 0, 2), ValueRecord.Read(data, 2, 0x4));
    }

    [Theory]
    [InlineData("GDEF")]
    [InlineData("GSUB")]
    [InlineData("GPOS")]
    [InlineData("kern")]
    [Spec("TXT-002/R1")]
    public void TruncatedLayoutTables_AreSkipped(string tag)
    {
        var table = tag switch
        {
            "GDEF" => Gdef(ClassRanges((1, 26, 1), (27, 28, 3)), ClassDef(27, 1, 2), Coverage(27)),
            "GSUB" => Table([("liga", [0])], [Lookup(4, 0, Ligatures(Coverage(F), [(Z, [I])]))]),
            "GPOS" => Table([("kern", [0])], [Lookup(2, 0, ClassPairs(Coverage(A), ClassDef(A, 1), ClassDef(A, 1), [[0, 0], [0, -80]]))]),
            _ => Kern((A, A, -80)),
        };

        for (var length = 0; length < table.Length; length++)
        {
            var font = Font((tag, table[..length]));

            var run = _shaper.Shape("FIAA\u0301", font);

            Assert.InRange(run.Glyphs.Count, 4, 5);
        }
    }

    [Fact]
    [Spec("TXT-002/R1")]
    public void CorruptedLayoutTables_NeverThrow()
    {
        var original = TestFonts.Bytes("NotoSans-Regular.ttf");
        var tables = new[] { Record(original, "GDEF"), Record(original, "GSUB"), Record(original, "GPOS") };
        var random = new Random(20261224);

        for (var round = 0; round < 600; round++)
        {
            var data = (byte[])original.Clone();
            var (_, offset, length) = tables[round % tables.Length];

            // Half of the rounds damage the headers and lists at the start, the rest anywhere in the table.
            var span = round % 2 == 0 ? Math.Min(length, 600) : length;
            for (var change = 0; change < 8; change++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(offset + random.Next(span - 1)), (ushort)random.Next(0x10000));
            }

            var run = _shaper.Shape("AVATAR office i\u0301 To.", TestFonts.Parse(data));

            Assert.NotEmpty(run.Glyphs);
        }
    }

    [Fact]
    [Spec("TXT-002/R1")]
    public void OffsetsThatRepeatData_AreLimited()
    {
        // 4000 lookups that all point at one lookup with 1000 subtable offsets.
        byte[] lookup = [.. U16(1, 0, 1000), .. new byte[2000]];
        byte[] lookupList = [.. U16(4000), .. Enumerable.Repeat(U16(8002), 4000).SelectMany(static b => b), .. lookup];
        byte[] table = [.. U16(1, 0, 10, 12, 14), .. U16(0), .. U16(0), .. lookupList];

        Assert.Null(Font(("GSUB", table)).LayoutTables.Gsub);
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void SingleSubstitution_UsesDeltaAndListFormats()
    {
        var font = Font(("GSUB", Table(
            [("ccmp", [0, 1])],
            [
                Lookup(1, 0, SingleSubstitutionDelta(Coverage(A), X - A)),
                Lookup(1, 0, SingleSubstitutionList(Coverage(F, I), Y, Z)),
            ])));

        Assert.Equal([X, Y, Z, L], Glyphs(_shaper.Shape("AFIL", font)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void Ligatures_TakeTheFirstMatchAndMergeClusters()
    {
        var font = Font(("GSUB", Table(
            [("liga", [0])],
            [Lookup(4, 0, Ligatures(Coverage(F), [(X, [F, I]), (Y, [F]), (Z, [I])]))])));

        var run = _shaper.Shape("AFFIFIFFA", font);

        Assert.Equal("[1=0+500|24=1+500|26=4+500|25=6+500|1=8+500]", ShapedRunText.Of(run));
        Assert.Equal("FFI", run.GetClusterText(1));
        Assert.Equal("FI", run.GetClusterText(4));
    }

    [Theory]
    [InlineData(0x0008, null)] // IgnoreMarks
    [InlineData(0x0010, 0)] // a mark filtering set without the acute
    [InlineData(0x0200, null)] // only marks of attachment class 2
    [Spec("TXT-002/R2")]
    public void Ligatures_KeepSkippedMarksInTheirCluster(int flags, int? markFilteringSet)
    {
        var ligature = Ligatures(Coverage(F), [(Z, [I])]);
        var font = Font(
            ("GDEF", Gdef(ClassRanges((1, 26, 1), (Acute, DotBelow, 3)), ClassDef(Acute, 1, 2), Coverage(DotBelow))),
            ("GSUB", Table([("liga", [0])], [Lookup(4, flags, markFilteringSet, ligature)])));

        var run = _shaper.Shape("AF\u0301IA", font);

        // GDEF marks also lose their advance.
        Assert.Equal("[1=0+500|26=1+500|27=1+0|1=4+500]", ShapedRunText.Of(run));
        Assert.Equal("F\u0301I", run.GetClusterText(1));
    }

    [Theory]
    [InlineData(0x0000, null)]
    [InlineData(0x0010, 0)] // the acute is in the set
    [InlineData(0x0100, null)] // the acute has attachment class 1
    [Spec("TXT-002/R2")]
    public void Ligatures_DoNotJumpOverMarksTheLookupSees(int flags, int? markFilteringSet)
    {
        var ligature = Ligatures(Coverage(F), [(Z, [I])]);
        var font = Font(
            ("GDEF", Gdef(ClassRanges((1, 26, 1), (Acute, DotBelow, 3)), ClassDef(Acute, 1, 2), Coverage(Acute))),
            ("GSUB", Table([("liga", [0])], [Lookup(4, flags, markFilteringSet, ligature)])));

        Assert.Equal([F, Acute, I], Glyphs(_shaper.Shape("F\u0301I", font)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void Lookups_SkipBaseGlyphsAndLigaturesAsTheirFlagsSay()
    {
        var gdef = Gdef(ClassRanges((A, A, 1), (L, L, 2)));
        var pairs = GlyphPairs(Coverage(F), 0x4, 0, [[I, -100]]);

        var ignoreBases = Font(("GDEF", gdef), ("GPOS", Table([("kern", [0])], [Lookup(2, 0x2, pairs)])));
        var ignoreLigatures = Font(("GDEF", gdef), ("GPOS", Table([("kern", [0])], [Lookup(2, 0x4, pairs)])));

        Assert.Equal("[6=0+400|1=1+500|9=2+500]", ShapedRunText.Of(_shaper.Shape("FAI", ignoreBases)));
        Assert.Equal("[6=0+400|12=1+500|9=2+500]", ShapedRunText.Of(_shaper.Shape("FLI", ignoreLigatures)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void ExtensionLookups_AreFollowed()
    {
        var font = Font(
            ("GSUB", Table([("liga", [0])], [Lookup(7, 0, Extension(4, Ligatures(Coverage(F), [(Z, [I])])))])),
            ("GPOS", Table([("kern", [0])], [Lookup(9, 0, Extension(2, GlyphPairs(Coverage(A), 0x4, 0, [[Z, -70]])))])));

        Assert.Equal("[1=0+430|26=1+500]", ShapedRunText.Of(_shaper.Shape("AFI", font)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void SinglePositions_MoveAndWidenGlyphs()
    {
        var font = Font(("GPOS", Table(
            [("dist", [0, 1])],
            [
                Lookup(1, 0, SinglePosition(Coverage(A), 0x7, 10, -20, 30)),
                Lookup(1, 0, SinglePositions(Coverage(F, I), 0x4, 2, 40, -50)),
            ])));

        Assert.Equal("[1=0@10,-20+530|6=1+540|9=2+450]", ShapedRunText.Of(_shaper.Shape("AFI", font)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void GlyphPairs_AdjustBothGlyphsAndThenMoveOn()
    {
        var first = Font(("GPOS", Table(
            [("kern", [0])], [Lookup(2, 0, GlyphPairs(Coverage(A), 0x4, 0, [[A, -100]]))])));
        var both = Font(("GPOS", Table(
            [("kern", [0])], [Lookup(2, 0, GlyphPairs(Coverage(A), 0x4, 0x5, [[A, -100, 7, 20]]))])));

        // With only a first value, the second glyph starts the next pair.
        Assert.Equal("[1=0+400|1=1+400|1=2+500]", ShapedRunText.Of(_shaper.Shape("AAA", first)));
        Assert.Equal("[1=0+400|1=1@7,0+520|1=2+500]", ShapedRunText.Of(_shaper.Shape("AAA", both)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void ClassPairs_FollowExceptionsInEarlierSubtables()
    {
        var exceptions = GlyphPairs(Coverage(A), 0x4, 0, [[F, -10]]);
        var classes = ClassPairs(Coverage(A, I), ClassDef(I, 1), ClassDef(F, 1), [[0, -20], [0, -30]]);
        var font = Font(("GPOS", Table([("kern", [0])], [Lookup(2, 0, exceptions, classes)])));

        Assert.Equal("[1=0+490|6=1+500|1=2+500|12=3+500|9=4+470|6=5+500]", ShapedRunText.Of(_shaper.Shape("AFALIF", font)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void KernTable_AppliesOnlyWithoutPositioningKern()
    {
        var kern = ("kern", Kern((A, F, -81)));
        var legacy = Font(kern);
        var dist = Font(kern, ("GPOS", Table([("dist", [0])], [Lookup(1, 0, SinglePosition(Coverage(I), 0x4, 5))])));
        var modern = Font(kern, ("GPOS", Table([("kern", [0])], [Lookup(2, 0, GlyphPairs(Coverage(L), 0x4, 0, [[L, -1]]))])));

        // HarfBuzz splits the value: half widens the first glyph, the rest moves the second.
        Assert.Equal("[1=0+459|6=1@-40,0+460]", ShapedRunText.Of(_shaper.Shape("AF", legacy)));
        Assert.Equal("[1=0+459|6=1@-40,0+460]", ShapedRunText.Of(_shaper.Shape("AF", dist)));
        Assert.Equal("[1=0+500|6=1+500]", ShapedRunText.Of(_shaper.Shape("AF", modern)));
        Assert.Equal("[1=0+500|6=1+500]", ShapedRunText.Of(_shaper.Shape("AF", legacy, Features("-kern"))));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void Features_CanBeTurnedOnAndOff()
    {
        var font = Font(("GSUB", Table(
            [("liga", [0]), ("salt", [1])],
            [
                Lookup(4, 0, Ligatures(Coverage(F), [(Z, [I])])),
                Lookup(1, 0, SingleSubstitutionDelta(Coverage(A), X - A)),
            ])));

        Assert.Equal([A, Z], Glyphs(_shaper.Shape("AFI", font)));
        Assert.Equal([X, Z], Glyphs(_shaper.Shape("AFI", font, Features("salt"))));
        Assert.Equal([X, F, I], Glyphs(_shaper.Shape("AFI", font, Features("+salt", "-liga"))));
        Assert.Equal([X, F, I], Glyphs(_shaper.Shape("AFI", font, Features("salt=1", "liga=0"))));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void Scripts_FallBackToTheDefaultAndKeepRequiredFeatures()
    {
        byte[][] lookups = [Lookup(1, 0, SingleSubstitutionDelta(Coverage(A), X - A))];
        var required = Font(("GSUB", Table([("zzzz", [0])], lookups, requiredFeature: 0)));
        var latin = Font(("GSUB", Table([("ccmp", [0])], lookups, script: "latn")));
        var greek = Font(("GSUB", Table([("ccmp", [0])], lookups, script: "grek")));

        Assert.Equal([X], Glyphs(_shaper.Shape("A", required)));
        Assert.Equal([X], Glyphs(_shaper.Shape("A", latin, new ShapingOptions { Script = "Cyrl" })));
        Assert.Equal([A], Glyphs(_shaper.Shape("A", greek)));
        Assert.Equal([X], Glyphs(_shaper.Shape("A", greek, new ShapingOptions { Script = "Grek" })));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void SubstitutionsOutsideTheFont_AreIgnored()
    {
        var font = Font(("GSUB", Table(
            [("liga", [0, 1])],
            [
                Lookup(1, 0, SingleSubstitutionList(Coverage(A), 999)),
                Lookup(4, 0, Ligatures(Coverage(F), [(999, [I])])),
            ])));

        Assert.Equal([A, F, I], Glyphs(_shaper.Shape("AFI", font)));
    }

    [Fact]
    [Spec("TXT-002/R2")]
    public void NotoSans_ClustersKeepTheTextOfLigaturesAndMarks()
    {
        var run = _shaper.Shape("office e\u0301", TestFonts.NotoSans);

        Assert.Equal([0, 1, 4, 5, 6, 7, 7], run.Glyphs.Select(static g => g.ClusterIndex));
        Assert.Equal("ffi", run.GetClusterText(1));
        Assert.Equal("e\u0301", run.GetClusterText(7));
        Assert.Equal(0, run.Glyphs[^1].AdvanceX);
        Assert.Empty(_shaper.Shape(string.Empty, TestFonts.NotoSans).Glyphs);
    }

    [Theory]
    [InlineData("AVATAR", "[36=0+599|57=1+560|36=2+569|55=3+486|36=4+639|53=5+622]")]
    [InlineData("To", "[55=0+486|82=1+605]")]
    [InlineData("Wave", "[58=0+910|68=1+561|89=2+508|72=3+564]")]
    [InlineData("LT", "[47=0+504|55=1+556]")]
    [InlineData("fi fl", "[1652=0+602|3=2+260|1653=3+602]")]
    [InlineData("office", "[82=0+605|1654=1+946|70=4+480|72=5+564]")]
    [InlineData("waffle", "[90=0+786|68=1+561|1655=2+946|72=5+564]")]
    [Spec("TXT-002/R3")]
    public void NotoSans_MatchesHarfBuzz(string text, string expected) =>
        // The expected values come from hb-shape 8.3.0; ShapingConformanceTests compares a larger corpus live.
        Assert.Equal(expected, ShapedRunText.Of(_shaper.Shape(text, TestFonts.NotoSans)));

    private static ShapingOptions Features(params string[] features) => new() { Features = features };

    private static int[] Glyphs(GlyphRun run) => [.. run.Glyphs.Select(static g => (int)g.GlyphId)];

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

    private static (string Tag, int Offset, int Length) Record(byte[] font, string tag)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        for (var i = 0; i < count; i++)
        {
            var record = font.AsSpan(12 + (16 * i), 16);
            if (Encoding.ASCII.GetString(record[..4]) == tag)
            {
                return (tag, (int)BinaryPrimitives.ReadUInt32BigEndian(record[8..]), (int)BinaryPrimitives.ReadUInt32BigEndian(record[12..]));
            }
        }

        throw new InvalidOperationException($"No '{tag}' table.");
    }
}
