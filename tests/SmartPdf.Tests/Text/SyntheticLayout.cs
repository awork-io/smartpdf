using System.Text;

namespace SmartPdf.Tests.Text;

/// <summary>Builds small OpenType layout tables. Offsets inside each block are relative to its start.</summary>
internal static class SyntheticLayout
{
    /// <summary>A <c>GSUB</c> or <c>GPOS</c> table with one script whose default language system has every feature.</summary>
    internal static byte[] Table(
        (string Tag, int[] Lookups)[] features, byte[][] lookups, string script = "DFLT", int requiredFeature = 0xFFFF)
    {
        var optional = Enumerable.Range(0, features.Length).Where(i => i != requiredFeature).ToArray();
        byte[] languageSystem = [.. U16(0, requiredFeature, optional.Length), .. U16(optional)];
        byte[] scriptList = [.. U16(1), .. Encoding.ASCII.GetBytes(script), .. U16(8), .. U16(4, 0), .. languageSystem];

        var featureTables = features.Select(static f => (byte[])[.. U16(0, f.Lookups.Length), .. U16(f.Lookups)]).ToArray();
        var featureList = new List<byte>(U16(features.Length));
        var offset = 2 + (6 * features.Length);
        for (var i = 0; i < features.Length; i++)
        {
            featureList.AddRange(Encoding.ASCII.GetBytes(features[i].Tag));
            featureList.AddRange(U16(offset));
            offset += featureTables[i].Length;
        }

        featureList.AddRange(featureTables.SelectMany(static f => f));

        return
        [
            .. U16(1, 0, 10, 10 + scriptList.Length, 10 + scriptList.Length + featureList.Count),
            .. scriptList,
            .. featureList,
            .. Offsets(0, lookups),
        ];
    }

    internal static byte[] Lookup(int type, int flags, params byte[][] subtables) => Lookup(type, flags, null, subtables);

    internal static byte[] Lookup(int type, int flags, int? markFilteringSet, params byte[][] subtables)
    {
        var offset = 6 + (2 * subtables.Length) + (markFilteringSet is null ? 0 : 2);
        var header = new List<byte>(U16(type, flags, subtables.Length));
        foreach (var subtable in subtables)
        {
            header.AddRange(U16(offset));
            offset += subtable.Length;
        }

        if (markFilteringSet is { } set)
        {
            header.AddRange(U16(set));
        }

        return [.. header, .. subtables.SelectMany(static s => s)];
    }

    internal static byte[] Coverage(params int[] glyphs) => [.. U16(1, glyphs.Length), .. U16(glyphs)];

    internal static byte[] CoverageRanges(params (int Start, int End, int Index)[] ranges) =>
        [.. U16(2, ranges.Length), .. ranges.SelectMany(static r => U16(r.Start, r.End, r.Index))];

    internal static byte[] ClassDef(int firstGlyph, params int[] classes) =>
        [.. U16(1, firstGlyph, classes.Length), .. U16(classes)];

    internal static byte[] ClassRanges(params (int Start, int End, int Class)[] ranges) =>
        [.. U16(2, ranges.Length), .. ranges.SelectMany(static r => U16(r.Start, r.End, r.Class))];

    internal static byte[] SingleSubstitutionDelta(byte[] coverage, int delta) => [.. U16(1, 6, delta), .. coverage];

    internal static byte[] SingleSubstitutionList(byte[] coverage, params int[] substitutes) =>
        [.. U16(2, 6 + (2 * substitutes.Length), substitutes.Length), .. U16(substitutes), .. coverage];

    /// <summary>One ligature set per first glyph, in coverage order.</summary>
    internal static byte[] Ligatures(byte[] coverage, params (int Ligature, int[] Components)[][] sets)
    {
        var blocks = sets
            .Select(static set => Offsets(0, [.. set.Select(static l => (byte[])[.. U16(l.Ligature, l.Components.Length + 1), .. U16(l.Components)])]))
            .ToArray();
        var list = Offsets(4, blocks);
        return [.. U16(1, 4 + list.Length), .. list, .. coverage];
    }

    internal static byte[] Extension(int type, byte[] subtable) => [.. U16(1, type, 0, 8), .. subtable];

    internal static byte[] SinglePosition(byte[] coverage, int valueFormat, params int[] value) =>
        [.. U16(1, 6 + (2 * value.Length), valueFormat), .. U16(value), .. coverage];

    internal static byte[] SinglePositions(byte[] coverage, int valueFormat, int count, params int[] values) =>
        [.. U16(2, 8 + (2 * values.Length), valueFormat, count), .. U16(values), .. coverage];

    /// <summary>One pair set per first glyph; each record is the second glyph followed by both values.</summary>
    internal static byte[] GlyphPairs(byte[] coverage, int firstFormat, int secondFormat, params int[][][] sets)
    {
        var blocks = sets.Select(static set => (byte[])[.. U16(set.Length), .. set.SelectMany(static r => U16(r))]).ToArray();
        var headerLength = 10 + (2 * blocks.Length);
        var header = new List<byte>(U16(1, headerLength + blocks.Sum(static b => b.Length), firstFormat, secondFormat, blocks.Length));
        var offset = headerLength;
        foreach (var block in blocks)
        {
            header.AddRange(U16(offset));
            offset += block.Length;
        }

        return [.. header, .. blocks.SelectMany(static b => b), .. coverage];
    }

    /// <summary>Class pairs with an x advance for the first glyph, row by first class.</summary>
    internal static byte[] ClassPairs(byte[] coverage, byte[] firstClasses, byte[] secondClasses, int[][] advances)
    {
        var records = advances.SelectMany(static row => U16(row)).ToArray();
        var coverageOffset = 16 + records.Length;
        var firstOffset = coverageOffset + coverage.Length;
        return
        [
            .. U16(2, coverageOffset, 4, 0, firstOffset, firstOffset + firstClasses.Length, advances.Length, advances[0].Length),
            .. records, .. coverage, .. firstClasses, .. secondClasses,
        ];
    }

    internal static byte[] Gdef(byte[] glyphClasses, byte[]? markAttachClasses = null, params byte[][] markGlyphSets)
    {
        const int HeaderLength = 14;
        var attachOffset = markAttachClasses is null ? 0 : HeaderLength + glyphClasses.Length;
        var setsOffset = HeaderLength + glyphClasses.Length + (markAttachClasses?.Length ?? 0);
        var offset = 4 + (4 * markGlyphSets.Length);
        var sets = new List<byte>(U16(1, markGlyphSets.Length));
        foreach (var set in markGlyphSets)
        {
            sets.AddRange(U16(offset >> 16, offset));
            offset += set.Length;
        }

        sets.AddRange(markGlyphSets.SelectMany(static s => s));
        return
        [
            .. U16(1, 2, HeaderLength, 0, 0, attachOffset, markGlyphSets.Length == 0 ? 0 : setsOffset),
            .. glyphClasses, .. markAttachClasses ?? [], .. sets,
        ];
    }

    internal static byte[] Kern(params (int Left, int Right, int Value)[] pairs) =>
    [
        .. U16(0, 1, 0, 14 + (6 * pairs.Length), 1, pairs.Length, 0, 0, 0),
        .. pairs.SelectMany(static p => U16(p.Left, p.Right, p.Value)),
    ];

    /// <summary>An anchor table; format 2 adds a contour point and format 3 two device table offsets.</summary>
    internal static byte[] Anchor(int x, int y, int format = 1) =>
        [.. U16(format, x, y), .. format switch { 2 => U16(7), 3 => U16(0, 0), _ => [] }];

    /// <summary>
    /// Mark-to-base or mark-to-mark attachment: one (class, anchor) per mark, and per target one anchor per
    /// mark class, <c>null</c> for none.
    /// </summary>
    internal static byte[] MarkToBase(byte[] markCoverage, byte[] baseCoverage, (int Class, byte[] Anchor)[] marks, byte[]?[][] bases) =>
        MarkAttachment(markCoverage, baseCoverage, marks, AnchorRecords(bases));

    /// <summary>Mark-to-ligature attachment: per ligature and component one anchor per mark class.</summary>
    internal static byte[] MarkToLigature(byte[] markCoverage, byte[] ligatureCoverage, (int Class, byte[] Anchor)[] marks, byte[]?[][][] ligatures) =>
        MarkAttachment(markCoverage, ligatureCoverage, marks, Offsets(0, [.. ligatures.Select(static l => AnchorRecords(l))]));

    private static byte[] MarkAttachment(byte[] markCoverage, byte[] targetCoverage, (int Class, byte[] Anchor)[] marks, byte[] targets)
    {
        var classCount = marks.Max(static m => m.Class) + 1;
        var markArray = new List<byte>(U16(marks.Length));
        var offset = 2 + (4 * marks.Length);
        foreach (var (markClass, anchor) in marks)
        {
            markArray.AddRange(U16(markClass, offset));
            offset += anchor.Length;
        }

        markArray.AddRange(marks.SelectMany(static m => m.Anchor));
        return
        [
            .. U16(1, 12, 12 + markCoverage.Length, classCount, 12 + markCoverage.Length + targetCoverage.Length,
                12 + markCoverage.Length + targetCoverage.Length + markArray.Count),
            .. markCoverage, .. targetCoverage, .. markArray, .. targets,
        ];
    }

    // A count and per record one offset per mark class, then the anchors.
    private static byte[] AnchorRecords(byte[]?[][] records)
    {
        var offset = 2 + (2 * records.Sum(static r => r.Length));
        var header = new List<byte>(U16(records.Length));
        foreach (var anchor in records.SelectMany(static r => r))
        {
            header.AddRange(U16(anchor is null ? 0 : offset));
            offset += anchor?.Length ?? 0;
        }

        return [.. header, .. records.SelectMany(static r => r).SelectMany(static a => a ?? [])];
    }

    /// <summary>Chained context format 3: coverages before, of and after the input, and (position, lookup) pairs.</summary>
    internal static byte[] ChainContext(byte[][] backtrack, byte[][] input, byte[][] lookahead, params (int Position, int Lookup)[] lookups)
    {
        byte[][][] sequences = [backtrack, input, lookahead];
        var offset = 10 + (2 * sequences.Sum(static s => s.Length)) + (4 * lookups.Length);
        var header = new List<byte>(U16(3));
        foreach (var sequence in sequences)
        {
            header.AddRange(U16(sequence.Length));
            foreach (var coverage in sequence)
            {
                header.AddRange(U16(offset));
                offset += coverage.Length;
            }
        }

        header.AddRange(U16(lookups.Length));
        header.AddRange(lookups.SelectMany(static l => U16(l.Position, l.Lookup)));
        return [.. header, .. sequences.SelectMany(static s => s).SelectMany(static c => c)];
    }

    internal static byte[] U16(params int[] values) => [.. values.SelectMany(static v => (byte[])[(byte)(v >> 8), (byte)v])];

    // A count, one offset per block, then the blocks. `before` is what precedes the count in the parent.
    private static byte[] Offsets(int before, byte[][] blocks)
    {
        var offset = before + 2 + (2 * blocks.Length);
        var header = new List<byte>(U16(blocks.Length));
        foreach (var block in blocks)
        {
            header.AddRange(U16(offset));
            offset += block.Length;
        }

        return [.. header, .. blocks.SelectMany(static b => b)];
    }
}
