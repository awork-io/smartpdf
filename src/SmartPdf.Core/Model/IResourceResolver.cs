namespace SmartPdf.Core.Model;

/// <summary>
/// Host code that loads external resources. It decides what a document may read.
/// </summary>
public interface IResourceResolver
{
    /// <summary>
    /// Loads an external resource.
    /// </summary>
    /// <param name="name">The logical resource name.</param>
    /// <param name="resource">The requested location. Treat it as untrusted input.</param>
    /// <returns>The bytes, or <see langword="null"/> to deny the request.</returns>
    ReadOnlyMemory<byte>? Resolve(string name, ExternalResource resource);
}
