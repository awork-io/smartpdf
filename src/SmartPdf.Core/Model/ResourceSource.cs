using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// Where the bytes of a resource come from.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(InlineResource), "inline")]
[JsonDerivedType(typeof(ExternalResource), "external")]
public abstract record ResourceSource
{
    private protected ResourceSource()
    {
    }

    /// <summary>
    /// Creates a resource from bytes held in the document.
    /// </summary>
    /// <param name="data">The bytes. They are copied.</param>
    public static InlineResource Inline(ReadOnlyMemory<byte> data) => new(data);

    /// <summary>
    /// Creates a resource that only the host's <see cref="IResourceResolver"/> can load.
    /// </summary>
    /// <param name="location">A path, URL or key that the resolver understands.</param>
    public static ExternalResource External(string location) => new(location);
}
