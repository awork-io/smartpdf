using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>A bookmark of a source, with its values already copied.</summary>
internal sealed class ImportedOutline
{
    internal required CosDictionary Entries { get; init; }

    internal bool Open { get; init; }

    internal required IReadOnlyList<ImportedOutline> Children { get; init; }

    /// <summary>How many items show below this one when it is open.</summary>
    internal int VisibleDescendants => Children.Sum(static child => 1 + (child.Open ? child.VisibleDescendants : 0));
}
