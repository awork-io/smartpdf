using System.Globalization;
using System.Text;
using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// Embeds files and lists them in <c>/Names /EmbeddedFiles</c> and <c>/AF</c> of the catalog
/// (ISO 32000-2 §7.11 and §14.13).
/// </summary>
internal static class EmbeddedFileWriter
{
    /// <param name="writer">The file writer.</param>
    /// <param name="catalog">The catalog to add the entries to.</param>
    /// <param name="files">The files. Their names are unique.</param>
    /// <param name="documentModified">The date of files that have none of their own.</param>
    internal static void Write(CosWriter writer, CosDictionary catalog, IReadOnlyList<EmbeddedFile> files, DateTimeOffset? documentModified)
    {
        if (files.Count == 0)
        {
            return;
        }

        var specifications = files
            .Select(file => (Name: CosString.FromText(file.Name), Reference: Write(writer, file, file.Modified ?? documentModified)))
            .ToArray();

        catalog["Names"] = new CosDictionary
        {
            ["EmbeddedFiles"] = NameTree(specifications.Select(static s => (s.Name, (CosObject)s.Reference))),
        };
        catalog["AF"] = new CosArray(specifications.Select(static s => s.Reference));
    }

    /// <summary>A name tree of one node. Its keys are sorted by their bytes, as a name tree requires.</summary>
    internal static CosDictionary NameTree(IEnumerable<(CosString Name, CosObject Specification)> files)
    {
        var names = new CosArray();
        foreach (var (name, specification) in files.OrderBy(static s => s.Name.Bytes, Comparer<ReadOnlyMemory<byte>>.Create(
            static (left, right) => left.Span.SequenceCompareTo(right.Span))))
        {
            names.Add(name);
            names.Add(specification);
        }

        return new CosDictionary { ["Names"] = names };
    }

    /// <summary>Writes one file and its specification.</summary>
    /// <returns>The reference of the file specification.</returns>
    internal static CosIndirectReference Write(CosWriter writer, EmbeddedFile file, DateTimeOffset? modified)
    {
        var data = file.Data ?? default;
        var stream = new CosStream(data, CosStreamCompression.Flate);
        stream.Dictionary["Type"] = new CosName("EmbeddedFile");
        stream.Dictionary["Subtype"] = new CosName(file.MimeType);
        stream.Dictionary["Params"] = new CosDictionary
        {
            ["Size"] = new CosInteger(data.Length),
            ["CheckSum"] = new CosString(Md5.Hash(data.Span), CosStringFormat.Hex),
            ["ModDate"] = Date(modified ?? DateTimeOffset.UnixEpoch),
        };
        var content = writer.WriteObject(stream);

        var name = CosString.FromText(file.Name);
        var specification = new CosDictionary
        {
            ["Type"] = new CosName("Filespec"),
            ["F"] = name,
            ["UF"] = name,
            ["EF"] = new CosDictionary { ["F"] = content, ["UF"] = content },
            ["AFRelationship"] = new CosName(file.Relationship),
        };
        if (!string.IsNullOrWhiteSpace(file.Description))
        {
            specification["Desc"] = CosString.FromText(file.Description);
        }

        return writer.WriteObject(specification);
    }

    // D:YYYYMMDDHHmmSS followed by Z or the offset from UTC (ISO 32000 §7.9.4).
    private static CosString Date(DateTimeOffset date)
    {
        var offset = date.Offset == TimeSpan.Zero
            ? "Z"
            : string.Create(CultureInfo.InvariantCulture, $"{(date.Offset < TimeSpan.Zero ? '-' : '+')}{date.Offset:hh\\'mm}");
        return new CosString(Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"D:{date:yyyyMMddHHmmss}{offset}")));
    }
}
