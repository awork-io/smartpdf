namespace SmartPdf.Core.Fonts;

/// <summary>The default language system of a script: the features a font offers for it.</summary>
/// <param name="RequiredFeature">Index of the feature that always applies, or 0xFFFF.</param>
/// <param name="Features">Feature indices.</param>
internal sealed record LayoutLanguageSystem(int RequiredFeature, ushort[] Features);
