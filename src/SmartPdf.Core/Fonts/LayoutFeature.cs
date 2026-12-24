namespace SmartPdf.Core.Fonts;

/// <summary>An OpenType feature: a tag and the lookups it turns on.</summary>
/// <param name="Tag">Four-character feature tag.</param>
/// <param name="Lookups">Lookup indices.</param>
internal sealed record LayoutFeature(string Tag, ushort[] Lookups);
