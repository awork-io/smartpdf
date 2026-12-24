using System.Text;

namespace SmartPdf.Tests.Fonts;

/// <summary>
/// Builds a tiny OTTO font with four glyphs: <c>.notdef</c> and <c>A</c>, <c>B</c>, <c>C</c> as rectangles.
/// <c>A</c> draws through a local subroutine and <c>B</c> through a global one. The CID-keyed form has two Font
/// DICTs and a charset where CIDs differ from glyph IDs.
/// </summary>
internal static class SyntheticCff
{
    private const int Endchar = 14, Rmoveto = 21, Rlineto = 5, Return = 11, CallSubr = 10, CallGsubr = 29;

    /// <summary>The CIDs of glyphs 1 to 3 in the CID-keyed form.</summary>
    internal static int[] Cids { get; } = [2, 1, 500];

    /// <summary>Rectangle 200 wide and 600 high, starting from the current point.</summary>
    internal static byte[] RectangleSubr { get; } =
        [.. Number(200), .. Number(0), Rlineto, .. Number(0), .. Number(600), Rlineto, .. Number(-200), .. Number(0), Rlineto, Return];

    internal static byte[][] CharStrings { get; } =
    [
        [Endchar],
        [.. Number(50), .. Number(0), Rmoveto, .. Number(-107), CallSubr, Endchar], // x 50..250
        [.. Number(300), .. Number(0), Rmoveto, .. Number(-107), CallGsubr, Endchar], // x 300..500
        [.. Number(100), .. Number(100), Rmoveto, .. Number(100), .. Number(0), Rlineto, .. Number(0), .. Number(100), Rlineto, Endchar],
    ];

    internal static byte[] Font(bool cidKeyed) => Wrap(Table(cidKeyed));

    internal static byte[] Wrap(byte[] cff)
    {
        var font = new SyntheticFont
        {
            Version = 0x4F54544F,
            Cmap = SyntheticFont.CmapTable((3, 1, SyntheticFont.CmapFormat4((0x41, 0x43, 1)))),
        };
        for (var i = 1; i < CharStrings.Length; i++)
        {
            font.Glyphs.Add([]);
        }

        font.Omit.Add("glyf");
        font.Omit.Add("loca");
        font.Extra["CFF "] = cff;
        font.Extra["name"] = SyntheticFont.NameTable("SynthCff", "Synth");
        return font.Build();
    }

    internal static byte[] Table(bool cidKeyed)
    {
        byte[] header = [1, 0, 4, 4];
        var names = Index("SynthCff"u8.ToArray());
        var strings = cidKeyed
            ? Index("Adobe"u8.ToArray(), "Identity"u8.ToArray())
            : Index("g1"u8.ToArray(), "g2"u8.ToArray(), "g3"u8.ToArray());
        var globalSubrs = Index(RectangleSubr);

        // Format 0: one SID or CID per glyph after .notdef.
        int[] ids = cidKeyed ? Cids : [391, 392, 393];
        byte[] charset = [0, .. ids.SelectMany(static id => (byte[])[(byte)(id >> 8), (byte)id])];
        var charStrings = Index(CharStrings);

        // defaultWidthX 500 (the hmtx advance) and local subroutines right after the dictionary.
        byte[] privateStart = [.. Integer(500), 20, .. Integer(0), 21];
        byte[] privateDict = [.. privateStart, .. Integer(privateStart.Length + 6), 19];
        byte[] privateBlock = [.. privateDict, .. Index(RectangleSubr)];

        // FDSelect format 3: glyphs 0-1 use Font DICT 0, glyph 2 uses 1, glyph 3 uses 0 again.
        byte[] fdSelect = [3, 0, 3, 0, 0, 0, 0, 2, 1, 0, 3, 0, 0, 4];

        byte[] Top(int charsetAt, int fdSelectAt, int charStringsAt, int fdArrayAt, int privateAt) => cidKeyed
            ?
            [
                .. Integer(391), .. Integer(392), .. Integer(0), 12, 30, // ROS
                .. Integer(501), 12, 34, // CIDCount
                .. Integer(charsetAt), 15,
                .. Integer(fdSelectAt), 12, 37,
                .. Integer(charStringsAt), 17,
                .. Integer(fdArrayAt), 12, 36,
            ]
            :
            [
                .. Integer(charsetAt), 15,
                .. Integer(charStringsAt), 17,
                .. Integer(privateDict.Length), .. Integer(privateAt), 18,
            ];

        byte[] FontDicts(int firstPrivate) => Index(
            [.. Integer(privateDict.Length), .. Integer(firstPrivate), 18],
            [.. Integer(privateDict.Length), .. Integer(firstPrivate + privateBlock.Length), 18]);

        var charsetOffset = header.Length + names.Length + Index(Top(0, 0, 0, 0, 0)).Length + strings.Length + globalSubrs.Length;
        var fdSelectOffset = charsetOffset + charset.Length;
        var charStringsOffset = fdSelectOffset + (cidKeyed ? fdSelect.Length : 0);
        var fdArrayOffset = charStringsOffset + charStrings.Length;
        var privateOffset = fdArrayOffset + (cidKeyed ? FontDicts(0).Length : 0);

        return
        [
            .. header,
            .. names,
            .. Index(Top(charsetOffset, fdSelectOffset, charStringsOffset, fdArrayOffset, privateOffset)),
            .. strings,
            .. globalSubrs,
            .. charset,
            .. cidKeyed ? fdSelect : [],
            .. charStrings,
            .. cidKeyed ? FontDicts(privateOffset) : [],
            .. privateBlock,
            .. cidKeyed ? privateBlock : [],
        ];
    }

    private static byte[] Index(params byte[][] items)
    {
        if (items.Length == 0)
        {
            return [0, 0];
        }

        var table = new List<byte> { (byte)(items.Length >> 8), (byte)items.Length, 2 };
        var offset = 1;
        foreach (var length in items.Select(static item => item.Length).Prepend(0))
        {
            offset += length;
            table.Add((byte)(offset >> 8));
            table.Add((byte)offset);
        }

        return [.. table, .. items.SelectMany(static item => item)];
    }

    // Type 2 charstring operand.
    private static byte[] Number(int value) =>
        value is >= -107 and <= 107 ? [(byte)(value + 139)] : [28, (byte)(value >> 8), (byte)value];

    // DICT operand in its fixed five-byte form.
    private static byte[] Integer(int value) =>
        [29, (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}
