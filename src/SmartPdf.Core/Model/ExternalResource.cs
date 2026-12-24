namespace SmartPdf.Core.Model;

/// <summary>
/// A resource outside the document. The engine never reads it; only the host's <see cref="IResourceResolver"/> does.
/// </summary>
/// <param name="Location">A path, URL or key that the resolver understands.</param>
public sealed record ExternalResource(string Location) : ResourceSource;
