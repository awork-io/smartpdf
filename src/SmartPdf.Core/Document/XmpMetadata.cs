using System.Globalization;
using System.Text;

namespace SmartPdf.Core.Document;

/// <summary>
/// Writes the XMP metadata packet (ISO 32000-1 §14.3.2). It contains only what the document provides,
/// so the output is deterministic.
/// </summary>
internal static class XmpMetadata
{
    private const string Producer = "SmartPdf";

    // PDF/A rejects properties from schemas XMP 2004 does not define unless the packet describes them.
    private const string PdfUASchemaStart = """
         <pdfaExtension:schemas>
          <rdf:Bag>
           <rdf:li rdf:parseType="Resource">
            <pdfaSchema:schema>PDF/UA identification schema</pdfaSchema:schema>
            <pdfaSchema:namespaceURI>http://www.aiim.org/pdfua/ns/id/</pdfaSchema:namespaceURI>
            <pdfaSchema:prefix>pdfuaid</pdfaSchema:prefix>
            <pdfaSchema:property>
             <rdf:Seq>

        """;

    private const string PdfUASchemaEnd = """
             </rdf:Seq>
            </pdfaSchema:property>
           </rdf:li>
          </rdf:Bag>
         </pdfaExtension:schemas>

        """;

    internal static byte[] Create(DocumentBuilder document, DocumentSettings settings)
    {
        var xmp = new StringBuilder(
            "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>\n"
            + "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">\n"
            + "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">\n"
            + "<rdf:Description rdf:about=\"\"\n"
            + " xmlns:dc=\"http://purl.org/dc/elements/1.1/\"\n"
            + " xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\"\n"
            + " xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\"\n"
            + " xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\"\n"
            + " xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\"\n"
            + " xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\"\n"
            + " xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\"\n"
            + " xmlns:pdfaProperty=\"http://www.aiim.org/pdfa/ns/property#\">\n");

        Property(xmp, "dc:format", "application/pdf");
        Container(xmp, "dc:title", "rdf:Alt", " xml:lang=\"x-default\"", document.Title);
        Container(xmp, "dc:creator", "rdf:Seq", string.Empty, document.Author);
        Container(xmp, "dc:language", "rdf:Bag", string.Empty, document.Language);
        Property(xmp, "xmp:CreatorTool", document.CreatorTool);
        Property(xmp, "xmp:CreateDate", Date(document.Created));
        Property(xmp, "xmp:ModifyDate", Date(document.Modified));
        Property(xmp, "pdf:Producer", Producer);

        if (settings.PdfA)
        {
            if (settings.PdfA4)
            {
                Property(xmp, "pdfaid:part", "4");
                Property(xmp, "pdfaid:rev", "2020");
            }
            else
            {
                Property(xmp, "pdfaid:part", settings.PdfA3b ? "3" : "2");
                Property(xmp, "pdfaid:conformance", "B");
            }
        }

        if (settings.PdfUA)
        {
            Property(xmp, "pdfuaid:part", settings.PdfUA2 ? "2" : "1");
            if (settings.PdfUA2)
            {
                Property(xmp, "pdfuaid:rev", "2024");
            }

            if (settings.PdfA)
            {
                xmp.Append(PdfUASchemaStart);
                SchemaProperty(xmp, "part", "PDF/UA version identifier");
                if (settings.PdfUA2)
                {
                    SchemaProperty(xmp, "rev", "PDF/UA revision year");
                }

                xmp.Append(PdfUASchemaEnd);
            }
        }

        xmp.Append("</rdf:Description>\n</rdf:RDF>\n</x:xmpmeta>\n<?xpacket end=\"w\"?>");
        return Encoding.UTF8.GetBytes(xmp.ToString());
    }

    private static void SchemaProperty(StringBuilder xmp, string name, string description) => xmp
        .Append("<rdf:li rdf:parseType=\"Resource\">\n")
        .Append("<pdfaProperty:name>").Append(name).Append("</pdfaProperty:name>\n")
        .Append("<pdfaProperty:valueType>Integer</pdfaProperty:valueType>\n")
        .Append("<pdfaProperty:category>internal</pdfaProperty:category>\n")
        .Append("<pdfaProperty:description>").Append(description).Append("</pdfaProperty:description>\n")
        .Append("</rdf:li>\n");

    private static string? Date(DateTimeOffset? date) => date?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    private static void Property(StringBuilder xmp, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            xmp.Append('<').Append(name).Append('>');
            Escape(xmp, value);
            xmp.Append("</").Append(name).Append(">\n");
        }
    }

    private static void Container(StringBuilder xmp, string name, string kind, string itemAttributes, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            xmp.Append('<').Append(name).Append("><").Append(kind).Append("><rdf:li").Append(itemAttributes).Append('>');
            Escape(xmp, value);
            xmp.Append("</rdf:li></").Append(kind).Append("></").Append(name).Append(">\n");
        }
    }

    // Values are document data: characters XML 1.0 cannot carry become U+FFFD instead of breaking the packet.
    private static void Escape(StringBuilder xmp, string value)
    {
        foreach (var rune in value.EnumerateRunes())
        {
            switch (rune.Value)
            {
                case '&':
                    xmp.Append("&amp;");
                    break;
                case '<':
                    xmp.Append("&lt;");
                    break;
                case '>':
                    xmp.Append("&gt;");
                    break;
                case '\r':
                    xmp.Append("&#xD;");
                    break;
                case < ' ' and not '\t' and not '\n':
                case 0xFFFE or 0xFFFF:
                    xmp.Append('\uFFFD');
                    break;
                default:
                    // EnumerateRunes already turns unpaired surrogates into U+FFFD.
                    xmp.Append(rune.ToString());
                    break;
            }
        }
    }
}
