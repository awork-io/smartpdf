using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>How <see cref="PdfOperations"/> stamps an existing PDF.</summary>
public sealed record StampOptions
{
    /// <summary>Whether the stamp goes on top of the page content or behind it.</summary>
    public StampLayer Layer { get; init; } = StampLayer.Foreground;

    /// <summary>The 1-based numbers of the pages to stamp; <c>null</c> stamps every page.</summary>
    public IReadOnlyList<int>? Pages { get; init; }

    /// <summary>The images and fonts the overlay names, as <see cref="PdfDocument.Resources"/> does for a document.</summary>
    public ResourceMap Resources { get; init => field = value ?? []; } = [];
}
