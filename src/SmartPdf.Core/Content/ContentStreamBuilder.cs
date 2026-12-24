using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Imaging;
using SmartPdf.Core.Text;

namespace SmartPdf.Core.Content;

/// <summary>
/// Builds page content streams from positioned glyph runs, images and filled rectangles, with marked content.
/// It records what is painted so that tagging can be checked.
/// </summary>
internal sealed class ContentStreamBuilder
{
    private readonly ArrayBufferWriter<byte> _buffer = new();

    // Glyph codes and position adjustments that have not been written yet.
    private readonly List<byte> _codes = [];
    private CosArray _pending = [];

    private readonly List<PaintedContent> _painted = [];

    // Whether a tagged sequence or artifact is open. These never nest (ISO 14289-1 §7.1).
    private bool _marked;

    /// <summary>Gets everything painted so far, in order.</summary>
    internal IReadOnlyList<PaintedContent> Painted => _painted;

    /// <summary>Gets a value indicating whether something was painted outside a tag or artifact.</summary>
    internal bool HasUnmarkedContent => _painted.Exists(static content => !content.IsMarked);

    /// <summary>Opens a sequence that belongs to a structure element.</summary>
    internal void BeginMarkedContent(CosName tag, int mcid)
    {
        Open();
        Operands(tag, new CosDictionary { ["MCID"] = new CosInteger(mcid) });
        _buffer.Write("BDC\n"u8);
    }

    /// <summary>Opens a sequence that is not part of the document's content, such as a rule or page footer.</summary>
    internal void BeginArtifact()
    {
        Open();
        Operands(new CosName("Artifact"));
        _buffer.Write("BMC\n"u8);
    }

    /// <summary>Closes the open sequence.</summary>
    internal void EndMarkedContent()
    {
        if (!_marked)
        {
            throw new InvalidOperationException("No marked content sequence is open.");
        }

        _marked = false;
        _buffer.Write("EMC\n"u8);
    }

    /// <summary>Fills a rectangle with the current fill colour (black by default).</summary>
    internal void FillRectangle(double x, double y, double width, double height)
    {
        _painted.Add(new PaintedContent(Run: null, _marked));
        Operands(Number(x), Number(y), Number(width), Number(height));
        _buffer.Write("re\nf\n"u8);
    }

    /// <summary>
    /// Draws an image upright into the box with its lower left corner at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    internal void DrawImage(RasterImage image, CosName resourceName, double x, double y, double width, double height)
    {
        _painted.Add(new PaintedContent(Run: null, _marked, image));

        // An image fills the unit square with its first row at the top. The matrix places that square so that
        // the stored rows and columns end up where the orientation says.
        var (a, b, c, d, e, f) = image.Orientation switch
        {
            ImageOrientation.MirrorHorizontal => (-width, 0.0, 0.0, height, x + width, y),
            ImageOrientation.Rotate180 => (-width, 0.0, 0.0, -height, x + width, y + height),
            ImageOrientation.MirrorVertical => (width, 0.0, 0.0, -height, x, y + height),
            ImageOrientation.Transpose => (0.0, -height, -width, 0.0, x + width, y + height),
            ImageOrientation.Rotate90 => (0.0, -height, width, 0.0, x, y + height),
            ImageOrientation.Transverse => (0.0, height, width, 0.0, x, y),
            ImageOrientation.Rotate270 => (0.0, height, -width, 0.0, x + width, y),
            _ => (width, 0.0, 0.0, height, x, y),
        };

        _buffer.Write("q\n"u8);
        Operands(Number(a), Number(b), Number(c), Number(d), Number(e), Number(f));
        _buffer.Write("cm\n"u8);
        Operands(resourceName);
        _buffer.Write("Do\nQ\n"u8);
    }

    /// <summary>Shows a run with its baseline origin at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    internal void ShowGlyphRun(GlyphRun run, EmbeddedFont font, CosName resourceName, double fontSize, double x, double y)
    {
        if (!ReferenceEquals(run.Font, font.Font))
        {
            throw new ArgumentException("The run was shaped with a different font.", nameof(font));
        }

        if (run.Glyphs.Count > 0)
        {
            _painted.Add(new PaintedContent(run, _marked));
        }

        _buffer.Write("BT\n"u8);
        Operands(resourceName, Number(fontSize));
        _buffer.Write("Tf\n"u8);
        Operands(Number(x), Number(y));
        _buffer.Write("Td\n"u8);

        var rise = 0;
        for (var i = 0; i < run.Glyphs.Count;)
        {
            var cluster = run.Glyphs[i].ClusterIndex;
            var end = i + 1;
            while (end < run.Glyphs.Count && run.Glyphs[end].ClusterIndex == cluster)
            {
                end++;
            }

            // /ToUnicode maps one glyph to one fixed text. Anything else needs /ActualText.
            var text = run.GetClusterText(cluster);
            var needsActualText = end - i > 1 || !font.TryMap(run.Glyphs[i].GlyphId, text);
            if (needsActualText)
            {
                Flush();
                BeginActualText(text);
            }

            for (; i < end; i++)
            {
                var glyph = run.Glyphs[i];
                font.Add(glyph.GlyphId);
                if (glyph.OffsetY != rise)
                {
                    Flush();
                    rise = glyph.OffsetY;
                    SetRise(rise * fontSize / font.Font.UnitsPerEm);
                }

                Show(font, glyph);
            }

            if (needsActualText)
            {
                Flush();
                _buffer.Write("EMC\n"u8);
            }
        }

        Flush();
        if (rise != 0)
        {
            SetRise(0);
        }

        _buffer.Write("ET\n"u8);
    }

    /// <summary>Returns the content as a compressed stream object.</summary>
    internal CosStream ToStream() => _marked
        ? throw new InvalidOperationException("A marked content sequence is still open.")
        : new CosStream(_buffer.WrittenSpan.ToArray(), CosStreamCompression.Flate);

    private void Open()
    {
        if (_marked)
        {
            throw new InvalidOperationException("Marked content sequences cannot nest.");
        }

        _marked = true;
    }

    private static CosReal Number(double value) => new(Math.Round(value, 4));

    private void Show(EmbeddedFont font, ShapedGlyph glyph)
    {
        // TJ numbers move left, in 1000-unit text space.
        var offset = font.ToTextSpace(glyph.OffsetX);
        Adjust(-offset);
        Span<byte> code = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(code, glyph.GlyphId);
        _codes.AddRange(code);

        // The viewer advances by the font width; correct to the shaper's advance and undo the offset.
        var width = font.ToTextSpace(font.Font.GetAdvanceWidth(glyph.GlyphId));
        Adjust(width + offset - font.ToTextSpace(glyph.AdvanceX));
    }

    private void Adjust(double amount)
    {
        var rounded = Number(amount);
        if (rounded.Value != 0)
        {
            EndString();
            _pending.Add(rounded);
        }
    }

    private void EndString()
    {
        if (_codes.Count > 0)
        {
            _pending.Add(new CosString(_codes.ToArray(), CosStringFormat.Hex));
            _codes.Clear();
        }
    }

    private void Flush()
    {
        EndString();
        if (_pending.Count == 0)
        {
            return;
        }

        if (_pending is [CosString single])
        {
            Operands(single);
            _buffer.Write("Tj\n"u8);
        }
        else
        {
            Operands(_pending);
            _buffer.Write("TJ\n"u8);
        }

        _pending = [];
    }

    private void SetRise(double rise)
    {
        Operands(Number(rise));
        _buffer.Write("Ts\n"u8);
    }

    private void BeginActualText(string text)
    {
        byte[] bytes = [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(text)];
        Operands(new CosName("Span"), new CosDictionary { ["ActualText"] = new CosString(bytes, CosStringFormat.Hex) });
        _buffer.Write("BDC\n"u8);
    }

    // Content stream operands use the same syntax as COS objects.
    private void Operands(params ReadOnlySpan<CosObject> operands)
    {
        var serializer = new CosSerializer(_buffer, transform: null, owner: null);
        foreach (var operand in operands)
        {
            serializer.Write(operand);
            _buffer.Write(" "u8);
        }
    }
}
