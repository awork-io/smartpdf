using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Json;

/// <summary>
/// Contracts for <see cref="NodeList{T}"/>, <see cref="ResourceMap"/> and <see cref="StyleMap"/>. The built-in collection converters
/// handle them, so error paths include the array index or resource name.
/// </summary>
internal sealed class NodeCollectionResolver : IJsonTypeInfoResolver
{
    /// <summary>
    /// Key in <see cref="Exception.Data"/> for the index or name of a null entry. A collection is checked when it
    /// is complete, so the exception path ends at the last entry instead.
    /// </summary>
    internal const string NullEntry = "SmartPdf.NullEntry";

    public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        if (type == typeof(NodeList<BlockNode>))
        {
            return List<BlockNode>(options);
        }

        if (type == typeof(NodeList<InlineNode>))
        {
            return List<InlineNode>(options);
        }

        if (type == typeof(NodeList<Section>))
        {
            return List<Section>(options);
        }

        if (type == typeof(NodeList<Attachment>))
        {
            return List<Attachment>(options);
        }

        if (type == typeof(NodeList<ConformanceProfile>))
        {
            return List<ConformanceProfile>(options);
        }

        if (type == typeof(NodeList<TableRow>))
        {
            return List<TableRow>(options);
        }

        if (type == typeof(NodeList<TableCell>))
        {
            return List<TableCell>(options);
        }

        if (type == typeof(NodeList<TableTrack>))
        {
            return List<TableTrack>(options);
        }

        if (type == typeof(NodeList<ListItem>))
        {
            return List<ListItem>(options);
        }

        if (type == typeof(NodeList<string>))
        {
            return List<string>(options);
        }

        if (type == typeof(StyleMap))
        {
            return JsonMetadataServices.CreateImmutableDictionaryInfo<StyleMap, string, TextStyle>(
                options,
                new JsonCollectionInfoValues<StyleMap>(),
                CreateStyles);
        }

        return type == typeof(ResourceMap)
            ? JsonMetadataServices.CreateImmutableDictionaryInfo<ResourceMap, string, ResourceSource>(
                options,
                new JsonCollectionInfoValues<ResourceMap>(),
                CreateMap)
            : null;
    }

    private static JsonTypeInfo<NodeList<T>> List<T>(JsonSerializerOptions options) =>
        JsonMetadataServices.CreateImmutableEnumerableInfo<NodeList<T>, T>(
            options,
            new JsonCollectionInfoValues<NodeList<T>>(),
            CreateList);

    private static NodeList<T> CreateList<T>(IEnumerable<T> items)
    {
        var array = items.ToArray();
        var index = Array.FindIndex(array, static item => item is null);
        if (index >= 0)
        {
            throw NullValue("Array items must not be null.", index.ToString(CultureInfo.InvariantCulture));
        }

        return NodeList.Create<T>(array);
    }

    private static ResourceMap CreateMap(IEnumerable<KeyValuePair<string, ResourceSource>> items)
    {
        var array = items.ToArray();
        var index = Array.FindIndex(array, static item => item.Value is null);
        if (index >= 0)
        {
            throw NullValue("Resources must not be null.", array[index].Key);
        }

        return ResourceMap.Create(array);
    }

    private static StyleMap CreateStyles(IEnumerable<KeyValuePair<string, TextStyle>> items)
    {
        var array = items.ToArray();
        var index = Array.FindIndex(array, static item => item.Value is null);
        if (index >= 0)
        {
            throw NullValue("Styles must not be null.", array[index].Key);
        }

        return StyleMap.Create(array);
    }

    private static JsonException NullValue(string message, string entry)
    {
        var exception = new JsonException(message);
        exception.Data[NullEntry] = entry;
        return exception;
    }
}
