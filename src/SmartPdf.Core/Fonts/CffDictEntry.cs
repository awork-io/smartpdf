namespace SmartPdf.Core.Fonts;

/// <summary>
/// One operator of a CFF <c>DICT</c> with its operands as stored, so copying it loses no precision.
/// </summary>
/// <param name="Operator">The operator; two-byte operators are <c>1200 + second byte</c>.</param>
/// <param name="Operands">The encoded operands.</param>
internal readonly record struct CffDictEntry(int Operator, ReadOnlyMemory<byte> Operands);
