using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace SmartPdf.Core.Cos;

/// <summary>
/// Opens existing PDF files: classic and compressed cross-references, object streams and incremental updates.
/// Encrypted files are not supported.
/// </summary>
public static class CosReader
{
    // Readers accept junk before the header if it starts within the first kilobyte.
    private const int HeaderWindow = 1024;

    internal const string EncryptedError = "Encrypted PDFs are not supported.";

    /// <summary>
    /// Opens a PDF. The input is treated as untrusted: a damaged file gives an error, not an exception.
    /// </summary>
    /// <param name="bytes">The complete file. It is not copied; do not change it while the document is in use.</param>
    /// <param name="document">The opened document.</param>
    /// <param name="error">Why the file could not be opened.</param>
    public static bool TryOpen(
        ReadOnlyMemory<byte> bytes,
        [NotNullWhen(true)] out CosDocument? document,
        [NotNullWhen(false)] out string? error) =>
        TryOpen(bytes, CosLimits.MaxDecodedDocumentLength, out document, out error);

    internal static bool TryOpen(
        ReadOnlyMemory<byte> bytes,
        int maxDecodedDocumentLength,
        [NotNullWhen(true)] out CosDocument? document,
        [NotNullWhen(false)] out string? error)
    {
        try
        {
            document = Open(bytes, maxDecodedDocumentLength);
            error = null;
            return true;
        }
        catch (CosFormatException e)
        {
            document = null;
            error = e.Message;
            return false;
        }
    }

    private static CosDocument Open(ReadOnlyMemory<byte> bytes, int maxDecodedDocumentLength)
    {
        var (start, version) = ReadHeader(bytes.Span);

        // Offsets count from the header.
        var data = bytes[start..];
        var crossReference = CosCrossReference.Read(data, maxDecodedDocumentLength);
        if (crossReference.IsEncrypted)
        {
            throw new CosFormatException(EncryptedError);
        }

        var objects = new CosObjectStore(data, crossReference.Entries, maxDecodedDocumentLength - crossReference.DecodedLength);
        if (!crossReference.Trailer.TryGetValue("Root", out var reference)
            || objects.LoadResolved(reference) is not CosDictionary root)
        {
            throw new CosFormatException("The trailer has no /Root catalog dictionary.");
        }

        if (root.TryGetValue("Version", out var value)
            && objects.LoadResolved(value) is CosName name
            && ParseVersion(name.Bytes) is { } declared
            && declared > version)
        {
            version = declared;
        }

        return new CosDocument(objects)
        {
            Version = version,
            Trailer = crossReference.Trailer,
            Root = root,
            Pages = CosPageTree.Read(root, objects),
        };
    }

    private static (int Start, Version Version) ReadHeader(ReadOnlySpan<byte> bytes)
    {
        var start = bytes[..Math.Min(bytes.Length, HeaderWindow)].IndexOf("%PDF-"u8);
        var version = start >= 0 && bytes.Length >= start + 8 ? ParseVersion(bytes.Slice(start + 5, 3)) : null;
        return version is not null
            ? (start, version)
            : throw new CosFormatException("The file has no PDF 1.x or 2.x header.");
    }

    private static Version? ParseVersion(ReadOnlySpan<byte> text) =>
        text is [(byte)'1' or (byte)'2', (byte)'.', >= (byte)'0' and <= (byte)'9']
            ? new Version(
                int.Parse(text[..1], CultureInfo.InvariantCulture),
                int.Parse(text[2..], CultureInfo.InvariantCulture))
            : null;
}
