# API-002: Ergonomics and Default Fonts

- **Status:** verified
- **Milestone:** M2
- **Dependencies:** API-001, LAY-001, LAY-002, CNF-001, FNT-001
- **Normative References:** ISO 14289-1, ISO 19005-2 (cite clauses only)

## Summary

Makes documents shorter to write in C# and in JSON, and renders text without any font setup.
The canonical object model does not change: shorthand is only another spelling of the same records.

## Requirements

- **API-002/R1** *(unit)*: JSON shall accept a plain string as a text run in `inlines` and as a cell in `cells`, and shall write that form for a `TextRun` without styles and for a cell that holds one such paragraph and nothing else. `paragraph`, `heading`, list items and cells shall accept `"text"` instead of `inlines` or `content`; both together are an error. `doc == FromJson(ToJson(doc))` and byte-identical rendering shall hold.
- **API-002/R2** *(unit)*: A `double` shall convert implicitly to a `Length` in points.
- **API-002/R3** *(unit)*: `Theme.Styles` shall map names to text styles. `StyleName` on `Paragraph`, `Heading`, `TextRun`, `Strong`, `Emphasis` and `Link` shall apply after the theme and inherited styles and before the node's own `Style`. An unknown name shall produce a diagnostic with the JSON Pointer of the `styleName`.
- **API-002/R4** *(unit, validator:qpdf, validator:verapdf)*: The `SmartPdf` package shall render a document with regular and bold text without any font setup, using Noto Sans from `SmartPdf.Fonts.Default`: headings and strong text without a font family use `RenderOptions.DefaultBoldFont`. The output shall pass `qpdf --check` and veraPDF `2b` and `ua1`.
- **API-002/R5** *(unit)*: `SmartPdf.Core` shall contain no font data. `SmartPdf.Fonts.Default` shall carry the OFL 1.1 license of its fonts, and both new packages shall be AOT, trim and browser safe.

## Diagnostics

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-STY-001` | Error | A `StyleName` is not in `Theme.Styles`. The text is painted without it. |

Ambiguous or incomplete shorthand is invalid JSON and reported as `SPDF-JSON-001`.

## Non-Goals

- Italic faces, font fallback chains and scripts that Noto Sans does not cover.
- Named box or table styles.
