namespace SmartPdf.Core.Model;

/// <summary>
/// The default resolver: it loads nothing.
/// </summary>
public sealed class DenyAllResourceResolver : IResourceResolver
{
    private DenyAllResourceResolver()
    {
    }

    /// <summary>Gets the shared instance.</summary>
    public static DenyAllResourceResolver Instance { get; } = new();

    /// <summary>
    /// Denies the request.
    /// </summary>
    /// <param name="name">The logical resource name.</param>
    /// <param name="resource">The requested location.</param>
    /// <returns>Always <see langword="null"/>.</returns>
    public ReadOnlyMemory<byte>? Resolve(string name, ExternalResource resource) => null;
}
