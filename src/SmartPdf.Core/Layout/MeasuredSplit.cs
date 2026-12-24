namespace SmartPdf.Core.Layout;

/// <summary>A block cut at a page end.</summary>
/// <param name="First">The part for this page; <see langword="null"/> if nothing fits.</param>
/// <param name="Rest">The part for later pages; <see langword="null"/> if everything fits.</param>
internal sealed record MeasuredSplit(MeasuredBlock? First, MeasuredBlock? Rest);
