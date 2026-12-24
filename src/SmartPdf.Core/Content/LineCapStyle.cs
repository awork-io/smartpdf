namespace SmartPdf.Core.Content;

/// <summary>The shape at the ends of a stroked line. The values are the operands of the <c>J</c> operator.</summary>
internal enum LineCapStyle
{
    /// <summary>The stroke ends at the end point.</summary>
    Butt = 0,

    /// <summary>A half circle around the end point.</summary>
    Round = 1,

    /// <summary>The stroke continues for half the line width.</summary>
    ProjectingSquare = 2,
}
