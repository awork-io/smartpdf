namespace SmartPdf.Core.Content;

/// <summary>The shape where two stroked segments meet. The values are the operands of the <c>j</c> operator.</summary>
internal enum LineJoinStyle
{
    /// <summary>The outer edges extend until they meet.</summary>
    Miter = 0,

    /// <summary>A rounded corner.</summary>
    Round = 1,

    /// <summary>A flattened corner.</summary>
    Bevel = 2,
}
