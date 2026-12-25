using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Imaging;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Loads the named fonts, images and attached files of a document.</summary>
internal sealed class ResourceLibrary(PdfDocument document, IResourceResolver resolver, RenderOptions? options = null)
{
    private readonly Dictionary<string, (TrueTypeFont? Font, string Error)> _fonts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (LoadedImage? Image, string Error, NodeList<Diagnostic> Problems)> _images = new(StringComparer.Ordinal);

    internal TrueTypeFont? Font(string name, out string error)
    {
        if (!_fonts.TryGetValue(name, out var entry))
        {
            entry = Load(name, out var data, out var problem) && TrueTypeFont.TryParse(data, out var font, out problem)
                ? (font, string.Empty)
                : (null, $"The font '{name}' cannot be used: {problem}");
            _fonts.Add(name, entry);
        }

        error = entry.Error;
        return entry.Font;
    }

    /// <summary>Returns an image, and what its vector decoder found in it, with paths inside the graphic.</summary>
    internal LoadedImage? Image(string name, out string error, out NodeList<Diagnostic> problems)
    {
        if (!_images.TryGetValue(name, out var entry))
        {
            entry = LoadImage(name);
            _images.Add(name, entry);
        }

        error = entry.Error;
        problems = entry.Problems;
        return entry.Image;
    }

    /// <summary>Returns the bytes of a resource as they are.</summary>
    internal ReadOnlyMemory<byte>? Data(string name, out string error)
    {
        if (Load(name, out var data, out var problem))
        {
            error = string.Empty;
            return data;
        }

        error = $"The file '{name}' cannot be used: {problem}";
        return null;
    }

    private (LoadedImage? Image, string Error, NodeList<Diagnostic> Problems) LoadImage(string name)
    {
        NodeList<Diagnostic> problems = [];
        if (Load(name, out var data, out var problem))
        {
            if (TryParseImage(data, out var raster, out problem))
            {
                return (new LoadedImage(raster!), string.Empty, problems);
            }

            if (options?.VectorDecoder is { } decoder && decoder.TryDecode(data.Span, options, out var graphic, out problems))
            {
                if (double.IsFinite(graphic.Width) && double.IsFinite(graphic.Height) && graphic.Width > 0 && graphic.Height > 0)
                {
                    return (new LoadedImage(graphic), string.Empty, problems);
                }

                problem = "The graphic has no size.";
            }
        }

        return (null, $"The image '{name}' cannot be used: {problem}", problems);
    }

    private static bool TryParseImage(ReadOnlyMemory<byte> data, out RasterImage? image, out string? error)
    {
        if (data.Span.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8]))
        {
            var isJpeg = JpegImage.TryParse(data, out var jpeg, out error);
            image = jpeg;
            return isJpeg;
        }

        var isPng = PngImage.TryParse(data, out var png, out error);
        image = png;
        return isPng;
    }

    private bool Load(string name, out ReadOnlyMemory<byte> data, out string? problem)
    {
        data = default;
        if (!document.Resources.ContainsKey(name))
        {
            problem = "Resources has no entry with this name.";
            return false;
        }

        try
        {
            if (document.Resources.Resolve(name, resolver) is { } bytes)
            {
                data = bytes;
                problem = null;
                return true;
            }

            problem = "The resource resolver does not provide it.";
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or OperationCanceledException))
        {
            // The resolver is host code; whatever it cannot read is a problem of this document.
            problem = $"The resource resolver failed with {exception.GetType().Name}.";
        }

        return false;
    }
}
