namespace SmartPdf.Core.Content;

/// <summary>How a closed shape is painted.</summary>
internal enum PathPaint
{
    /// <summary>Filled with the fill color.</summary>
    Fill,

    /// <summary>Outlined with the stroke color.</summary>
    Stroke,

    /// <summary>Filled, then outlined.</summary>
    FillAndStroke,
}
