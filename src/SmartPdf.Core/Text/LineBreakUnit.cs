namespace SmartPdf.Core.Text;

/// <summary>
/// A character with the marks and joiners that UAX #14 rule LB9 attaches to it, plus what later rules
/// need to know about the text before it, so that no rule has to search backwards.
/// </summary>
/// <param name="Start">UTF-16 index of the first character.</param>
/// <param name="CodePoint">The first code point.</param>
/// <param name="Properties">Properties of the first code point.</param>
/// <param name="EndsWithJoiner">Whether the last code point is a zero width joiner.</param>
/// <param name="LastNonSpace">Index of the last unit up to this one that is not a space, or -1.</param>
/// <param name="EndsNumber">Whether this is a digit, or a separator that follows one.</param>
/// <param name="EndsOddRegionalIndicators">Whether an odd number of regional indicators ends here.</param>
internal readonly record struct LineBreakUnit(
    int Start,
    int CodePoint,
    LineBreakProperties Properties,
    bool EndsWithJoiner,
    int LastNonSpace,
    bool EndsNumber,
    bool EndsOddRegionalIndicators)
{
    internal LineBreakClass Class => Properties.Class;

    /// <summary>Gets whether this can be the base of a Brahmic orthographic syllable (rule LB28a).</summary>
    internal bool IsSyllableBase => Class is LineBreakClass.AK or LineBreakClass.AS || CodePoint == 0x25CC;
}
