using System.Xml;
using System.Xml.Linq;

namespace SmartPdf.Core.Document;

/// <summary>The properties of an XMP packet of an existing file (ISO 16684-1). The packet is untrusted.</summary>
internal sealed class XmpProperties
{
    internal const string DublinCore = "http://purl.org/dc/elements/1.1/";
    internal const string Xmp = "http://ns.adobe.com/xap/1.0/";
    internal const string Pdf = "http://ns.adobe.com/pdf/1.3/";
    internal const string PdfA = "http://www.aiim.org/pdfa/ns/id/";
    internal const string PdfUA = "http://www.aiim.org/pdfua/ns/id/";
    internal const string FacturX = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";

    private const int MaxLength = 4 << 20;

    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    private readonly XDocument _packet;

    private XmpProperties(XDocument packet) => _packet = packet;

    /// <summary>The properties, or <c>null</c> if the data is not XML of a reasonable size.</summary>
    internal static XmpProperties? Read(ReadOnlyMemory<byte> data)
    {
        var length = data.Span.TrimEnd((byte)0).Length;
        if (length > MaxLength)
        {
            return null;
        }

        // No DTD, so no entity expansion and nothing loaded from elsewhere.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        try
        {
            using var stream = new MemoryStream(data[..length].ToArray(), writable: false);
            using var reader = XmlReader.Create(stream, settings);
            return new XmpProperties(XDocument.Load(reader));
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>The value of a property; of a list or a language alternative its first item.</summary>
    internal string? Value(string schema, string name)
    {
        var property = (XNamespace)schema + name;
        foreach (var description in _packet.Descendants(Rdf + "Description"))
        {
            if (description.Attribute(property) is { } attribute)
            {
                return attribute.Value;
            }

            if (description.Element(property) is { } element)
            {
                return (element.Descendants(Rdf + "li").FirstOrDefault() ?? element).Value.Trim();
            }
        }

        return null;
    }
}
