# LAY-001: Core Layout and Pagination

- **Status:** verified
- **Milestone:** M2
- **Dependencies:** API-001, CNF-001, CNT-001, TXT-001, IMG-001, FNT-001
- **Normative References:** ISO 32000-2 §14.6–14.8 (marked content, tagged PDF), ISO 14289-1 §7.1

## Summary

`SmartPdfRenderer` turns a `PdfDocument` into PDF bytes. Layout produces an immutable fragment tree of positioned content; PDF emission and `LayoutReport` both read that tree.

## Requirements

- **LAY-001/R1** *(unit)*: Layout shall produce an immutable fragment tree (document, pages, boxes, text, images, dividers) before any PDF is written. `LayoutReport` shall list, per page, each node's JSON Pointer path, bounds in points (origin at the top-left corner of the page), break reason, overflow flag, painted text, resolved text style and resolved font.
- **LAY-001/R2** *(unit)*: Text properties shall resolve in this order: built-in defaults, `Theme.Text`, built-in heading size, the theme entry of the node, the node's style, then `Theme.Strong`/`Theme.Emphasis` and the run's style. Box properties never inherit. Layout shall support every node of API-001. Heading levels outside 1–6 are reported and clamped. Images keep their aspect ratio. Fonts and images are resolved through `ResourceMap` and the host `IResourceResolver`; text without a font family uses `RenderOptions.DefaultFont`.
- **LAY-001/R3** *(unit)*: Content shall flow across pages: between blocks and between wrapped lines. Each section starts a new page. `KeepTogether`, `KeepWithNext` and `BreakBefore` are honoured; a heading is never split and stays with the content after it. Headers and footers repeat on each page inside the margins and are `/Artifact`s. `PageNumber` and `PageCount` are resolved by repeating layout until they are stable, at most six passes.
- **LAY-001/R4** *(unit)*: `SmartPdfRenderer.Render` and `RenderJson` shall return `RenderResult { Pdf, Diagnostics, Layout }` and shall not throw for document data. Diagnostic paths are JSON Pointers into the document. `Pdf` is empty only when the JSON is invalid, a requested conformance profile fails preflight. The same input always gives the same bytes.
- **LAY-001/R5** *(unit, validator:qpdf, validator:verapdf, validator:pdftotext)*: A multi-page styled document (headings, wrapped paragraphs, bordered and shaded rounded boxes, dividers, rows, columns, images with alternative text, headers and footers) shall pass veraPDF `2b` and `ua1` and `qpdf --check`, and `pdftotext` shall return its text exactly.
- **LAY-001/R6** *(unit, validator:mupdf)*: Rendering a C# document and rendering its JSON form shall give byte-identical PDFs, and `mutool draw` shall render every page without warnings.

## Layout Rules

- Coordinates are points. Header, body and footer share the area inside the page margins.
- A column, box or the page body stacks its children. A row places them side by side: `Box` and `Image` widths and `Spacer` sizes are fixed, the rest of the width is shared equally.
- A split box keeps its padding, border, background and corner radius on every part. A box with a fixed height, an image, a divider and a spacer are never split. A spacer that does not fit at a page end is dropped.
- A row splits only if every non-empty column can put something on the current page.
- Images are sized at 96 pixels per inch and shrink to the available width and page height.
- Content that cannot fit is placed anyway and reported (`SPDF-LAY-001`).

## Diagnostics

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-LAY-001` | Warning | Content does not fit its area. |
| `SPDF-LAY-002` | Error | Heading level outside 1–6. |
| `SPDF-LAY-003` | Error | A length, font size, line height or page size is not usable. |
| `SPDF-LAY-004` | Warning | Page fields did not become stable. |
| `SPDF-LAY-005` | Warning | The document has no sections; one blank page is written. |
| `SPDF-LAY-006` | Error | A node is missing or nested deeper than 64 levels. |
| `SPDF-FNT-003` | Error | No font for a text; the text is left out. |
| `SPDF-FNT-004` | Error | A font resource is missing or is not a TrueType font. |
| `SPDF-FNT-005` | Warning | A glyph is missing and no profile is requested (profiles report `SPDF-FNT-001`). |
| `SPDF-IMG-003` | Error | An image resource is missing or is not a JPEG, PNG or, with a vector decoder, SVG. |

## Non-Goals

- Canvas, named styles, widows and orphans. Tables, lists and links are in LAY-002.
- Synthetic bold or italic: a theme or run style names the bold or italic font.
- Right-to-left layout and hyphenation (a soft hyphen (U+00AD) does show a hyphen where a line breaks).
