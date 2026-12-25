using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>Finds the XML that the Factur-X metadata of a document names.</summary>
internal static class FacturXReader
{
    /// <returns>The level and the file name from the metadata, and the XML; what is missing is reported.</returns>
    internal static (string? Level, string? FileName, ReadOnlyMemory<byte> Xml) Read(
        SourceDocument source,
        ICollection<Diagnostic> problems)
    {
        var xmp = source.Metadata();
        if (xmp?.Value(XmpProperties.FacturX, "DocumentFileName") is not { Length: > 0 } name)
        {
            problems.Add(FacturXProblems.NotFacturX());
            return default;
        }

        var level = xmp.Value(XmpProperties.FacturX, "ConformanceLevel");
        foreach (var item in source.EmbeddedFiles())
        {
            if (!string.Equals(source.FileName(item), name, StringComparison.Ordinal)
                || source.Document.Resolve(item) is not CosDictionary specification
                || source.Dictionary(specification, "EF") is not { } files
                || (source.Value(files, "UF") as CosStream ?? source.Value(files, "F") as CosStream) is not { } stream)
            {
                continue;
            }

            if (source.Document.TryDecodeStream(stream, out var xml, out var error))
            {
                return (level, name, xml);
            }

            problems.Add(FacturXProblems.UnreadableXml(name, error));
            return (level, name, default);
        }

        problems.Add(FacturXProblems.NoAttachedXml(name));
        return (level, name, default);
    }
}
