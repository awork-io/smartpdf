namespace SmartPdf.Core.Fonts;

/// <summary>Replaces one glyph with another (<c>GSUB</c> lookup type 1).</summary>
internal sealed class SingleSubstitution : LayoutSubtable
{
    private readonly int _delta;
    private readonly ushort[]? _substitutes;

    private SingleSubstitution(CoverageTable coverage, int delta, ushort[]? substitutes)
        : base(coverage)
    {
        _delta = delta;
        _substitutes = substitutes;
    }

    internal static SingleSubstitution? Parse(LayoutReader reader, int offset)
    {
        var format = reader.UInt16(offset);
        if (format is not (1 or 2))
        {
            return null;
        }

        var coverage = CoverageTable.Parse(reader, offset + reader.UInt16(offset + 2));
        return format == 1
            ? new SingleSubstitution(coverage, reader.Int16(offset + 4), null)
            : new SingleSubstitution(coverage, 0, reader.CountedArray(offset + 4));
    }

    internal bool TrySubstitute(ushort glyphId, out ushort substitute)
    {
        substitute = glyphId;
        var index = Coverage.IndexOf(glyphId);
        if (index < 0)
        {
            return false;
        }

        if (_substitutes is null)
        {
            substitute = (ushort)(glyphId + _delta);
        }
        else if (index < _substitutes.Length)
        {
            substitute = _substitutes[index];
        }
        else
        {
            return false;
        }

        return true;
    }
}
