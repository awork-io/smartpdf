using System.Text;
using SmartPdf.Core.Cos;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Core.Document;

/// <summary>
/// The annotations of one page that goes into a new document. Each output page gets its own copies, links to
/// left-out pages are removed, and form widgets become painted content.
/// </summary>
internal static class PageAnnotationCopier
{
    private const int Hidden = 2;
    private const int NoView = 32;

    /// <summary>Copies the annotations of a page.</summary>
    /// <returns>The entries for /Annots and the widgets whose appearance the caller paints.</returns>
    internal static (CosArray Annotations, List<CosDictionary> Widgets) Copy(
        ObjectCopier copier,
        CosWriter writer,
        CosPage page,
        CosIndirectReference pageReference,
        IReadOnlySet<int> includedPages,
        ICollection<Diagnostic> problems)
    {
        var source = copier.Source;
        var annotations = new CosArray();
        var widgets = new List<CosDictionary>();
        if (!page.Dictionary.TryGetValue("Annots", out var value))
        {
            return (annotations, widgets);
        }

        if (!source.Document.TryResolve(value, out var resolved, out var error))
        {
            problems.Add(OperationProblems.Unreadable(source.Path, error));
        }

        var kept = new List<(CosObject Item, CosDictionary Annotation, CosIndirectReference? Target)>();
        foreach (var item in resolved as CosArray ?? [])
        {
            if (!source.Document.TryResolve(item, out var entry, out error))
            {
                problems.Add(OperationProblems.Unreadable(source.Path, error));
            }

            if (entry is not CosDictionary annotation)
            {
                continue;
            }

            if (Is(source, annotation, "Subtype", "Widget"))
            {
                widgets.Add(annotation);
            }
            else if (LeadsNowhere(source, annotation, includedPages) && Is(source, annotation, "Subtype", "Link"))
            {
                problems.Add(OperationProblems.LinksRemoved(source.Path));
            }
            else
            {
                // All numbers first, so that a popup and its parent find the copies of this page.
                var target = item is CosIndirectReference reference ? copier.Reserve() : null;
                if (target is not null)
                {
                    copier.MapLocally((CosIndirectReference)item, target);
                }

                kept.Add((item, annotation, target));
            }
        }

        foreach (var (_, annotation, target) in kept)
        {
            var copy = Annotation(copier, annotation, pageReference, includedPages, problems);
            if (target is null)
            {
                annotations.Add(copy);
            }
            else
            {
                writer.WriteObject(target, copy);
                annotations.Add(target);
            }
        }

        copier.ClearLocalMap();
        return (annotations, widgets);
    }

    /// <summary>
    /// Adds the appearance of each visible widget to the resources and returns the operators that paint them where
    /// the widgets are (ISO 32000-2 §12.5.5).
    /// </summary>
    internal static string Flatten(ObjectCopier copier, IReadOnlyList<CosDictionary> widgets, CosDictionary resources)
    {
        var source = copier.Source;
        var operators = new StringBuilder();
        foreach (var widget in widgets)
        {
            if (source.Value(widget, "F") is CosInteger flags && (flags.Value & (Hidden | NoView)) != 0)
            {
                continue;
            }

            if (Appearance(source, widget) is not var (reference, form)
                || Numbers(source, widget, "Rect", 4) is not { } rectangle
                || Numbers(source, form.Dictionary, "BBox", 4) is not { } box)
            {
                continue;
            }

            var matrix = Numbers(source, form.Dictionary, "Matrix", 6) ?? [1, 0, 0, 1, 0, 0];
            double[] xs = [box[0], box[2], box[0], box[2]];
            double[] ys = [box[1], box[1], box[3], box[3]];
            var turned = xs.Zip(ys, (x, y) => (
                X: (matrix[0] * x) + (matrix[2] * y) + matrix[4],
                Y: (matrix[1] * x) + (matrix[3] * y) + matrix[5])).ToArray();
            var (left, bottom) = (turned.Min(static p => p.X), turned.Min(static p => p.Y));
            var (width, height) = (turned.Max(static p => p.X) - left, turned.Max(static p => p.Y) - bottom);
            var scaleX = Math.Abs(rectangle[2] - rectangle[0]) / width;
            var scaleY = Math.Abs(rectangle[3] - rectangle[1]) / height;
            double[] placement =
            [
                scaleX, 0, 0, scaleY,
                Math.Min(rectangle[0], rectangle[2]) - (scaleX * left),
                Math.Min(rectangle[1], rectangle[3]) - (scaleY * bottom),
            ];
            if (placement.All(double.IsFinite))
            {
                var name = PageCopy.AddForm(resources, "SpField", copier.Copy(reference));
                operators.Append(PageCopy.PaintForm(name, placement));
            }
        }

        return operators.ToString();
    }

    // The normal appearance, of the current state if there are several.
    private static (CosIndirectReference Reference, CosStream Form)? Appearance(SourceDocument source, CosDictionary widget)
    {
        if (source.Dictionary(widget, "AP") is not { } appearances || !appearances.TryGetValue("N", out var normal))
        {
            return null;
        }

        if (source.Document.Resolve(normal) is CosDictionary states)
        {
            var state = source.Value(widget, "AS") as CosName ?? new CosName("Off");
            if (!states.TryGetValue(state, out normal))
            {
                return null;
            }
        }

        return normal is CosIndirectReference reference
            && source.Document.Resolve(reference) is CosStream form
            && Is(source, form.Dictionary, "Subtype", "Form")
                ? (reference, form)
                : null;
    }

    private static double[]? Numbers(SourceDocument source, CosDictionary dictionary, string key, int count)
    {
        if (source.Value(dictionary, key) is not CosArray array || array.Count != count)
        {
            return null;
        }

        var numbers = array.Select(item => source.Document.Resolve(item) switch
        {
            CosInteger integer => integer.Value,
            CosReal real => real.Value,
            _ => double.NaN,
        }).ToArray();
        return numbers.All(double.IsFinite) ? numbers : null;
    }

    private static bool Is(SourceDocument source, CosDictionary dictionary, string key, string name) =>
        source.Value(dictionary, key) is CosName value && value.Equals(name);

    // The destination an annotation goes to, whether given directly or by an action.
    private static CosObject? Target(SourceDocument source, CosDictionary annotation)
    {
        if (annotation.TryGetValue("Dest", out var destination))
        {
            return destination;
        }

        return source.Dictionary(annotation, "A") is { } action && Is(source, action, "S", "GoTo")
            && action.TryGetValue("D", out var target)
                ? target
                : null;
    }

    private static bool LeadsNowhere(SourceDocument source, CosDictionary annotation, IReadOnlySet<int> includedPages) =>
        Target(source, annotation) is { } target
        && !(source.Destination(target) is { } destination
            && source.PageIndex(destination[0]) is { } page && includedPages.Contains(page));

    private static CosDictionary Annotation(
        ObjectCopier copier,
        CosDictionary annotation,
        CosIndirectReference page,
        IReadOnlySet<int> includedPages,
        ICollection<Diagnostic> problems)
    {
        var source = copier.Source;
        var dead = LeadsNowhere(source, annotation, includedPages);
        if (dead)
        {
            problems.Add(OperationProblems.LinksRemoved(source.Path));
        }

        var copy = new CosDictionary();
        foreach (var (key, value) in annotation)
        {
            var name = key.ToString();
            if (name is "StructParent" || (dead && name is "Dest" or "A"))
            {
                continue;
            }

            copy[key] = name switch
            {
                "P" => page,
                "Dest" => copier.Copy(source.Destination(value) ?? value),
                _ => copier.Copy(value),
            };
        }

        return copy;
    }
}
