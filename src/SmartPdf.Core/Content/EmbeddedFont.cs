using SmartPdf.Core.Cos;
using SmartPdf.Core.Fonts;

namespace SmartPdf.Core.Content;

/// <summary>
/// One font as used by one document. It records the glyphs shown and writes the only embedding form
/// SmartPdf uses: <c>Type0</c> with <c>Identity-H</c> and a retained-GID subset. The descendant is
/// <c>CIDFontType2</c> for TrueType outlines and <c>CIDFontType0</c> for CFF outlines.
/// </summary>
internal sealed class EmbeddedFont(TrueTypeFont font)
{
    // Used glyphs and the text each one maps to; null until a text claims the glyph.
    private readonly SortedDictionary<ushort, string?> _glyphs = [];

    internal TrueTypeFont Font { get; } = font;

    /// <summary>Records a glyph without giving it a text mapping.</summary>
    internal void Add(ushort glyphId)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(glyphId, Font.GlyphCount);
        _glyphs.TryAdd(glyphId, null);
    }

    /// <summary>
    /// Records a glyph shown for <paramref name="text"/>. Returns <c>false</c> when the glyph already maps
    /// to other text, so the caller has to mark this occurrence with <c>/ActualText</c>.
    /// </summary>
    internal bool TryMap(ushort glyphId, string text)
    {
        Add(glyphId);
        _glyphs[glyphId] ??= text;
        return _glyphs[glyphId] == text;
    }

    /// <summary>Converts font design units to the 1000-unit text space of PDF fonts.</summary>
    internal double ToTextSpace(int fontUnits) => Math.Round(fontUnits * 1000.0 / Font.UnitsPerEm, 4);

    /// <summary>Writes the font objects. Call once, after all text has been added.</summary>
    /// <param name="writer">The document writer.</param>
    /// <param name="reference">The reference pages use for this font.</param>
    internal void WriteTo(CosWriter writer, CosIndirectReference reference)
    {
        var cff = Font.Cff;
        byte[] program;
        string name;
        if (cff is null)
        {
            program = TrueTypeSubsetter.Subset(Font, _glyphs.Keys);
            name = $"{SubsetTag(program)}+{PostScriptName()}";
        }
        else
        {
            // A CFF program contains its own name, so the tag comes from the subset written without one.
            name = $"{SubsetTag(CffSubsetter.Subset(cff, _glyphs.Keys, PostScriptName()))}+{PostScriptName()}";
            program = CffSubsetter.Subset(cff, _glyphs.Keys, name);
        }

        var baseFont = new CosName(name);
        var descendant = writer.Reserve();
        var descriptor = writer.Reserve();
        var fontFile = writer.Reserve();
        var toUnicode = writer.Reserve();

        writer.WriteObject(reference, new CosDictionary
        {
            ["Type"] = new CosName("Font"),
            ["Subtype"] = new CosName("Type0"),
            // ISO 32000 §9.7.6.1: with a CIDFontType0 descendant the name ends with the CMap name.
            ["BaseFont"] = cff is null ? baseFont : new CosName($"{name}-Identity-H"),
            ["Encoding"] = new CosName("Identity-H"),
            ["DescendantFonts"] = new CosArray { descendant },
            ["ToUnicode"] = toUnicode,
        });
        var cidFont = new CosDictionary
        {
            ["Type"] = new CosName("Font"),
            ["Subtype"] = new CosName(cff is null ? "CIDFontType2" : "CIDFontType0"),
            ["BaseFont"] = baseFont,
            ["CIDSystemInfo"] = new CosDictionary
            {
                ["Registry"] = new CosString("Adobe"u8.ToArray()),
                ["Ordering"] = new CosString("Identity"u8.ToArray()),
                ["Supplement"] = new CosInteger(0),
            },
            ["FontDescriptor"] = descriptor,
            ["W"] = Widths(),
        };
        if (cff is null)
        {
            cidFont["CIDToGIDMap"] = new CosName("Identity");
        }

        writer.WriteObject(descendant, cidFont);
        writer.WriteObject(descriptor, Descriptor(baseFont, fontFile));

        var file = new CosStream(program, CosStreamCompression.Flate);
        if (cff is null)
        {
            file.Dictionary["Length1"] = new CosInteger(program.Length);
        }
        else
        {
            file.Dictionary["Subtype"] = new CosName("CIDFontType0C");
        }

        writer.WriteObject(fontFile, file);

        var cmap = ToUnicodeCMap.Create(_glyphs.Select(static g => KeyValuePair.Create(g.Key, g.Value ?? "\uFFFD")));
        writer.WriteObject(toUnicode, new CosStream(cmap, CosStreamCompression.Flate));
    }

    // The name comes from the font file, so keep only what the PostScript name rules allow.
    private string PostScriptName()
    {
        var name = string.Concat(Font.PostScriptName.Where(static c => c is > ' ' and <= '~' && !"[](){}<>/%".Contains(c, StringComparison.Ordinal)));
        return name.Length > 0 ? name : "Font";
    }

    // Six uppercase letters mark a subset (ISO 32000 §9.9.2). Deriving them from the bytes stays deterministic.
    private static string SubsetTag(byte[] program)
    {
        var hash = Sha256.Hash(program);
        return string.Create(6, hash, static (tag, hash) =>
        {
            for (var i = 0; i < tag.Length; i++)
            {
                tag[i] = (char)('A' + (hash[i] % 26));
            }
        });
    }

    // [first [w1 w2 ...] ...] with one group per run of consecutive glyph IDs.
    private CosArray Widths()
    {
        var widths = new CosArray();
        CosArray? group = null;
        var previous = -2;
        foreach (var glyphId in _glyphs.Keys)
        {
            if (group is null || glyphId != previous + 1)
            {
                group = [];
                widths.Add(new CosInteger(glyphId));
                widths.Add(group);
            }

            group.Add(new CosReal(ToTextSpace(Font.GetAdvanceWidth(glyphId))));
            previous = glyphId;
        }

        return widths;
    }

    private CosDictionary Descriptor(CosName baseFont, CosIndirectReference fontFile)
    {
        const int FixedPitch = 1, Symbolic = 4, Italic = 64;
        var box = Font.BoundingBox;

        return new CosDictionary
        {
            ["Type"] = new CosName("FontDescriptor"),
            ["FontName"] = baseFont,
            ["Flags"] = new CosInteger(Symbolic | (Font.IsFixedPitch ? FixedPitch : 0) | (Font.IsItalic ? Italic : 0)),
            ["FontBBox"] = new CosArray
            {
                new CosReal(ToTextSpace(box.XMin)),
                new CosReal(ToTextSpace(box.YMin)),
                new CosReal(ToTextSpace(box.XMax)),
                new CosReal(ToTextSpace(box.YMax)),
            },
            ["ItalicAngle"] = new CosReal(Font.ItalicAngle),
            ["Ascent"] = new CosReal(ToTextSpace(Font.Ascender)),
            ["Descent"] = new CosReal(ToTextSpace(Font.Descender)),
            ["CapHeight"] = new CosReal(ToTextSpace(Font.CapHeight)),

            // The sfnt tables do not record a stem width; this estimate from the weight is customary.
            ["StemV"] = new CosInteger((long)Math.Round(10 + (0.244 * (Math.Clamp(Font.WeightClass, 100, 900) - 50)))),
            [Font.HasCffOutlines ? "FontFile3" : "FontFile2"] = fontFile,
        };
    }
}
