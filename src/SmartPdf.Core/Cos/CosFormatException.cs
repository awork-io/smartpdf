namespace SmartPdf.Core.Cos;

/// <summary>
/// Malformed or out-of-limits input while reading. It never leaves the reader's public members.
/// </summary>
internal sealed class CosFormatException(string message) : Exception(message);
