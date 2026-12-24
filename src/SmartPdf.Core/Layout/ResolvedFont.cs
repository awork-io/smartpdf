namespace SmartPdf.Core.Layout;

/// <summary>The font a text was painted with.</summary>
public sealed record ResolvedFont
{
    /// <summary>The resource name, or <see langword="null"/> for the default font.</summary>
    public string? Family { get; init; }

    /// <summary>The PostScript name from the font file.</summary>
    public required string PostScriptName { get; init; }
}
