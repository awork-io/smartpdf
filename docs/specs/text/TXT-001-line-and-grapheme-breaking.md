# TXT-001: Line and Grapheme Breaking

- **Status:** verified
- **Milestone:** M2
- **Dependencies:** FNT-001
- **Normative References:** Unicode 18.0.0; UAX #29 (grapheme cluster boundaries); UAX #14 (line breaking)

## Summary

Finds user-perceived characters and line break opportunities, and wraps shaped text into lines that fit a width.
All Unicode data is generated from one pinned version, so the result does not depend on the .NET runtime.

## Requirements

- **TXT-001/R1** *(unit)*: `SmartPdf.Core.Text` shall segment text into extended grapheme clusters as defined by UAX #29, including combining marks, CR LF, regional indicator pairs, emoji ZWJ sequences and Indic conjuncts. It shall pass every case of `GraphemeBreakTest.txt`.
- **TXT-001/R2** *(unit)*: `SmartPdf.Core.Text` shall report mandatory and allowed line break opportunities as defined by the default rules of UAX #14, including U+00A0 and U+202F (no break), hyphens, and CJK punctuation. It shall pass every case of `LineBreakTest.txt`.
- **TXT-001/R3** *(unit)*: `WordWrapper` shall split text into lines that fit a width in points, using the glyph runs of an `ITextShaper`. The same input shall give the same lines.

## Wrapping Rules

- A hard line break (CR, LF, CR LF, NEL, VT, FF, U+2028, U+2029) always ends a line and is not part of it.
- White space at the end of a line is not part of the line and does not count toward its width. Non-breaking spaces do count.
- A word that is wider than the line is split between grapheme clusters. A line holds at least one cluster, even if it is wider than the line.
- Empty text gives no lines. A hard line break at the end of the text does not add an empty line.

## Unicode Data

`tools/unicode/generate-tables.py` writes the `*Table.cs` files in `src/SmartPdf.Core/Text/` from the Unicode Character
Database. The official test files are in `tests/fixtures/unicode/`. Update both to the same version together.

## Non-Goals

- Dictionary word breaking for Thai, Lao, Khmer and Myanmar. These characters follow the UAX #14 default.
- Hyphenation, justification, and bidirectional reordering (UAX #9).
- Locale tailoring of the rules.
