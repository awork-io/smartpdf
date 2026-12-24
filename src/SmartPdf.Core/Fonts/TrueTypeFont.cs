using System.Diagnostics.CodeAnalysis;

namespace SmartPdf.Core.Fonts;

/// <summary>
/// A parsed TrueType or OpenType font, with TrueType (<c>glyf</c>) or CFF (<c>.otf</c>) outlines.
/// Metrics are in font design units.
/// </summary>
public sealed class TrueTypeFont
{
    private readonly SfntDirectory _directory;
    private readonly CharacterMap _characterMap;
    private readonly GlyphTable? _glyphs;
    private readonly ReadOnlyMemory<byte> _horizontalMetrics;
    private readonly int _metricCount;
    private readonly Lazy<OpenTypeLayoutTables> _layoutTables;

    private TrueTypeFont(ReadOnlyMemory<byte> data)
    {
        _directory = new SfntDirectory(data);

        var head = _directory.Require("head", 54);
        UnitsPerEm = FontData.UInt16(head, 18);
        if (UnitsPerEm is < 16 or > 16384)
        {
            throw new InvalidDataException("The 'head' table declares invalid units per em.");
        }

        BoundingBox = new FontBoundingBox(
            FontData.Int16(head, 36), FontData.Int16(head, 38), FontData.Int16(head, 40), FontData.Int16(head, 42));

        GlyphCount = FontData.UInt16(_directory.Require("maxp", 6), 4);
        if (GlyphCount == 0)
        {
            throw new InvalidDataException("The 'maxp' table declares no glyphs.");
        }

        var hhea = _directory.Require("hhea", 36);
        Ascender = FontData.Int16(hhea, 4);
        Descender = FontData.Int16(hhea, 6);
        LineGap = FontData.Int16(hhea, 8);
        _metricCount = Math.Min(FontData.UInt16(hhea, 34), GlyphCount);
        if (_metricCount == 0)
        {
            throw new InvalidDataException("The 'hhea' table declares no horizontal metrics.");
        }

        _horizontalMetrics = _directory.Require("hmtx", _metricCount * 4);
        if (!_directory.HasCffOutlines)
        {
            _glyphs = new GlyphTable(
                _directory.Require("loca", 0), _directory.Require("glyf", 0), GlyphCount, longOffsets: FontData.Int16(head, 50) != 0);
        }
        else if (_directory.TryGet("CFF2", out _))
        {
            throw new InvalidDataException("Variable fonts with CFF2 outlines are not supported.");
        }
        else
        {
            Cff = CffFont.Parse(_directory.Require("CFF ", 4), GlyphCount);
        }

        _characterMap = CharacterMap.Parse(_directory.Require("cmap", 4));

        CapHeight = Ascender;
        WeightClass = 400;
        if (_directory.TryGet("OS/2", out var os2) && os2.Length >= 10)
        {
            WeightClass = FontData.UInt16(os2, 4);
            EmbeddingFlags = FontData.UInt16(os2, 8);
            if (FontData.UInt16(os2, 0) >= 2 && os2.Length >= 90)
            {
                XHeight = FontData.Int16(os2, 86);
                var capHeight = FontData.Int16(os2, 88);
                CapHeight = capHeight == 0 ? Ascender : capHeight;
            }
        }

        if (_directory.TryGet("post", out var post) && post.Length >= 16)
        {
            ItalicAngle = (int)FontData.UInt32(post, 4) / 65536.0;
            IsFixedPitch = FontData.UInt32(post, 12) != 0;
            UnderlinePosition = FontData.Int16(post, 8);
            UnderlineThickness = FontData.Int16(post, 10);
        }

        // Fonts that give no line get a common one.
        if (UnderlineThickness <= 0)
        {
            UnderlinePosition = -UnitsPerEm / 10;
            UnderlineThickness = UnitsPerEm / 20;
        }

        IsItalic = (FontData.UInt16(head, 44) & 0x2) != 0 || ItalicAngle != 0;

        var names = _directory.TryGet("name", out var name) ? name : default;
        PostScriptName = NameTable.Read(names, 6);
        FamilyName = NameTable.Read(names, 1);
        _layoutTables = new Lazy<OpenTypeLayoutTables>(() => OpenTypeLayoutTables.Parse(_directory));
    }

    /// <summary>Gets the design units per em square.</summary>
    public int UnitsPerEm { get; }

    /// <summary>Gets the number of glyphs.</summary>
    public int GlyphCount { get; }

    /// <summary>Gets a value indicating whether the outlines are CFF charstrings instead of TrueType <c>glyf</c> data.</summary>
    public bool HasCffOutlines => Cff is not null;

    /// <summary>Gets the box that contains all glyphs.</summary>
    public FontBoundingBox BoundingBox { get; }

    /// <summary>Gets the ascender from <c>hhea</c>.</summary>
    public int Ascender { get; }

    /// <summary>Gets the descender from <c>hhea</c>, usually negative.</summary>
    public int Descender { get; }

    /// <summary>Gets the line gap from <c>hhea</c>.</summary>
    public int LineGap { get; }

    /// <summary>Gets the capital height, or the ascender when the font does not declare one.</summary>
    public int CapHeight { get; }

    /// <summary>Gets the x-height, or 0 when the font does not declare one.</summary>
    public int XHeight { get; }

    /// <summary>Gets the top of the underline relative to the baseline, from <c>post</c>; negative is below.</summary>
    internal int UnderlinePosition { get; }

    /// <summary>Gets the thickness of the underline, from <c>post</c>.</summary>
    internal int UnderlineThickness { get; }

    /// <summary>Gets the weight class (400 is regular).</summary>
    public int WeightClass { get; }

    /// <summary>Gets the italic angle in degrees, counter-clockwise from vertical.</summary>
    public double ItalicAngle { get; }

    /// <summary>Gets a value indicating whether the font is italic.</summary>
    public bool IsItalic { get; }

    /// <summary>Gets a value indicating whether all glyphs have the same width.</summary>
    public bool IsFixedPitch { get; }

    /// <summary>Gets the <c>OS/2 fsType</c> embedding licence flags.</summary>
    public int EmbeddingFlags { get; }

    /// <summary>Gets a value indicating whether the licence flags forbid embedding.</summary>
    public bool IsRestrictedLicense => (EmbeddingFlags & 0x000F) == 0x0002;

    /// <summary>Gets a value indicating whether the licence flags only allow embedding the complete font.</summary>
    public bool ForbidsSubsetting => (EmbeddingFlags & 0x0100) != 0;

    /// <summary>Gets a value indicating whether the licence flags only allow embedding bitmaps, not outlines.</summary>
    public bool IsBitmapOnly => (EmbeddingFlags & 0x0200) != 0;

    /// <summary>
    /// Gets a value indicating whether the licence flags allow embedding a subset of the outlines, the only way
    /// SmartPdf embeds a font. A document that uses another font is not written.
    /// </summary>
    public bool CanEmbedSubset => !IsRestrictedLicense && !ForbidsSubsetting && !IsBitmapOnly;

    /// <summary>Gets the PostScript name, or an empty string.</summary>
    public string PostScriptName { get; }

    /// <summary>Gets the family name, or an empty string.</summary>
    public string FamilyName { get; }

    /// <summary>Parses a TrueType or OpenType font. Broken or unsupported data is reported, not thrown.</summary>
    /// <param name="data">The font file. It is not copied; do not mutate it afterwards.</param>
    /// <param name="font">The parsed font on success.</param>
    /// <param name="error">Why the font cannot be used, on failure.</param>
    /// <returns><c>true</c> when the font was parsed.</returns>
    public static bool TryParse(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out TrueTypeFont? font,
        [NotNullWhen(false)] out string? error)
    {
        try
        {
            font = new TrueTypeFont(data);
            error = null;
            return true;
        }
        catch (InvalidDataException exception)
        {
            font = null;
            error = exception.Message;
            return false;
        }
    }

    /// <summary>Maps a Unicode code point to a glyph ID. Unmapped code points yield 0 (<c>.notdef</c>).</summary>
    /// <param name="codePoint">The Unicode scalar value.</param>
    public ushort GetGlyphId(int codePoint)
    {
        var glyph = codePoint is >= 0 and <= 0x10FFFF ? _characterMap.Lookup(codePoint) : 0;
        return glyph < GlyphCount ? (ushort)glyph : (ushort)0;
    }

    /// <summary>Gets the horizontal advance of a glyph.</summary>
    /// <param name="glyphId">A glyph of this font.</param>
    public int GetAdvanceWidth(ushort glyphId)
    {
        ThrowIfOutOfRange(glyphId);

        // Glyphs past the last metric repeat its advance.
        return FontData.UInt16(_horizontalMetrics, 4 * Math.Min(glyphId, _metricCount - 1));
    }

    /// <summary>Gets the left side bearing of a glyph.</summary>
    /// <param name="glyphId">A glyph of this font.</param>
    public int GetLeftSideBearing(ushort glyphId)
    {
        ThrowIfOutOfRange(glyphId);
        var position = glyphId < _metricCount ? (4 * glyphId) + 2 : (4 * _metricCount) + (2 * (glyphId - _metricCount));
        return position + 2 <= _horizontalMetrics.Length ? FontData.Int16(_horizontalMetrics, position) : 0;
    }

    /// <summary>
    /// Gets the bounding box of a TrueType glyph; all zero for glyphs without an outline. CFF outlines are not
    /// measured, so fonts with <see cref="HasCffOutlines"/> return all zero.
    /// </summary>
    /// <param name="glyphId">A glyph of this font.</param>
    public FontBoundingBox GetGlyphBounds(ushort glyphId)
    {
        var data = GetGlyphData(glyphId);
        return data.IsEmpty
            ? default
            : new FontBoundingBox(FontData.Int16(data, 2), FontData.Int16(data, 4), FontData.Int16(data, 6), FontData.Int16(data, 8));
    }

    /// <summary>Gets the optional OpenType layout tables, parsed on first use.</summary>
    internal OpenTypeLayoutTables LayoutTables => _layoutTables.Value;

    /// <summary>Gets the CFF outlines, or <c>null</c> for a TrueType font.</summary>
    internal CffFont? Cff { get; }

    internal ReadOnlyMemory<byte> GetGlyphData(ushort glyphId)
    {
        ThrowIfOutOfRange(glyphId);
        return _glyphs?.Data(glyphId) ?? default;
    }

    internal IReadOnlyList<ushort> GetComponentGlyphIds(ushort glyphId) => _glyphs?.Components(glyphId) ?? [];

    internal bool TryGetTable(string tag, out ReadOnlyMemory<byte> table) => _directory.TryGet(tag, out table);

    private void ThrowIfOutOfRange(ushort glyphId) => ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(glyphId, GlyphCount);
}
