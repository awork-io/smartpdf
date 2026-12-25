namespace SmartPdf.Barcodes;

/// <summary>A dark rectangle in module units, from the top left corner of the drawing.</summary>
internal readonly record struct ModuleRectangle(double X, double Y, double Width, double Height);
