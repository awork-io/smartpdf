# TXT-003: Bidirectional Text, Hebrew and Arabic Shaping

- **Status:** verified
- **Milestone:** M6
- **Dependencies:** TXT-001, TXT-002
- **Normative References:** UAX #9 (Unicode 18.0.0); OpenType Specification (`GPOS` lookup types 4 to 6, Arabic features); HarfBuzz as the reference implementation

## Summary

`BidiAlgorithm` resolves the visual order of text that mixes writing directions. `OpenTypeTextShaper` uses it to
shape Hebrew and Arabic: cursive forms, ligatures, vowel marks and right-to-left glyph order. Both are pure C#
without PDF dependencies.

## Requirements

- **TXT-003/R1** *(unit)*: `BidiAlgorithm` shall implement UAX #9: paragraph levels, resolved embedding levels, level runs in visual order per line and bracket mirroring. It shall pass every case of `BidiTest.txt` and `BidiCharacterTest.txt` of Unicode 18.0.0.
- **TXT-003/R2** *(unit)*: `SmartPdf.Core.Fonts` shall parse anchor tables (formats 1 to 3) and `GPOS` mark-to-base (4), mark-to-ligature (5) and mark-to-mark (6) lookups, and `OpenTypeTextShaper` shall position marks with them. Broken tables shall never cause an exception.
- **TXT-003/R3** *(unit, validator:hb-shape)*: For Hebrew and Arabic text in Noto Sans Hebrew and Noto Sans Arabic, glyph IDs, advances, offsets and clusters shall equal those of `hb-shape`: joining forms (`isol`, `init`, `medi`, `fina`), `ccmp`, `rlig`, `liga`, `mark`, `mkmk`, mirrored brackets and right-to-left glyph order.
- **TXT-003/R4** *(validator:qpdf, validator:pdftotext)*: Hebrew and Arabic text shaped with `OpenTypeTextShaper` and written by `ContentStreamBuilder` shall pass `qpdf --check`. `pdftotext` shall return words without ligatures and vowel marks verbatim and in logical order, and every character of other text exactly once.

## Shaping Rules

- `ShapingOptions.Direction = null` (the default) applies UAX #9 to the text and shapes each level run on its own.
  A direction shapes the whole text as one run that way, as `hb-shape` does.
- The script of a run is `ShapingOptions.Script`, or else its first Latin, Greek, Cyrillic, Hebrew, Arabic or Syriac
  character.
- Combining marks are put in canonical order first; as in HarfBuzz, shadda, the Arabic hamza marks (UTR #53) and the
  Hebrew dots go before the vowels. In Arabic runs, a letter followed by hamza or madda is composed when Unicode has
  the composed letter and the font has its glyph.
- Chained context format 3 is applied in every script, at most six levels deep.
- Arabic and Syriac runs apply `ccmp` and `locl`, then `isol`, `fina`, `medi`, `init`, then `rlig`, then `rclt` and
  `calt`, then all other features. Joining forms come from the Unicode `Joining_Type` property.
- Right-to-left runs use the mirror image of a character when the font has it, and enable `rtla`.
- Marks are attached after all positioning. Zero width joiners and bidirectional controls are shown as a space
  without width.

## Non-Goals

- Other contextual and reverse lookups (`GSUB` 5 and 8; `GPOS` 7), multiple and alternate substitution, cursive attachment
  (`GPOS` 3). Fonts that need them, such as many Naskh and Nastaliq designs, do not shape correctly.
- Contextual lookups of formats 1 and 2. Only chained context format 3 is applied (`GSUB` 6, `GPOS` 8).
- Other Unicode normalization (in particular decomposing letters), fallback mark positioning for fonts without
  `GPOS` marks, the `rtlm` feature, Syriac Alaph forms and justification.
- Layout integration: ordering runs of different spans across a line and right-aligned paragraphs.
