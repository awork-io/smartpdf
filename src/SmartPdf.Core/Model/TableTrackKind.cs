namespace SmartPdf.Core.Model;

/// <summary>
/// How a <see cref="TableTrack"/> finds its width.
/// </summary>
public enum TableTrackKind
{
    /// <summary>As wide as the content.</summary>
    Auto,

    /// <summary>A fixed length.</summary>
    Fixed,

    /// <summary>A share of the width that is left.</summary>
    Fraction,
}
