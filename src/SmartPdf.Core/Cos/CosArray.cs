using System.Collections;

namespace SmartPdf.Core.Cos;

/// <summary>
/// A PDF array object.
/// </summary>
public sealed class CosArray : CosObject, IReadOnlyList<CosObject>
{
    private readonly List<CosObject> _items = [];

    /// <summary>Creates an empty array.</summary>
    public CosArray()
    {
    }

    /// <summary>Creates an array from items.</summary>
    /// <param name="items">The items in order.</param>
    public CosArray(IEnumerable<CosObject> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (var item in items)
        {
            Add(item);
        }
    }

    /// <inheritdoc/>
    public int Count => _items.Count;

    /// <inheritdoc/>
    public CosObject this[int index] => _items[index];

    /// <summary>Appends an item.</summary>
    /// <param name="item">The object to append.</param>
    public void Add(CosObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
    }

    /// <inheritdoc/>
    public IEnumerator<CosObject> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
