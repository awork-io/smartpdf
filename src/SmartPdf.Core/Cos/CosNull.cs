namespace SmartPdf.Core.Cos;

/// <summary>
/// The PDF null object.
/// </summary>
public sealed class CosNull : CosObject
{
    private CosNull()
    {
    }

    /// <summary>Gets the single null instance.</summary>
    public static CosNull Instance { get; } = new();
}
