using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF dictionary object. Entries keep their insertion order so output is deterministic.
/// </summary>
[SuppressMessage("Naming", "CA1711", Justification = "Named after the ISO 32000 object type.")]
public sealed class CosDictionary : CosObject, IReadOnlyCollection<KeyValuePair<CosName, CosObject>>
{
    private readonly OrderedDictionary<CosName, CosObject> _entries = [];

    /// <inheritdoc/>
    public int Count => _entries.Count;

    /// <summary>Gets or sets the value of a key. Replacing a value keeps the key's position.</summary>
    /// <param name="key">The entry key.</param>
    public CosObject this[CosName key]
    {
        get => _entries[key];
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _entries[key] = value;
        }
    }

    /// <summary>Determines whether a key exists.</summary>
    /// <param name="key">The entry key.</param>
    public bool ContainsKey(CosName key) => _entries.ContainsKey(key);

    /// <summary>Gets the value of a key if it exists.</summary>
    /// <param name="key">The entry key.</param>
    /// <param name="value">The value, or <c>null</c> when the key is missing.</param>
    public bool TryGetValue(CosName key, [MaybeNullWhen(false)] out CosObject value) => _entries.TryGetValue(key, out value);

    /// <summary>Removes an entry.</summary>
    /// <param name="key">The entry key.</param>
    public bool Remove(CosName key) => _entries.Remove(key);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<CosName, CosObject>> GetEnumerator() => _entries.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
