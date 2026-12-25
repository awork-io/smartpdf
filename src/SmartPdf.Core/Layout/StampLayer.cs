namespace SmartPdf.Core.Layout;

/// <summary>Where a stamp is painted.</summary>
public enum StampLayer
{
    /// <summary>On top of the page content.</summary>
    Foreground,

    /// <summary>Behind the page content. Opaque content of the page hides it.</summary>
    Background,
}
