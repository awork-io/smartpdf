using static SmartPdf.Core.Text.LineBreakClass;

namespace SmartPdf.Core.Text;

/// <summary>Line break opportunities by the default rules of UAX #14. Rule numbers are those of the annex.</summary>
internal static class LineBreaker
{
    /// <summary>Gets the break opportunities in order; the last one is the end of the text.</summary>
    internal static List<LineBreakOpportunity> Opportunities(string text)
    {
        var units = Units(text);
        var opportunities = new List<LineBreakOpportunity>();

        for (var i = 1; i < units.Count; i++)
        {
            var before = units[i - 1].Class;

            // LB4, LB5: a hard line break ends the line, but CR LF stays together.
            if (before is BK or LF or NL || (before == CR && units[i].Class != LF))
            {
                opportunities.Add(new LineBreakOpportunity(units[i].Start, IsMandatory: true));
            }
            else if (before != CR && MayBreak(units, i))
            {
                opportunities.Add(new LineBreakOpportunity(units[i].Start, IsMandatory: false));
            }
        }

        if (text.Length > 0)
        {
            opportunities.Add(new LineBreakOpportunity(text.Length, IsMandatory: true)); // LB3
        }

        return opportunities;
    }

    private static List<LineBreakUnit> Units(string text)
    {
        var units = new List<LineBreakUnit>(text.Length);

        for (var index = 0; index < text.Length;)
        {
            var codePoint = CodePoint.At(text, index, out var length);
            var properties = LineBreakProperties.Of(codePoint);
            var isJoiner = properties.Class == ZWJ;

            if (properties.Class is CM or ZWJ)
            {
                // LB9: a mark or joiner becomes part of the character before it.
                if (units.Count > 0 && units[^1].Class is not (BK or CR or LF or NL or SP or ZW))
                {
                    units[^1] = units[^1] with { EndsWithJoiner = isJoiner };
                    index += length;
                    continue;
                }

                // LB10: with nothing to attach to, it behaves like a letter.
                properties = new LineBreakProperties((ushort)AL);
            }

            var previous = units.Count > 0 ? units[^1] : default;
            var lineClass = properties.Class;
            units.Add(new LineBreakUnit(
                index,
                codePoint,
                properties,
                isJoiner,
                LastNonSpace: lineClass != SP ? units.Count : units.Count > 0 ? previous.LastNonSpace : -1,
                EndsNumber: lineClass == NU || (lineClass is SY or IS && previous.EndsNumber),
                EndsOddRegionalIndicators: lineClass == RI && !previous.EndsOddRegionalIndicators));
            index += length;
        }

        return units;
    }

    /// <summary>Rules LB6 to LB31 for the position before unit <paramref name="i"/>.</summary>
    private static bool MayBreak(List<LineBreakUnit> units, int i)
    {
        var previous = units[i - 1];
        var next = units[i];
        var a = previous.Class;
        var b = next.Class;

        // The classes around the pair; null stands for the start or end of the text.
        LineBreakClass? beforeA = i >= 2 ? units[i - 2].Class : null;
        LineBreakClass? afterB = i + 1 < units.Count ? units[i + 1].Class : null;
        LineBreakClass? secondAfterB = i + 2 < units.Count ? units[i + 2].Class : null;

        // The last character before the position when spaces are skipped, as in "OP SP* ×".
        var anchorIndex = previous.LastNonSpace;
        LineBreakClass? anchor = anchorIndex >= 0 ? units[anchorIndex].Class : null;

        if (b is BK or CR or LF or NL or SP or ZW)
        {
            return false; // LB6, LB7
        }

        if (anchor == ZW)
        {
            return true; // LB8
        }

        if (previous.EndsWithJoiner // LB8a
            || a == WJ || b == WJ // LB11
            || a == GL // LB12
            || (b == GL && a is not (SP or HY or HH)) // LB12a
            || b is CL or CP or EX or SY // LB13
            || anchor == OP) // LB14
        {
            return false;
        }

        // LB15a: after an opening quote that starts a phrase.
        if (anchor == QU && units[anchorIndex].Properties.IsInitialQuote
            && (anchorIndex == 0 || units[anchorIndex - 1].Class is BK or CR or LF or NL or OP or QU or GL or SP or ZW))
        {
            return false;
        }

        // LB15b: before a closing quote that ends a phrase.
        if (b == QU && next.Properties.IsFinalQuote
            && afterB is null or SP or GL or WJ or CL or QU or CP or EX or IS or SY or BK or CR or LF or NL or ZW)
        {
            return false;
        }

        if (a == SP && b == IS && afterB == NU)
        {
            return true; // LB15c
        }

        if (b == IS // LB15d
            || (b == NS && anchor is CL or CP) // LB16
            || (b == B2 && anchor == B2)) // LB17
        {
            return false;
        }

        if (a == SP)
        {
            return true; // LB18
        }

        if ((b == QU && !next.Properties.IsInitialQuote) || (a == QU && !previous.Properties.IsFinalQuote))
        {
            return false; // LB19
        }

        // LB19a: quotes only allow a break between East Asian characters.
        if ((b == QU && (!previous.Properties.IsEastAsian || afterB is null || !units[i + 1].Properties.IsEastAsian))
            || (a == QU && (!next.Properties.IsEastAsian || beforeA is null || !units[i - 2].Properties.IsEastAsian)))
        {
            return false;
        }

        if (a == CB || b == CB)
        {
            return true; // LB20
        }

        if ((a is HY or HH && b is AL or HL && beforeA is null or BK or CR or LF or NL or SP or ZW or CB or GL) // LB20a
            || b is BA or HH or HY or NS || a == BB // LB21
            || (beforeA == HL && a is HY or HH && b != HL) // LB21a
            || (a == SY && b == HL) // LB21b
            || b == IN // LB22
            || (a is AL or HL && b == NU) || (a == NU && b is AL or HL) // LB23
            || (a == PR && b is ID or EB or EM) || (a is ID or EB or EM && b == PO) // LB23a
            || (a is PR or PO && b is AL or HL) || (a is AL or HL && b is PR or PO)) // LB24
        {
            return false;
        }

        // LB25: numbers such as "$(12.35)" stay together.
        if ((b is PO or PR && (previous.EndsNumber || (a is CL or CP && i >= 2 && units[i - 2].EndsNumber)))
            || (a is PO or PR && b == OP && (afterB == NU || (afterB == IS && secondAfterB == NU)))
            || (b == NU && (a is PO or PR or HY or IS || previous.EndsNumber)))
        {
            return false;
        }

        if ((a == JL && b is JL or JV or H2 or H3) || (a is JV or H2 && b is JV or JT) || (a is JT or H3 && b == JT) // LB26
            || (a is JL or JV or JT or H2 or H3 && b == PO) || (a == PR && b is JL or JV or JT or H2 or H3) // LB27
            || (a is AL or HL && b is AL or HL)) // LB28
        {
            return false;
        }

        // LB28a: Brahmic orthographic syllables.
        if ((a == AP && next.IsSyllableBase)
            || (previous.IsSyllableBase && b is VF or VI)
            || (a == VI && i >= 2 && units[i - 2].IsSyllableBase && (b == AK || next.CodePoint == 0x25CC))
            || (previous.IsSyllableBase && next.IsSyllableBase && afterB == VF))
        {
            return false;
        }

        if ((a == IS && b is AL or HL) // LB29
            || (a is AL or HL or NU && b == OP && !next.Properties.IsEastAsian) // LB30
            || (a == CP && !previous.Properties.IsEastAsian && b is AL or HL or NU) // LB30
            || (b == RI && previous.EndsOddRegionalIndicators) // LB30a
            || (b == EM && (a == EB || previous.Properties.IsUnassignedPictographic))) // LB30b
        {
            return false;
        }

        return true; // LB31
    }
}
