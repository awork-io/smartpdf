using SmartPdf.Core.Fonts;
using SmartPdf.Core.Imaging;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>Loads the named fonts, images and attached files of a document.</summary>
internal sealed class ResourceLibrary(PdfDocument document, IResourceResolver resolver)
{
    private readonly Dictionary<string, (TrueTypeFont? Font, string Error)> _fonts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (RasterImage? Image, string Error)> _images = new(StringComparer.Ordinal);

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

    internal RasterImage? Image(string name, out string error)
    {
        if (!_images.TryGetValue(name, out var entry))
        {
            entry = Load(name, out var data, out var problem) && TryParseImage(data, out var image, out problem)
                ? (image, string.Empty)
                : (null, $"The image '{name}' cannot be used: {problem}");
            _images.Add(name, entry);
        }

        error = entry.Error;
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
