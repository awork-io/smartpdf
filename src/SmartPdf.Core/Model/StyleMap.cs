using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace SmartPdf.Core.Model;

/// <summary>
/// Immutable map from style names to text styles, ordered by name and compared by content.
/// </summary>
[CollectionBuilder(typeof(StyleMap), nameof(Create))]
[SuppressMessage("Naming", "CA1710", Justification = "Map is the domain name; the type is a read-only dictionary.")]
public sealed class StyleMap : IReadOnlyDictionary<string, TextStyle>, IEquatable<StyleMap>
{
    private static readonly StyleMap Empty = new(ImmutableSortedDictionary.Create<string, TextStyle>(StringComparer.Ordinal));

    private readonly ImmutableSortedDictionary<string, TextStyle> _items;

    private StyleMap(ImmutableSortedDictionary<string, TextStyle> items) => _items = items;

    /// <summary>
    /// Creates a map. Collection expressions such as <c>[new("muted", style)]</c> call this.
    /// </summary>
    /// <param name="items">Name and style pairs.</param>
    /// <returns>A new map.</returns>
    /// <exception cref="ArgumentException">A name appears twice.</exception>
    public static StyleMap Create(ReadOnlySpan<KeyValuePair<string, TextStyle>> items)
    {
        if (items.IsEmpty)
        {
            return Empty;
        }

        var builder = Empty._items.ToBuilder();
        foreach (var (name, style) in items)
        {
            ArgumentNullException.ThrowIfNull(style, nameof(items));
            if (builder.ContainsKey(name))
            {
                throw new ArgumentException($"Style name '{name}' appears twice.", nameof(items));
            }

            builder.Add(name, style);
        }

        return new StyleMap(builder.ToImmutable());
    }

    /// <inheritdoc />
    public int Count => _items.Count;

    /// <inheritdoc />
    public IEnumerable<string> Keys => _items.Keys;

    /// <inheritdoc />
    public IEnumerable<TextStyle> Values => _items.Values;

    /// <inheritdoc />
    public TextStyle this[string key] => _items[key];

    /// <inheritdoc />
    public bool ContainsKey(string key) => _items.ContainsKey(key);

    /// <inheritdoc />
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out TextStyle value) => _items.TryGetValue(key, out value);

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, TextStyle>> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc />
    public bool Equals(StyleMap? other) => other is not null && _items.SequenceEqual(other._items);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as StyleMap);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (name, style) in _items)
        {
            hash.Add(name, StringComparer.Ordinal);
            hash.Add(style);
        }

        return hash.ToHashCode();
    }
}
