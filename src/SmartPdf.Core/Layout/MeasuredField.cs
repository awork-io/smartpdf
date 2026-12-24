using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A form field with its label. It is never cut.</summary>
internal sealed record MeasuredField : MeasuredBlock
{
    internal required BlockNode Node { get; init; }

    internal MeasuredText? Label { get; init; }

    /// <summary>Where the label starts, relative to the block.</summary>
    internal (double X, double Y) LabelOffset { get; init; }

    /// <summary>The field, relative to the block.</summary>
    internal required LayoutRect Field { get; init; }

    internal required ResolvedStyle Style { get; init; }

    internal TrueTypeFont? Font { get; init; }

    internal IReadOnlyList<SpanFragment> Text { get; init; } = [];

    internal bool IsPlaceholder { get; init; }

    internal override double Height => Math.Max(Field.Y + Field.Height, Label is null ? 0 : LabelOffset.Y + Label.Height);

    internal override Fragment Place(double x, double y) => new FieldFragment
    {
        NodePath = Path,
        Kind = Kind,
        Bounds = new LayoutRect { X = x, Y = y, Width = Width, Height = Height },
        BreakReason = Reason,
        Overflow = Overflow,
        Node = Node,
        Label = (TextFragment?)Label?.Place(x + LabelOffset.X, y + LabelOffset.Y),
        Field = Field with { X = x + Field.X, Y = y + Field.Y },
        Style = Style,
        Font = Font,
        Text = Text,
        IsPlaceholder = IsPlaceholder,
    };
}
