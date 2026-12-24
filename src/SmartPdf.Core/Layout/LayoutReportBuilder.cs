namespace SmartPdf.Core.Layout;

/// <summary>Describes a fragment tree for the caller.</summary>
internal static class LayoutReportBuilder
{
    internal static LayoutReport Build(DocumentFragment document) => new()
    {
        Pages =
        [
            .. document.Pages.Select(static (page, i) => new LayoutPage
            {
                Number = i + 1,
                SectionIndex = page.SectionIndex,
                Width = page.Width,
                Height = page.Height,
                Boxes = [.. page.Background.Concat(page.Header).Concat(page.Body).Concat(page.Footer).Concat(page.Foreground).SelectMany(Boxes)],
            }),
        ],
    };

    private static IEnumerable<LayoutBox> Boxes(Fragment fragment)
    {
        // A field is one box, with the text of its label.
        var field = fragment as FieldFragment;
        var text = fragment as TextFragment ?? field?.Label;
        var box = new LayoutBox
        {
            NodePath = fragment.NodePath,
            Kind = fragment.Kind,
            Bounds = fragment.Bounds,
            BreakReason = fragment.BreakReason,
            Overflow = fragment.Overflow,
            Text = text is null ? null : string.Join('\n', text.Lines.Select(static l => l.Text)),
            Style = text?.Style ?? field?.Style,
            Font = text?.Font,
        };
        return fragment is BoxFragment container ? container.Children.SelectMany(Boxes).Prepend(box) : [box];
    }
}
