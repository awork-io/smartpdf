namespace SmartPdf.Core.Model;

/// <summary>
/// Empty space in the flow direction of the parent.
/// </summary>
/// <param name="Size">The amount of space.</param>
public sealed record Spacer(Length Size) : BlockNode;
