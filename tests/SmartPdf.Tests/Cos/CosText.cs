using System.Text;
using SmartPdf.Core.Cos;

namespace SmartPdf.Tests.Cos;

/// <summary>Shared helpers: PDF bytes are compared as Latin-1 text so every byte maps to one char.</summary>
internal static class CosText
{
    internal static string Latin1(ReadOnlyMemory<byte> bytes) => Encoding.Latin1.GetString(bytes.Span);

    internal static byte[] Bytes(string latin1) => Encoding.Latin1.GetBytes(latin1);

    internal static CosDictionary Catalog() => new() { ["Type"] = new CosName("Catalog") };

    /// <summary>Serializes one value as the body of indirect object 1.</summary>
    internal static string Serialize(CosObject value)
    {
        var writer = new CosWriter();
        var reference = writer.WriteObject(value);
        var text = Latin1(writer.Finish(new CosDictionary { ["Root"] = reference }).Bytes);
        const string Start = "1 0 obj\n";
        var start = text.IndexOf(Start, StringComparison.Ordinal) + Start.Length;
        var end = text.LastIndexOf("\nendobj\n", StringComparison.Ordinal);
        return text[start..end];
    }
}
