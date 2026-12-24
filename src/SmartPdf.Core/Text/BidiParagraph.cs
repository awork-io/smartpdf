namespace SmartPdf.Core.Text;

/// <summary>Text with its resolved embedding levels. Created by <see cref="BidiAlgorithm.Analyze"/>.</summary>
public sealed class BidiParagraph
{
    private readonly byte[] _levels;
    private readonly byte[] _paragraphLevels;
    private readonly BidiClass[] _classes;

    internal BidiParagraph(string text, int paragraphLevel, byte[] levels, byte[] paragraphLevels, BidiClass[] classes)
    {
        Text = text;
        ParagraphLevel = paragraphLevel;
        _levels = levels;
        _paragraphLevels = paragraphLevels;
        _classes = classes;
    }

    /// <summary>Gets the analyzed text.</summary>
    public string Text { get; }

    /// <summary>Gets the embedding level of the first paragraph: 0 left to right, 1 right to left.</summary>
    public int ParagraphLevel { get; }

    /// <summary>Gets the resolved level of every UTF-16 code unit, before the line rules L1 and L2.</summary>
    public IReadOnlyList<byte> Levels => _levels;

    /// <summary>Gets the runs of the whole text in visual order, from left to right, as one line.</summary>
    public IReadOnlyList<BidiRun> GetVisualRuns() => GetVisualRuns(0, Text.Length);

    /// <summary>Gets the runs of one line in visual order, from left to right (rules L1 and L2).</summary>
    /// <param name="start">UTF-16 index where the line starts.</param>
    /// <param name="length">Length of the line in UTF-16 code units.</param>
    public IReadOnlyList<BidiRun> GetVisualRuns(int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, Text.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, Text.Length - start);

        var levels = LineLevels(start, length);
        var runs = new List<BidiRun>();

        // Each paragraph in the range is reordered on its own.
        var paragraph = 0;
        for (var index = 0; index < length;)
        {
            var end = index + 1;
            while (end < length && levels[end] == levels[index] && _classes[start + end - 1] != BidiClass.B)
            {
                end++;
            }

            runs.Add(new BidiRun(start + index, end - index, levels[index]));
            index = end;
            if (index == length || _classes[start + index - 1] == BidiClass.B)
            {
                Reorder(runs, paragraph);
                paragraph = runs.Count;
            }
        }

        return runs;
    }

    // Rule L2: from the highest level down to 1, reverse every sequence of runs at that level or higher.
    private static void Reorder(List<BidiRun> runs, int first)
    {
        var highest = 0;
        for (var i = first; i < runs.Count; i++)
        {
            highest = Math.Max(highest, runs[i].Level);
        }

        for (var level = highest; level > 0; level--)
        {
            for (var i = first; i < runs.Count; i++)
            {
                var end = i;
                while (end < runs.Count && runs[end].Level >= level)
                {
                    end++;
                }

                if (end > i)
                {
                    runs.Reverse(i, end - i);
                    i = end;
                }
            }
        }
    }

    // Rule L1: separators, and the spaces and isolate controls before them or at the end of the line,
    // take the paragraph level. Characters removed by rule X9 go along with them.
    private byte[] LineLevels(int start, int length)
    {
        var levels = _levels.AsSpan(start, length).ToArray();
        var reset = true;
        for (var i = length - 1; i >= 0; i--)
        {
            switch (_classes[start + i])
            {
                case BidiClass.B or BidiClass.S:
                    levels[i] = _paragraphLevels[start + i];
                    reset = true;
                    break;
                case BidiClass.WS or BidiClass.FSI or BidiClass.LRI or BidiClass.RLI or BidiClass.PDI
                    or BidiClass.BN or BidiClass.LRE or BidiClass.RLE or BidiClass.LRO or BidiClass.RLO or BidiClass.PDF:
                    if (reset)
                    {
                        levels[i] = _paragraphLevels[start + i];
                    }

                    break;
                default:
                    reset = false;
                    break;
            }
        }

        return levels;
    }
}
