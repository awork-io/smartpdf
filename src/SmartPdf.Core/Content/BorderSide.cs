namespace SmartPdf.Core.Content;

/// <summary>One side of a box border. The default value is no border.</summary>
/// <param name="Width">The thickness, measured from the box edge inwards. 0 paints nothing.</param>
/// <param name="Color">The border color.</param>
internal readonly record struct BorderSide(double Width, ContentColor Color);
