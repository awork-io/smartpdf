# API-003: AST Ergonomics and Brand Fonts

- **Status:** verified
- **Milestone:** M12
- **Dependencies:** API-001, API-002, FNT-001, FNT-002
- **Normative References:** ISO 19005-2 §6.2.11 (font embedding)

## Summary

Small factory helpers for C# documents, and one call to set your own typeface. The model, its JSON form and existing
code do not change.

## Requirements

- **API-003/R1** *(unit)*: `Border.All(width, color)` shall equal a `Border` with that `Width` and `Color`; the color is black when not given.
- **API-003/R2** *(unit)*: `Edges.Only(top, right, bottom, left)` shall set the named sides and leave the others zero.
- **API-003/R3** *(unit)*: `PageSize.Landscape()` shall return the size with width and height swapped.
- **API-003/R4** *(unit, validator:qpdf, validator:verapdf, validator:pdftotext)*: `RenderOptions.WithFonts(regular, bold, italic)` shall set all three default fonts, so that a missing bold or italic face is painted in `regular` and no other typeface is mixed in, also with the `SmartPdf` package and in SVG text. A document in an OpenType (CFF) font shall pass `qpdf --check` and veraPDF `2b` and `ua1`.

## Non-Goals

- Font collections with more weights, fallback chains and loading fonts from a path: the engine reads no files.
