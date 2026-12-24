namespace SmartPdf.Core.Model;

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
