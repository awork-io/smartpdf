using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Document;

namespace SmartPdf.Core.Conformance;

/// <summary>
/// Looks for the usual reasons why an existing file is not PDF/A-3b (ISO 19005-3). It does not look inside font
/// programs or check blending spaces, so it is no replacement for a validator. The file is untrusted.
/// </summary>
internal sealed partial class PdfA3bInspection
{
    private const int Invisible = 1;
    private const int Hidden = 2;
    private const int Print = 4;
    private const int NoView = 32;
    private const int ToggleNoView = 256;

    private static readonly HashSet<string> ForbiddenActions =
        ["Launch", "Sound", "Movie", "ResetForm", "ImportData", "JavaScript", "Hide", "SetOCGState", "Rendition", "Trans", "GoTo3DView"];

    private static readonly HashSet<string> PageActions = ["NextPage", "PrevPage", "FirstPage", "LastPage"];

    private readonly SourceDocument _source;
    private readonly List<Diagnostic> _problems = [];
    private readonly PdfA3bResources _resources;
    private readonly HashSet<CosDictionary> _badActions = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<CosDictionary> _associated = new(ReferenceEqualityComparer.Instance);
    private readonly List<(CosDictionary Specification, string Path)> _files = [];

    private PdfA3bInspection(CosDocument document)
    {
        _source = new SourceDocument(document, "/pdf");
        _resources = new PdfA3bResources(_source, _problems);
    }

    private CosDocument Document => _source.Document;

    internal static List<Diagnostic> Check(ReadOnlyMemory<byte> bytes, CosDocument document)
    {
        var inspection = new PdfA3bInspection(document);
        inspection.Structure(bytes.Span);
        inspection.Metadata();
        inspection.Catalog();
        for (var i = 0; i < document.Pages.Count; i++)
        {
            inspection.Page(document.Pages[i], string.Create(CultureInfo.InvariantCulture, $"/pdf/pages/{i}"));
        }

        inspection.Objects();
        inspection.Files();
        inspection.Colours();
        return [.. inspection._problems.Distinct()];
    }

    private void Structure(ReadOnlySpan<byte> bytes)
    {
        if (!bytes.StartsWith("%PDF-1."u8))
        {
            _problems.Add(PdfA3bProblems.Structure("/pdf/header", "A PDF/A-3 file starts with a %PDF-1.n header."));
        }

        if (!Document.Trailer.ContainsKey("ID"))
        {
            _problems.Add(PdfA3bProblems.Structure("/pdf/trailer", "The trailer has no /ID."));
        }
    }

    private void Metadata()
    {
        if (_source.Metadata() is not { } xmp)
        {
            _problems.Add(PdfA3bProblems.Metadata("The catalog has no readable XMP metadata."));
        }
        else if (xmp.Value(XmpProperties.PdfA, "part") != "3" || xmp.Value(XmpProperties.PdfA, "conformance") is not ("B" or "U" or "A"))
        {
            // Levels U and A include everything of level B.
            _problems.Add(PdfA3bProblems.Metadata("The XMP metadata does not declare PDF/A-3b."));
        }
    }

    private void Catalog()
    {
        var root = Document.Root;
        if (root.ContainsKey("AA"))
        {
            _problems.Add(PdfA3bProblems.Action("/pdf/catalog", "The catalog has additional actions."));
        }

        if (_source.Dictionary(root, "Names")?.ContainsKey("JavaScript") == true)
        {
            _problems.Add(PdfA3bProblems.Action("/pdf/catalog/names", "The document has JavaScript."));
        }

        if (_source.Dictionary(root, "AcroForm") is { } form)
        {
            if (_source.Value(form, "NeedAppearances") is CosBoolean { Value: true })
            {
                _problems.Add(PdfA3bProblems.Forbidden("/pdf/catalog/acroForm", "/NeedAppearances is true."));
            }

            if (form.ContainsKey("XFA"))
            {
                _problems.Add(PdfA3bProblems.Forbidden("/pdf/catalog/acroForm", "The form uses XFA."));
            }
        }
    }

    private void Page(CosPage page, string path)
    {
        if (page.Dictionary.ContainsKey("AA"))
        {
            _problems.Add(PdfA3bProblems.Action(path, "The page has additional actions."));
        }

        var annotations = _source.Value(page.Dictionary, "Annots") as CosArray ?? [];
        for (var i = 0; i < annotations.Count; i++)
        {
            if (Document.Resolve(annotations[i]) is CosDictionary annotation)
            {
                Annotation(annotation, string.Create(CultureInfo.InvariantCulture, $"{path}/annotations/{i}"));
            }
        }

        _resources.Page(page, path);
    }

    private void Annotation(CosDictionary annotation, string path)
    {
        var subtype = (_source.Value(annotation, "Subtype") as CosName)?.ToString();
        var appearances = _source.Dictionary(annotation, "AP");
        var flags = _source.Value(annotation, "F") is CosInteger value ? value.Value : 0;
        if (subtype is "3D" or "Sound" or "Screen" or "Movie")
        {
            _problems.Add(PdfA3bProblems.Annotation(path, $"{subtype} annotations are not allowed."));
        }
        else if (subtype is not "Popup" && (flags & Print) == 0)
        {
            _problems.Add(PdfA3bProblems.Annotation(path, $"The {subtype} annotation does not have the Print flag."));
        }
        else if (subtype is not "Popup" && (flags & (Invisible | Hidden | NoView | ToggleNoView)) != 0)
        {
            _problems.Add(PdfA3bProblems.Annotation(path, $"The {subtype} annotation can be hidden."));
        }
        else if (subtype is not ("Popup" or "Link") && !IsEmptyRectangle(annotation)
            && (appearances is null || !appearances.ContainsKey("N")))
        {
            _problems.Add(PdfA3bProblems.Annotation(path, $"The {subtype} annotation has no appearance."));
        }

        if (subtype is "Widget" && (annotation.ContainsKey("A") || annotation.ContainsKey("AA")))
        {
            _problems.Add(PdfA3bProblems.Action(path, "A form field has an action."));
        }

        foreach (var (_, appearance) in appearances ?? [])
        {
            var resolved = Document.Resolve(appearance);
            var streams = resolved is CosDictionary states ? states.Select(s => Document.Resolve(s.Value)) : [resolved];
            foreach (var form in streams.OfType<CosStream>())
            {
                _resources.Appearance(form, path);
            }
        }
    }

    private bool IsEmptyRectangle(CosDictionary annotation) =>
        _source.Value(annotation, "Rect") is CosArray { Count: 4 } rectangle
        && Number(rectangle[0]) == Number(rectangle[2])
        && Number(rectangle[1]) == Number(rectangle[3]);

    private double Number(CosObject value) => Document.Resolve(value) switch
    {
        CosInteger integer => integer.Value,
        CosReal real => real.Value,
        _ => double.NaN,
    };

    // Every object that can be reached from the catalog, for the rules that apply wherever something is. Each indirect
    // object is read once, so the work is bounded by what the file holds.
    private void Objects()
    {
        var visited = new HashSet<CosIndirectReference>();
        var pending = new Queue<(CosObject Value, int Number)>();
        pending.Enqueue((Document.Trailer["Root"], 0));
        while (pending.TryDequeue(out var item))
        {
            var (value, number) = item;
            if (value is CosIndirectReference reference)
            {
                if (!visited.Add(reference))
                {
                    continue;
                }

                number = reference.ObjectNumber;
                if (!Document.TryResolve(reference, out value, out var error))
                {
                    _problems.Add(OperationProblems.Unreadable(_source.Path, error));
                }
            }

            var path = string.Create(CultureInfo.InvariantCulture, $"/pdf/objects/{number}");
            if (value is CosArray array)
            {
                foreach (var child in array)
                {
                    Visit(child, number);
                }
            }

            if (value is CosStream stream)
            {
                Stream(stream.Dictionary, path);
                value = stream.Dictionary;
            }

            if (value is CosDictionary dictionary)
            {
                Dictionary(dictionary, path);
                foreach (var (_, child) in dictionary)
                {
                    Visit(child, number);
                }
            }
        }

        void Visit(CosObject child, int number)
        {
            if (child is CosIndirectReference or CosArray or CosDictionary)
            {
                pending.Enqueue((child, number));
            }
        }
    }

    private void Stream(CosDictionary dictionary, string path)
    {
        var filter = _source.Value(dictionary, "Filter");
        var filters = filter is CosArray array ? array.Select(Document.Resolve) : [filter];
        if (filters.OfType<CosName>().Any(static name => name.Equals("LZWDecode")))
        {
            _problems.Add(PdfA3bProblems.Forbidden(path, "A stream is compressed with LZW."));
        }

        if (dictionary.ContainsKey("F") || dictionary.ContainsKey("FFilter"))
        {
            _problems.Add(PdfA3bProblems.Forbidden(path, "A stream takes its data from another file."));
        }

        if (_source.Value(dictionary, "Subtype") is CosName subtype && subtype.Equals("Image")
            && _source.Value(dictionary, "Interpolate") is CosBoolean { Value: true })
        {
            _problems.Add(PdfA3bProblems.Forbidden(path, "An image is interpolated."));
        }
    }

    private void Dictionary(CosDictionary dictionary, string path)
    {
        // Keys alone could be resource names, so what they belong to is looked at too.
        if (dictionary.ContainsKey("JS") && dictionary.ContainsKey("S"))
        {
            BadAction(dictionary, path, "JavaScript");
        }

        foreach (var key in (ReadOnlySpan<string>)["A", "PA", "OpenAction", "Next"])
        {
            var value = _source.Value(dictionary, key);
            foreach (var action in value is CosArray chain ? chain.Select(Document.Resolve) : [value])
            {
                Action(action, path);
            }
        }

        foreach (var (_, action) in _source.Dictionary(dictionary, "AA") ?? [])
        {
            Action(Document.Resolve(action), path);
        }

        foreach (var item in _source.Value(dictionary, "AF") as CosArray ?? [])
        {
            if (Document.Resolve(item) is CosDictionary associated)
            {
                _associated.Add(associated);
            }
        }

        if (_source.Dictionary(dictionary, "EF") is { } embedded
            && (_source.Value(embedded, "F") is CosStream || _source.Value(embedded, "UF") is CosStream))
        {
            _files.Add((dictionary, path));
        }
    }

    private void Action(CosObject value, string path)
    {
        if (value is not CosDictionary action || _source.Value(action, "S") is not CosName type)
        {
            return;
        }

        var name = type.ToString();
        if (ForbiddenActions.Contains(name)
            || (name == "Named" && !PageActions.Contains((_source.Value(action, "N") as CosName)?.ToString() ?? string.Empty)))
        {
            BadAction(action, path, name);
        }
    }

    private void BadAction(CosDictionary action, string path, string type)
    {
        if (_badActions.Add(action))
        {
            _problems.Add(PdfA3bProblems.Action(path, $"{type} actions are not allowed."));
        }
    }

    // Judged after the walk, when every /AF has been seen.
    private void Files()
    {
        foreach (var (specification, path) in _files)
        {
            var missing =
                _source.Value(specification, "F") is not CosString || _source.Value(specification, "UF") is not CosString ? "has no /F and /UF"
                : _source.Value(specification, "AFRelationship") is not CosName ? "has no /AFRelationship"
                : !HasMimeType(specification) ? "has no MIME type"
                : !_associated.Contains(specification) ? "is not listed in an /AF array"
                : null;
            if (missing is not null)
            {
                _problems.Add(PdfA3bProblems.EmbeddedFile(path, $"An embedded file {missing}."));
            }
        }
    }

    private bool HasMimeType(CosDictionary specification) =>
        _source.Dictionary(specification, "EF") is { Count: > 0 } files
        && files.All(file => Document.Resolve(file.Value) is CosStream stream
            && _source.Value(stream.Dictionary, "Subtype") is CosName type
            && MimeType().IsMatch(type.ToString()));

    private void Colours()
    {
        if (!(_resources.UsesRgb || _resources.UsesCmyk || _resources.UsesGray))
        {
            return;
        }

        var components = (_source.Value(Document.Root, "OutputIntents") as CosArray ?? [])
            .Select(Document.Resolve)
            .OfType<CosDictionary>()
            .Where(intent => _source.Value(intent, "S") is CosName kind && kind.Equals("GTS_PDFA1"))
            .Select(intent => _source.Value(intent, "DestOutputProfile") is CosStream profile
                && _source.Value(profile.Dictionary, "N") is CosInteger count
                    ? count.Value
                    : 0)
            .FirstOrDefault();
        if (components == 0)
        {
            _problems.Add(PdfA3bProblems.Colour("Device colours are used without a GTS_PDFA1 output intent."));
        }
        else if (_resources.UsesCmyk && components != 4 && !_resources.HasDefaultCmyk)
        {
            _problems.Add(PdfA3bProblems.Colour("DeviceCMYK is used, but the output intent is not CMYK."));
        }
        else if (_resources.UsesRgb && components != 3 && !_resources.HasDefaultRgb)
        {
            _problems.Add(PdfA3bProblems.Colour("DeviceRGB is used, but the output intent is not RGB."));
        }
    }

    // The form PDF/A accepts for /Subtype of an embedded file.
    [GeneratedRegex(@"^[A-Za-z0-9_+.-]+/[A-Za-z0-9_+.-]+\z")]
    private static partial Regex MimeType();
}
