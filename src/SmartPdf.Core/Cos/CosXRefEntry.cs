namespace SmartPdf.Core.Cos;

/// <summary>
/// Where an object is. <paramref name="Position"/> is the byte offset or the object stream's number;
/// <paramref name="Index"/> is the generation or the slot in the object stream.
/// </summary>
internal readonly record struct CosXRefEntry(CosXRefEntryType Type, long Position, long Index);
