using System.Globalization;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Layout;
using SmartPdf.Tests.Content;
using SmartPdf.Tests.Cos;

namespace SmartPdf.Tests.Layout;

/// <summary>Reads the structure tree, link annotations and outlines back from a rendered PDF.</summary>
internal static partial class PdfStructure
{
    /// <summary>
    /// The structure tree below <c>/Document</c>, for example <c>P(Link*),Table(TBody(TR(TD(P))))</c>.
    /// <c>*</c> is a reference to an annotation, <c>{...}</c> are the table or list attributes.
    /// </summary>
    internal static string Tree(RenderResult result)
    {
        var revision = Revision(result);
        var root = Number(CosText.Latin1(revision.Bytes), @"/Type /StructTreeRoot /K (\d+) 0 R");
        var document = Element(revision, root);
        return document["Document(".Length..^1];
    }

    internal static IReadOnlyList<string> Annotations(RenderResult result) =>
        [.. ObjectBody().Matches(CosText.Latin1(result.Pdf))
            .Select(static m => m.Groups["body"].Value)
            .Where(static body => body.StartsWith("<< /Type /Annot ", StringComparison.Ordinal))];

    /// <summary>The page objects in order.</summary>
    internal static IReadOnlyList<(int Number, string Body)> Pages(RenderResult result) =>
        [.. ObjectBody().Matches(CosText.Latin1(result.Pdf))
            .Select(static m => (Number: int.Parse(m.Groups["number"].Value, CultureInfo.InvariantCulture), Body: m.Groups["body"].Value))
            .Where(static o => o.Body.StartsWith("<< /Type /Page ", StringComparison.Ordinal))
            .OrderBy(static o => o.Number)];

    /// <summary>Outline items as <c>Title@page x y</c>, children in parentheses.</summary>
    internal static string Outlines(RenderResult result)
    {
        var revision = Revision(result);
        var catalog = Regex.Match(CosText.Latin1(revision.Bytes), @"<< /Type /Catalog [^\n]*").Value;
        if (!catalog.Contains("/Outlines ", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        var pages = Pages(result).Select(static p => p.Number).ToList();
        return Items(PdfObjects.Dictionary(revision, PdfObjects.Reference(catalog, "Outlines")));

        string Items(string parent)
        {
            var items = new List<string>();
            var next = Regex.Match(parent, @"/First (\d+) 0 R");
            while (next.Success)
            {
                var item = PdfObjects.Dictionary(revision, int.Parse(next.Groups[1].Value, CultureInfo.InvariantCulture));
                var title = Regex.Match(item, @"/Title \((?<text>(?:\\.|[^\\)])*)\)").Groups["text"].Value;
                var dest = Regex.Match(item, @"/Dest \[(\d+) 0 R /XYZ ([\d.]+) ([\d.]+) null\]");
                var page = pages.IndexOf(int.Parse(dest.Groups[1].Value, CultureInfo.InvariantCulture)) + 1;
                var children = item.Contains("/First ", StringComparison.Ordinal) ? $"({Items(item)})" : string.Empty;
                items.Add($"{title}@{page} {dest.Groups[2].Value} {dest.Groups[3].Value}{children}");
                next = Regex.Match(item, @"/Next (\d+) 0 R");
            }

            return string.Join(',', items);
        }
    }

    private static CosRevision Revision(RenderResult result) => new(result.Pdf, 0, 0, [], []);

    private static string Element(CosRevision revision, int number)
    {
        var body = PdfObjects.Dictionary(revision, number);
        var name = Regex.Match(body, @"/S /(\w+)").Groups[1].Value;
        var attributes = Regex.Match(body, @"/A << /O /\w+ (?<entries>[^>]*?) >>");
        var suffix = attributes.Success ? "{" + attributes.Groups["entries"].Value.Replace("/", string.Empty, StringComparison.Ordinal) + "}" : string.Empty;

        var kids = body[body.IndexOf("/K [", StringComparison.Ordinal)..];
        var parts = KidPattern().Matches(kids[4..])
            .Select(m => m.Groups["element"].Success
                ? Element(revision, int.Parse(m.Groups["element"].Value, CultureInfo.InvariantCulture))
                : m.Value.Contains("/OBJR", StringComparison.Ordinal) ? "*" : null)
            .Where(static part => part is not null)
            .ToArray();
        var inner = parts.Length == 0 ? string.Empty : $"({string.Join(',', parts)})";
        return name + suffix + inner;
    }

    private static int Number(string pdf, string pattern) => int.Parse(Regex.Match(pdf, pattern).Groups[1].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"<<[^<>]*>>|(?<element>\d+) 0 R")]
    private static partial Regex KidPattern();

    [GeneratedRegex(@"\n(?<number>\d+) 0 obj\n(?<body><<[^\n]*)")]
    private static partial Regex ObjectBody();
}
