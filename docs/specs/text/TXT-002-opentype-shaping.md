# TXT-002: OpenType Shaping (Kerning and Ligatures)

- **Status:** verified
- **Milestone:** M3
- **Dependencies:** FNT-001, TXT-001
- **Normative References:** OpenType Specification (`GDEF`, `GSUB`, `GPOS`, `kern`, common table formats); HarfBuzz as the reference implementation

## Summary

`OpenTypeTextShaper` applies a font's layout tables to left-to-right text: substitutions such as ligatures, and kerning.
Each glyph keeps the index of the text it renders, so text extraction returns the original characters.

## Requirements

- **TXT-002/R1** *(unit)*: `SmartPdf.Core.Fonts` shall parse `GDEF`, `GSUB` and `GPOS` in pure C# with zero PDF dependencies: script, feature and lookup lists, coverage and class definition formats 1 and 2, and value records. A missing or broken layout table shall be ignored without an exception, and parsing shall use bounded memory.
- **TXT-002/R2** *(unit)*: `OpenTypeTextShaper` shall apply `GSUB` lookup types 1 (single), 4 (ligature) and 7 (extension), and `GPOS` lookup types 1 (single), 2 (pair, formats 1 and 2) and 9 (extension), honouring lookup flags. It shall apply the format 0 `kern` table only when `GPOS` has no `kern` feature for the script. A ligature shall merge the clusters of its components and of the marks between them.
- **TXT-002/R3** *(unit, validator:hb-shape)*: For precomposed Latin, Greek and Cyrillic text and punctuation in Noto Sans, glyph IDs, advances, offsets and clusters shall equal those of `hb-shape`, including kerning pairs and standard ligatures.
- **TXT-002/R4** *(validator:pdftotext)*: Text shaped with `OpenTypeTextShaper` and written by `ContentStreamBuilder` shall extract verbatim with `pdftotext`.

## Shaping Rules

- One glyph per Unicode scalar through `cmap`. All glyphs of a grapheme cluster share its cluster index.
- Script: `ShapingOptions.Script`, or else the first Latin, Greek or Cyrillic letter. A font without that script falls back to `DFLT`, `dflt`, then `latn`. The default language system applies.
- Default features: `rvrn`, `ccmp`, `locl`, `rlig`, `rclt`, `calt`, `clig`, `liga`, `kern`, `dist`, plus the required feature of the language system.
- `ShapingOptions.Features`: `tag`, `+tag` or `tag=1` turns a feature on; `-tag` or `tag=0` turns it off.
- Lookups run in lookup list order, each once.
- `GDEF` marks get no advance. Without glyph classes, combining characters count as marks.

## Non-Goals

- Contextual and reverse lookups (`GSUB` 5, 6 and 8; `GPOS` 7 and 8), alternate and multiple substitution (`GSUB` 2 and 3).
  In Noto Sans this leaves the dot on `i` and `j` under a combining accent.
- Cursive and mark attachment (`GPOS` 3 to 6). Combining marks are not positioned on their base.
- Unicode normalization: a base and a combining mark are not composed into one precomposed glyph.
- Hiding default ignorable characters such as U+00AD; they are shaped like other characters.
- Automatic fractions, bidirectional text, complex scripts, `ShapingOptions.Direction`, language-specific forms,
  device and variation tables.
