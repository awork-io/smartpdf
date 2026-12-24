namespace SmartPdf.Core.Fonts;

/// <summary>
/// A bounding box in font design units.
/// </summary>
/// <param name="XMin">Left edge.</param>
/// <param name="YMin">Bottom edge.</param>
/// <param name="XMax">Right edge.</param>
/// <param name="YMax">Top edge.</param>
public readonly record struct FontBoundingBox(int XMin, int YMin, int XMax, int YMax);
