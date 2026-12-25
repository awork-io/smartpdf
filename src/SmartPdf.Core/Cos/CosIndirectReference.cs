namespace SmartPdf.Core.Cos;

/// <summary>
/// A reference to an indirect object (<c>12 0 R</c>).
/// </summary>
public sealed class CosIndirectReference : CosObject, IEquatable<CosIndirectReference>
{
    // ISO 32000-1 Annex C implementation limit.
    internal const int MaxObjectNumber = 8_388_607;

    /// <summary>Creates a reference.</summary>
    /// <param name="objectNumber">Object number from 1 to 8,388,607.</param>
    /// <param name="generation">Generation number from 0 to 65,535.</param>
    public CosIndirectReference(int objectNumber, int generation = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(objectNumber, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(objectNumber, MaxObjectNumber);
        ArgumentOutOfRangeException.ThrowIfNegative(generation);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(generation, ushort.MaxValue);
        ObjectNumber = objectNumber;
        Generation = generation;
    }

    /// <summary>Gets the object number.</summary>
    public int ObjectNumber { get; }

    /// <summary>Gets the generation number.</summary>
    public int Generation { get; }

    /// <inheritdoc/>
    public bool Equals(CosIndirectReference? other) =>
        other is not null && ObjectNumber == other.ObjectNumber && Generation == other.Generation;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CosIndirectReference);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(ObjectNumber, Generation);

    /// <inheritdoc/>
    public override string ToString() => $"{ObjectNumber} {Generation} R";
}
