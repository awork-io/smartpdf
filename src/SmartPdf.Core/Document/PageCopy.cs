using System.Globalization;
using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>Building blocks of a copied page.</summary>
internal static class PageCopy
{
    // Entries that are written from the page's effective values or rebuilt.
    private static readonly HashSet<string> Rebuilt =
        ["Type", "Parent", "MediaBox", "CropBox", "Rotate", "Resources", "Contents", "Annots"];

    private static readonly CosRectangle Letter = new(0, 0, 612, 792);

    /// <summary>Stops an operation whose pages multiply a small input into too much output.</summary>
    internal static void CheckLength(CosWriter writer)
    {
        if (writer.Length > CosLimits.MaxOutputLength)
        {
            throw new CosFormatException("The result would be too large.");
        }
    }

    /// <summary>The media box of a page; Letter, with an error, if it has none.</summary>
    internal static CosRectangle MediaBox(SourceDocument source, CosPage page, ICollection<Diagnostic> problems)
    {
        if (page.MediaBox is { Width: > 0, Height: > 0 } box)
        {
            return box;
        }

        problems.Add(OperationProblems.Unreadable(source.Path, $"The page {page.Reference} has no usable /MediaBox."));
        return Letter;
    }

    /// <summary>What a viewer shows of a page before turning it: the crop box within the media box.</summary>
    internal static CosRectangle VisibleBox(SourceDocument source, CosPage page, ICollection<Diagnostic> problems)
    {
        var media = MediaBox(source, page, problems);
        if (page.CropBox is not { } crop)
        {
            return media;
        }

        var visible = new CosRectangle(
            Math.Max(media.Left, crop.Left),
            Math.Max(media.Bottom, crop.Bottom),
            Math.Min(media.Right, crop.Right),
            Math.Min(media.Top, crop.Top));
        return visible is { Width: > 0, Height: > 0 } ? visible : media;
    }

    /// <summary>
    /// A page dictionary with the inherited attributes applied to the page itself. Annotations and contents are
    /// left to the caller.
    /// </summary>
    internal static CosDictionary Dictionary(
        ObjectCopier copier,
        CosPage page,
        CosIndirectReference pageTree,
        ICollection<Diagnostic> problems,
        Func<string, bool> keep)
    {
        var dictionary = new CosDictionary { ["Type"] = new CosName("Page"), ["Parent"] = pageTree };
        var media = MediaBox(copier.Source, page, problems);
        dictionary["MediaBox"] = Rectangle(media);
        if (page.CropBox is { } crop && crop != media)
        {
            dictionary["CropBox"] = Rectangle(crop);
        }

        if (page.Rotate != 0)
        {
            dictionary["Rotate"] = new CosInteger(page.Rotate);
        }

        foreach (var (key, value) in page.Dictionary)
        {
            var name = key.ToString();
            if (!Rebuilt.Contains(name) && keep(name))
            {
                dictionary[key] = copier.Copy(value);
            }
        }

        return dictionary;
    }

    /// <summary>References to the content streams of a page, in drawing order.</summary>
    internal static List<CosObject> Contents(ObjectCopier copier, CosPage page)
    {
        if (!page.Dictionary.TryGetValue("Contents", out var value))
        {
            return [];
        }

        var document = copier.Source.Document;
        var items = document.Resolve(value) is CosArray array ? [.. array] : new List<CosObject> { value };
        return [.. items.Where(item => document.Resolve(item) is CosStream).Select(copier.Copy)];
    }

    /// <summary>A copy of the page's resources that can be changed without affecting other pages.</summary>
    internal static CosDictionary OwnResources(ObjectCopier copier, CosPage page)
    {
        var resources = new CosDictionary();
        foreach (var (key, value) in page.Resources)
        {
            resources[key] = copier.Copy(value);
        }

        var forms = new CosDictionary();
        if (copier.Source.Dictionary(page.Resources, "XObject") is { } existing)
        {
            foreach (var (key, value) in existing)
            {
                forms[key] = copier.Copy(value);
            }
        }

        resources["XObject"] = forms;
        return resources;
    }

    /// <summary>Adds a form to resources from <see cref="OwnResources"/> under a name that is still free.</summary>
    internal static CosName AddForm(CosDictionary resources, string prefix, CosObject form)
    {
        var forms = (CosDictionary)resources["XObject"];
        var number = forms.Count + 1;
        CosName name;
        do
        {
            name = new CosName(string.Create(CultureInfo.InvariantCulture, $"{prefix}{number++}"));
        }
        while (forms.ContainsKey(name));
        forms[name] = form;
        return name;
    }

    /// <summary>Operators that paint a form with a transformation, leaving the graphics state as it was.</summary>
    internal static string PaintForm(CosName name, ReadOnlySpan<double> matrix)
    {
        var text = new StringBuilder("q\n");
        foreach (var value in matrix)
        {
            text.Append(value.ToString("0.#####", CultureInfo.InvariantCulture)).Append(' ');
        }

        return text.Append("cm\n/").Append(name.ToString()).Append(" Do\nQ\n").ToString();
    }

    /// <summary>
    /// The content with operators before and after it, inside <c>q</c>/<c>Q</c> so that its graphics state does not
    /// reach them.
    /// </summary>
    internal static CosArray Wrap(
        CosWriter writer,
        List<CosObject> contents,
        (int Saves, int Restores) balance,
        string before,
        string after)
    {
        var head = before + Repeat("q\n", balance.Saves);
        var tail = "\n" + Repeat("Q\n", balance.Restores) + after;
        return new CosArray([Stream(writer, head), .. contents, Stream(writer, tail)]);
    }

    internal static CosArray Rectangle(CosRectangle box) =>
        new() { Number(box.Left), Number(box.Bottom), Number(box.Right), Number(box.Top) };

    private static CosObject Number(double value) =>
        value == Math.Truncate(value) && Math.Abs(value) < int.MaxValue ? new CosInteger((long)value) : new CosReal(value);

    private static string Repeat(string text, int count) => new StringBuilder(text.Length * count).Insert(0, text, count).ToString();

    private static CosIndirectReference Stream(CosWriter writer, string operators) =>
        writer.WriteObject(new CosStream(Encoding.Latin1.GetBytes(operators)));
}
