using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Walks the resources of pages, forms, patterns and appearances: fonts must be embedded, and the device colours that
/// are used are recorded. Each object is looked at once, without recursion.
/// </summary>
internal sealed class PdfA3bResources(SourceDocument source, ICollection<Diagnostic> problems)
{
    private readonly HashSet<CosObject> _visited = new(ReferenceEqualityComparer.Instance);

    // XObject and pattern streams, and resource dictionaries of fonts.
    private readonly Queue<(CosObject Value, string Path)> _pending = [];
    private long _decodedLength;

    internal bool UsesRgb { get; private set; }

    internal bool UsesCmyk { get; private set; }

    internal bool UsesGray { get; private set; }

    internal bool HasDefaultRgb { get; private set; }

    internal bool HasDefaultCmyk { get; private set; }

    internal void Page(CosPage page, string path)
    {
        // Text and paths are DeviceGray until a colour is set.
        Scan(source.DecodedContent(page), paintsWithDefault: true);
        Resources(page.Resources, path);
        Drain();
    }

    /// <summary>A form XObject that is not part of a page's resources, such as an annotation appearance.</summary>
    internal void Appearance(CosStream form, string path)
    {
        Enqueue(form, path);
        Drain();
    }

    private void Drain()
    {
        while (_pending.TryDequeue(out var item))
        {
            if (item.Value is CosDictionary resources)
            {
                Resources(resources, item.Path);
            }
            else if (item.Value is CosStream stream)
            {
                if (source.Value(stream.Dictionary, "Subtype") is CosName subtype && subtype.Equals("Image"))
                {
                    ColourSpace(source.Value(stream.Dictionary, "ColorSpace"));
                    continue;
                }

                Content(stream);
                if (source.Dictionary(stream.Dictionary, "Resources") is { } own)
                {
                    Resources(own, item.Path);
                }
            }
        }
    }

    private void Enqueue(CosObject value, string path)
    {
        if (_visited.Add(value))
        {
            _pending.Enqueue((value, path));
        }
    }

    private void Resources(CosDictionary resources, string path)
    {
        if (!_visited.Add(resources))
        {
            return;
        }

        foreach (var (name, value) in Entries(resources, "Font"))
        {
            Font(value, $"{path}/resources/font/{name}");
        }

        foreach (var (name, value) in Entries(resources, "XObject"))
        {
            if (value is CosStream)
            {
                Enqueue(value, $"{path}/resources/xobject/{name}");
            }
        }

        foreach (var (name, value) in Entries(resources, "Pattern"))
        {
            if (value is CosDictionary pattern && source.Dictionary(pattern, "Shading") is { } shading)
            {
                ColourSpace(source.Value(shading, "ColorSpace"));
            }

            if (value is CosStream)
            {
                Enqueue(value, $"{path}/resources/pattern/{name}");
            }
        }

        foreach (var (_, value) in Entries(resources, "Shading"))
        {
            var shading = value is CosStream mesh ? mesh.Dictionary : value as CosDictionary;
            if (shading is not null)
            {
                ColourSpace(source.Value(shading, "ColorSpace"));
            }
        }

        foreach (var (name, value) in Entries(resources, "ExtGState"))
        {
            if (value is CosDictionary state && source.Value(state, "Font") is CosArray { Count: > 0 } font)
            {
                Font(source.Document.Resolve(font[0]), $"{path}/resources/extGState/{name}");
            }
        }

        foreach (var (name, value) in Entries(resources, "ColorSpace"))
        {
            HasDefaultRgb |= name.Equals("DefaultRGB");
            HasDefaultCmyk |= name.Equals("DefaultCMYK");
            ColourSpace(value);
        }
    }

    private IEnumerable<(CosName Name, CosObject Value)> Entries(CosDictionary resources, string category) =>
        (source.Dictionary(resources, category) ?? []).Select(entry => (entry.Key, source.Document.Resolve(entry.Value)));

    private void Font(CosObject value, string path)
    {
        if (value is not CosDictionary font || !_visited.Add(font))
        {
            return;
        }

        var name = source.Value(font, "BaseFont") as CosName;
        var subtype = source.Value(font, "Subtype") as CosName;

        // The glyphs of a Type3 font are content streams in the file.
        if (subtype?.Equals("Type3") == true)
        {
            // Queued: fonts of fonts would otherwise recurse as deep as a file likes.
            if (source.Dictionary(font, "Resources") is { } own)
            {
                _pending.Enqueue((own, path));
            }

            return;
        }

        var program = font;
        if (subtype?.Equals("Type0") == true)
        {
            program = source.Value(font, "DescendantFonts") is CosArray { Count: > 0 } descendants
                && source.Document.Resolve(descendants[0]) is CosDictionary descendant
                    ? descendant
                    : font;
            if (source.Value(program, "Subtype") is CosName kind && kind.Equals("CIDFontType2")
                && source.Value(program, "CIDToGIDMap") is not (CosStream or CosName))
            {
                problems.Add(PdfA3bProblems.Font(path, $"The CID font {name} has no /CIDToGIDMap."));
            }
        }

        if (source.Dictionary(program, "FontDescriptor") is not { } descriptor
            || !(source.Value(descriptor, "FontFile") is CosStream
                || source.Value(descriptor, "FontFile2") is CosStream
                || source.Value(descriptor, "FontFile3") is CosStream))
        {
            problems.Add(PdfA3bProblems.Font(path, $"The font {name} is not embedded."));
        }
    }

    // The colour spaces that depend on the device, also as the base or alternate of another one.
    private void ColourSpace(CosObject value)
    {
        var space = source.Document.Resolve(value);
        for (var depth = 0; depth < 4 && space is CosArray { Count: > 1 } array; depth++)
        {
            var kind = source.Document.Resolve(array[0]) as CosName;
            var next = kind?.ToString() switch
            {
                "Indexed" or "Pattern" => array[1],
                "Separation" or "DeviceN" when array.Count > 2 => array[2],
                _ => null,
            };
            space = next is null ? CosNull.Instance : source.Document.Resolve(next);
        }

        if (space is CosName name)
        {
            UsesRgb |= name.Equals("DeviceRGB");
            UsesCmyk |= name.Equals("DeviceCMYK");
            UsesGray |= name.Equals("DeviceGray");
        }
    }

    // Forms and patterns may inherit the colour of what paints them, so only set colours count.
    private void Content(CosStream stream)
    {
        if (_decodedLength < CosLimits.MaxDecodedDocumentLength && source.Document.TryDecodeStream(stream, out var data, out _))
        {
            _decodedLength += data.Length;
            Scan(data.Span, paintsWithDefault: false);
        }
    }

    private void Scan(ReadOnlySpan<byte> content, bool paintsWithDefault)
    {
        var colourSet = false;
        var inlineImage = false;
        var scanner = new ContentScanner(content);
        while (scanner.TryRead(out var token))
        {
            switch (token)
            {
                case [(byte)'/', ..]:
                    UsesRgb |= token.SequenceEqual("/DeviceRGB"u8) || (inlineImage && token.SequenceEqual("/RGB"u8));
                    UsesCmyk |= token.SequenceEqual("/DeviceCMYK"u8) || (inlineImage && token.SequenceEqual("/CMYK"u8));
                    UsesGray |= token.SequenceEqual("/DeviceGray"u8) || (inlineImage && token.SequenceEqual("/G"u8));
                    break;
                case [(byte)'r', (byte)'g'] or [(byte)'R', (byte)'G']:
                    UsesRgb = colourSet = true;
                    break;
                case [(byte)'k'] or [(byte)'K']:
                    UsesCmyk = colourSet = true;
                    break;
                case [(byte)'g'] or [(byte)'G']:
                    UsesGray = colourSet = true;
                    break;
                case [(byte)'c', (byte)'s'] or [(byte)'C', (byte)'S']:
                    colourSet = true;
                    break;
                case [(byte)'B', (byte)'I']:
                    inlineImage = true;
                    break;
                case [(byte)'I', (byte)'D']:
                    inlineImage = false;
                    break;
                case [(byte)'f' or (byte)'F' or (byte)'S' or (byte)'s' or (byte)'B' or (byte)'b']
                    or [(byte)'f' or (byte)'B' or (byte)'b', (byte)'*']
                    or [(byte)'T', (byte)'j' or (byte)'J']:
                    UsesGray |= paintsWithDefault && !colourSet;
                    break;
            }
        }
    }
}
