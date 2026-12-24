# FNT-002: CFF/OTF Font Parsing & CIDFontType0 Embedding

- **Status:** verified
- **Milestone:** M3
- **Dependencies:** FNT-001, TXT-002
- **Normative References:** ISO 32000-2 §9.7–§9.10; OpenType Specification (`OTTO` sfnt, `CFF `); Adobe Technical Note #5176 (CFF); #5177 (Type 2 charstrings)

## Summary

Adds OpenType fonts with CFF outlines (`.otf`) to the single font pipeline of FNT-001. The same `TrueTypeFont` type
represents both outline formats, so shaping, layout, and embedding need no separate code path. Fonts are embedded as
`Type0` / `CIDFontType0` (`Identity-H`) with a retained-GID CFF subset.

## Requirements

- **FNT-002/R1** *(unit)*: `SmartPdf.Core.Fonts` shall parse `OTTO` fonts with a `CFF ` table in pure C# with zero PDF dependencies: metrics (`head`, `hhea`, `maxp`, `hmtx`), `cmap` (format 4 and 12), `name`, `OS/2`, `post`, the layout tables (`GDEF`, `GSUB`, `GPOS`), and the `CFF ` table. `TryParse` shall report unsupported or broken data and never throw.
- **FNT-002/R2** *(unit)*: `BasicTextShaper` and `OpenTypeTextShaper` shall shape text with CFF fonts through the same font type and glyph-run contract as TrueType fonts.
- **FNT-002/R3** *(unit, validator:qpdf)*: CFF fonts shall be embedded as `Type0` + `CIDFontType0` with `Identity-H`, a Flate-compressed `/FontFile3` of `/Subtype /CIDFontType0C`, accurate `/W` widths, and `/ToUnicode`. The embedded program shall be CID-keyed with `CID = GID`, keep the outlines of used glyphs unchanged, and empty all others.
- **FNT-002/R4** *(validator:qpdf, validator:verapdf, validator:pdftotext, validator:mupdf)*: A PDF with a CFF font and non-ASCII text shall pass `qpdf --check` and the veraPDF font clauses (ISO 19005-2 §6.2.11), round-trip exactly through `pdftotext`, and render with `mutool draw` without warnings, showing the outline of the requested glyph.

## Design Notes

- A CFF table cannot be embedded unchanged in every case. In a CID-keyed CFF the PDF character code selects a glyph
  through the charset, so a CID-keyed font with `CID ≠ GID` would draw the wrong glyphs. A name-keyed CFF is not a
  CIDFont. The subsetter therefore always writes a CID-keyed CFF (`Adobe-Identity-0`, identity charset). A
  name-keyed source becomes a CIDFont with one Font DICT.
- Global subroutines are kept. Local subroutines are kept for Font DICTs that have a used glyph.

## Non-Goals

- `CFF2` (variable) outlines and font collections.
- Removing unused subroutines.
- Glyph bounding boxes for CFF fonts: `GetGlyphBounds` returns an empty box, because that needs a charstring interpreter.
- The deprecated `seac` form of `endchar` (accented glyphs composed from two others). OpenType CFF fonts do not use it.
