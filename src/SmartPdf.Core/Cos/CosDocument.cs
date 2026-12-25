using System.Diagnostics.CodeAnalysis;

namespace SmartPdf.Core.Cos;

/// <summary>
/// An existing PDF opened by <see cref="CosReader"/>. Objects are read from the file when first asked for, and
/// the same instance is returned afterwards. The accessors do not throw for damaged files.
/// </summary>
public sealed class CosDocument
{
    private readonly CosObjectStore _objects;

    internal CosDocument(CosObjectStore objects) => _objects = objects;

    /// <summary>Gets the version from the header, or the later one the catalog declares.</summary>
    public required Version Version { get; init; }

    /// <summary>Gets the trailer of the newest revision.</summary>
    public required CosDictionary Trailer { get; init; }

    /// <summary>Gets the document catalog.</summary>
    public required CosDictionary Root { get; init; }

    /// <summary>Gets the pages of the page tree in order.</summary>
    public required IReadOnlyList<CosPage> Pages { get; init; }

    /// <summary>
    /// Gets an indirect object. It is <see cref="CosNull"/> when the object is undefined, free or unreadable.
    /// </summary>
    /// <param name="reference">The object's number and generation.</param>
    public CosObject GetObject(CosIndirectReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        try
        {
            return _objects.Load(reference);
        }
        catch (CosFormatException)
        {
            return CosNull.Instance;
        }
    }

    /// <summary>
    /// Follows <paramref name="value"/> while it is a reference. It is <see cref="CosNull"/> when an object on the
    /// way is undefined, unreadable or part of a cycle.
    /// </summary>
    /// <param name="value">A direct object or a reference.</param>
    public CosObject Resolve(CosObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        try
        {
            return _objects.LoadResolved(value);
        }
        catch (CosFormatException)
        {
            return CosNull.Instance;
        }
    }

    // Unlike Resolve, tells a damaged object apart from an undefined one.
    internal bool TryResolve(CosObject value, out CosObject result, [NotNullWhen(false)] out string? error)
    {
        try
        {
            result = _objects.LoadResolved(value);
            error = null;
            return true;
        }
        catch (CosFormatException e)
        {
            result = CosNull.Instance;
            error = e.Message;
            return false;
        }
    }

    /// <summary>
    /// Removes the filters of a stream. Only <c>/FlateDecode</c> with its predictors is supported, up to 64 MB.
    /// </summary>
    /// <param name="stream">A stream of this document.</param>
    /// <param name="data">The decoded data.</param>
    /// <param name="error">Why the data could not be decoded.</param>
    public bool TryDecodeStream(CosStream stream, out ReadOnlyMemory<byte> data, [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            data = CosStreamDecoder.Decode(stream, _objects.LoadResolved, CosLimits.MaxDecodedStreamLength);
            error = null;
            return true;
        }
        catch (CosFormatException e)
        {
            data = default;
            error = e.Message;
            return false;
        }
    }
}
