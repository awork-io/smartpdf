namespace SmartPdf.Core.Cos;

/// <summary>
/// The entry types of a cross-reference stream (ISO 32000 §7.5.8.3); classic tables only have the first two.
/// </summary>
internal enum CosXRefEntryType
{
    Free,
    Offset,
    Compressed,
}
