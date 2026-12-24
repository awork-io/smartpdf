using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace SmartPdf.Core.Model;

/// <summary>
/// Immutable map from logical resource names to sources, ordered by name and compared by content.
/// </summary>
[CollectionBuilder(typeof(ResourceMap), nameof(Create))]
[SuppressMessage("Naming", "CA1710", Justification = "Map is the domain name; the type is a read-only dictionary.")]
public sealed class ResourceMap : IReadOnlyDictionary<string, ResourceSource>, IEquatable<ResourceMap>
{
    private static readonly ResourceMap Empty = new(ImmutableSortedDictionary.Create<string, ResourceSource>(StringComparer.Ordinal));

    private readonly ImmutableSortedDictionary<string, ResourceSource> _items;

    private ResourceMap(ImmutableSortedDictionary<string, ResourceSource> items) => _items = items;

    /// <summary>
    /// Creates a map. Collection expressions such as <c>[new("logo", source)]</c> call this.
    /// </summary>
    /// <param name="items">Name and source pairs.</param>
    /// <returns>A new map.</returns>
    /// <exception cref="ArgumentException">A name appears twice.</exception>
    public static ResourceMap Create(ReadOnlySpan<KeyValuePair<string, ResourceSource>> items)
    {
        if (items.IsEmpty)
        {
            return Empty;
        }

        var builder = Empty._items.ToBuilder();
        foreach (var (name, source) in items)
        {
            ArgumentNullException.ThrowIfNull(source, nameof(items));
            if (builder.ContainsKey(name))
            {
                throw new ArgumentException($"Resource name '{name}' appears twice.", nameof(items));
            }

            builder.Add(name, source);
        }

        return new ResourceMap(builder.ToImmutable());
    }

    /// <inheritdoc />
    public int Count => _items.Count;

    /// <inheritdoc />
    public IEnumerable<string> Keys => _items.Keys;

    /// <inheritdoc />
    public IEnumerable<ResourceSource> Values => _items.Values;

    /// <inheritdoc />
    public ResourceSource this[string key] => _items[key];

    /// <summary>
    /// Returns the bytes of a resource.
    /// </summary>
    /// <param name="name">The logical resource name.</param>
    /// <param name="resolver">Loads external resources. Without one, they are denied.</param>
    /// <returns>The bytes, or <see langword="null"/> if the name is unknown or the resolver denies it.</returns>
    public ReadOnlyMemory<byte>? Resolve(string name, IResourceResolver? resolver = null)
    {
        if (!_items.TryGetValue(name, out var source))
        {
            return null;
        }

        if (source is InlineResource inline)
        {
            return inline.Data;
        }

        return (resolver ?? DenyAllResourceResolver.Instance).Resolve(name, (ExternalResource)source);
    }

    /// <inheritdoc />
    public bool ContainsKey(string key) => _items.ContainsKey(key);

    /// <inheritdoc />
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out ResourceSource value) => _items.TryGetValue(key, out value);

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, ResourceSource>> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc />
    public bool Equals(ResourceMap? other) => other is not null && _items.SequenceEqual(other._items);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as ResourceMap);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (name, source) in _items)
        {
            hash.Add(name, StringComparer.Ordinal);
            hash.Add(source);
        }

        return hash.ToHashCode();
    }
}
