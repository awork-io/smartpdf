using System.Collections;
using System.Runtime.CompilerServices;

namespace SmartPdf.Core.Model;

/// <summary>
/// Immutable, structurally-equatable list for AST nodes that supports C# collection expressions.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
[CollectionBuilder(typeof(NodeList), nameof(NodeList.Create))]
public sealed class NodeList<T> : IReadOnlyList<T>, IEquatable<NodeList<T>>
{
    private readonly T[] _items;

    internal static NodeList<T> Empty { get; } = new([]);

    internal NodeList(T[] items)
    {
        _items = items;
    }

    /// <inheritdoc />
    public int Count => _items.Length;

    /// <inheritdoc />
    public T this[int index] => _items[index];

    /// <inheritdoc />
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

    /// <inheritdoc />
    public bool Equals(NodeList<T>? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || _items.Length != other._items.Length)
        {
            return false;
        }

        var comparer = EqualityComparer<T>.Default;
        for (var i = 0; i < _items.Length; i++)
        {
            if (!comparer.Equals(_items[i], other._items[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is NodeList<T> other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        var comparer = EqualityComparer<T>.Default;
        for (var i = 0; i < _items.Length; i++)
        {
            hash.Add(_items[i], comparer);
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Checks structural equality between two <see cref="NodeList{T}"/> instances.
    /// </summary>
    public static bool operator ==(NodeList<T>? left, NodeList<T>? right) =>
        EqualityComparer<NodeList<T>>.Default.Equals(left, right);

    /// <summary>
    /// Checks structural inequality between two <see cref="NodeList{T}"/> instances.
    /// </summary>
    public static bool operator !=(NodeList<T>? left, NodeList<T>? right) => !(left == right);
}

/// <summary>
/// Collection builder entry point for <see cref="NodeList{T}"/>.
/// </summary>
public static class NodeList
{
    /// <summary>
    /// Returns an empty <see cref="NodeList{T}"/>.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    public static NodeList<T> Empty<T>() => NodeList<T>.Empty;

    /// <summary>
    /// Creates a <see cref="NodeList{T}"/> from a span of elements.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="items">The items to copy into the list.</param>
    /// <returns>A new immutable <see cref="NodeList{T}"/>.</returns>
    public static NodeList<T> Create<T>(ReadOnlySpan<T> items) =>
        items.IsEmpty ? NodeList<T>.Empty : new NodeList<T>(items.ToArray());
}
