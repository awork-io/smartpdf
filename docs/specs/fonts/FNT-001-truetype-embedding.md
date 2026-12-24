# FNT-001: TrueType Font Parsing, Subsetting & Type0 Embedding

- **Status:** verified
- **Milestone:** M0
- **Dependencies:** COS-001
- **Normative References:** ISO 32000-2 §9.6–§9.10; OpenType Specification (`head`, `hhea`, `maxp`, `hmtx`, `cmap`, `loca`, `glyf`, `name`, `OS/2`, `post`)

## Summary

Defines the single font embedding pipeline for TrueType (`glyf`) fonts: pure C# parsing, retained-GID subsetting, `Type0` / `CIDFontType2` (`Identity-H`) embedding, `ToUnicode` CMap generation, and the Day-1 `ITextShaper` glyph-run contract.

## Requirements

- **FNT-001/R1** *(unit)*: `SmartPdf.Core.Fonts` shall parse TrueType (`sfnt` / `glyf`) tables in pure C# with zero PDF dependencies and extract glyph metrics (`hmtx`), bounding boxes, and Unicode-to-GID mappings (`cmap` format 4 and 12).
- **FNT-001/R2** *(unit)*: `ITextShaper` shall return positioned glyph runs (`GlyphId`, `AdvanceX`, `OffsetX`, `OffsetY`, `ClusterIndex`) from Day 1; the S0 shaper shall map Unicode scalar values via `cmap` + `hmtx`.
- **FNT-001/R3** *(unit, validator:qpdf)*: Font embedding shall exclusively use `Type0` + `CIDFontType2` with `Identity-H` encoding, embedded `/FontFile2` stream, accurate `/W` widths array, and `/CIDToGIDMap /Identity`.
- **FNT-001/R4** *(unit, validator:qpdf)*: TrueType subsetting shall retain original glyph IDs while emptying unused `glyf` outlines (preserving composite glyph dependencies) and updating `loca`/`glyf` cleanly.
- **FNT-001/R5** *(validator:pdftotext, validator:verapdf)*: Every embedded font shall include a valid `/ToUnicode` CMap mapping used GIDs back to exact UTF-16BE Unicode sequences so `pdftotext` round-trips all rendered text verbatim.

## Non-Goals

- Standard 14 fonts or legacy 8-bit simple fonts.
- CFF/OTF charstring subsetting (covered in M3 / `FNT-002`).
- OpenType GSUB/GPOS shaping (covered in M3 / `TXT-002`).
