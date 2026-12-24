using SmartPdf.Core.Imaging;

namespace SmartPdf.Core.Layout;

/// <summary>A placed image.</summary>
internal sealed record ImageFragment : Fragment
{
    internal required RasterImage Image { get; init; }

    /// <summary><see langword="null"/> for a decorative image.</summary>
    internal string? AlternateText { get; init; }
}
