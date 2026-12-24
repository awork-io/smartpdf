namespace SmartPdf.Core.Text;

/// <summary>A piece of text with one embedding level, as resolved by <see cref="BidiAlgorithm"/>.</summary>
/// <param name="Start">UTF-16 index of the first character.</param>
/// <param name="Length">Length in UTF-16 code units.</param>
/// <param name="Level">Embedding level: even is left to right, odd is right to left.</param>
public readonly record struct BidiRun(int Start, int Length, int Level)
{
    /// <summary>Gets the writing direction of the run.</summary>
    public TextDirection Direction => (Level & 1) == 0 ? TextDirection.LeftToRight : TextDirection.RightToLeft;
}
