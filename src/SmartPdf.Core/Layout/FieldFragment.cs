using SmartPdf.Core.Fonts;
using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A placed form field with its label.</summary>
internal sealed record FieldFragment : Fragment
{
    /// <summary>The <see cref="TextField"/>, <see cref="CheckBox"/> or <see cref="Dropdown"/>.</summary>
    internal required BlockNode Node { get; init; }

    internal TextFragment? Label { get; init; }

    /// <summary>The field itself, without the label.</summary>
    internal required LayoutRect Field { get; init; }

    internal required ResolvedStyle Style { get; init; }

    /// <summary><see langword="null"/> for a check box.</summary>
    internal TrueTypeFont? Font { get; init; }

    /// <summary>The text of the appearance, relative to the top-left corner of <see cref="Field"/>.</summary>
    internal IReadOnlyList<SpanFragment> Text { get; init; } = [];

    /// <summary>Whether <see cref="Text"/> is the placeholder and not the value.</summary>
    internal bool IsPlaceholder { get; init; }
}
