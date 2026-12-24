# SmartPdf TODO & Handoff Log

> Living engineering tracker so any developer or AI coding agent can pick up immediately.
> Always read [AGENTS.md](AGENTS.md) and [docs/specs/STATUS.md](docs/specs/STATUS.md) alongside this file.

## Completed Milestones (Validator-Verified)

- [x] **M0 — Walking Skeleton** (`0ab793b`)
  - `COS-001` (`verified`): Pure C# COS object model, deterministic PDF 1.7/2.0 writer, Flate streams, placeholder patching, incremental updates, pure-C# SHA-256.
  - `FNT-001` (`verified`): Pure C# TrueType (`sfnt`/`glyf`) parser, retained-GID subsetter, `ITextShaper` S0 (`BasicTextShaper`), `Type0`/`Identity-H` embedding, `/ToUnicode` CMap, `/ActualText` for shared glyphs.
  - Guardrails live: `ArchitectureTests` (pure BCL + downward-only namespaces), `SourceLayoutTests` (one top-level type per file), `SpecTraceabilityTests` (`[Spec]` ↔ `docs/specs/`), `<SupportedPlatform Include="browser" />` (`CA1416` WASM check), `IsAotCompatible` + trim/AOT/single-file analyzers.
- [x] **M1 — Standards-First Hello World** (`1374392`)
  - `CNF-001` (`verified`): XMP metadata (`pdfaid` + `pdfuaid` + PDF/A extension schema), bundled 736-byte CC0 sRGB ICC profile & `/OutputIntents`, `StructTreeRoot` + `/ParentTree` + `BDC`/`EMC` + `/Artifact`, preflight engine + negative `veraPDF` tests.
  - Pinned `veraPDF 1.30.4` (URL + SHA-256) in `tools/validators/Dockerfile`.
- [x] **M2.1 — Text Breaking & Pure C# Image Embedding** *(this commit)*
  - `TXT-001` (`verified`): Pure C# Unicode 18.0.0 grapheme (UAX #29) & line breaking (UAX #14) passing 100% of official Unicode test files, plus glyph-run word wrapper.
  - `IMG-001` (`verified`): Pure C# JPEG passthrough (`/DCTDecode`, EXIF orientation, Adobe CMYK flag, ICC) & PNG parser (Gray/RGB/Indexed/Alpha/16-bit/`tRNS`/`iCCP` + `/SMask`), verified with `qpdf`, `veraPDF 2b + ua1`, and `mutool`.

## Next Up (Active Queue)

- [ ] **M2.2 Wave A — Public Declarative AST + JSON Schema (`API-001`) & Vector Content Primitives (`CNT-001`)** *(parallel)*
  - `API-001`: Public immutable C# record AST (`PdfDocument`, `Section`, `PageSetup`, `PageSize`, `Edges`, `Color`, `TextStyle`, `Theme`, `Heading`, `Paragraph`, `TextRun`, `Strong`, `Emphasis`, `PageNumber`, `PageCount`, `Row`, `Column`, `Box`, `Spacer`, `Image`, `AltText`, `ResourceMap`, `IResourceResolver`), AOT-safe `System.Text.Json` source-gen serializer (deny-by-default resources), and generated drift-tested `schema/smartpdf.schema.json`.
  - `CNT-001`: Vector drawing operators in `SmartPdf.Core.Content` (filled/stroked rectangles, borders, rules/lines, rounded corners, clipping, graphics state stack, RGB/Gray/CMYK colors) for styled layout boxes.
- [ ] **M2.2 Wave B — Fragment Tree, Multi-Pass Layout Engine & `SmartPdfRenderer` (`LAY-001`)**
  - Measure → Paginate → Fixed-Point (`PageNumber`/`PageCount`) layout engine producing an immutable Fragment Tree + `LayoutReport` telemetry.
  - Headers/footers (`/Artifact`), `KeepTogether`, `KeepWithNext`, `BreakBefore`, backgrounds, borders, padding, gaps, alignment.
  - `SmartPdfRenderer.Render(doc)` returning `RenderResult { Pdf, Diagnostics, Layout }` with AST JSON Pointer diagnostics and byte-identical C# ↔ JSON parity verified by `qpdf`, `veraPDF 2b + ua1`, `pdftotext`, and `mutool`.
- [ ] **M3 — Rich Documents & Typography (`LAY-002`, `TXT-002`, `FNT-002`)**
  - `LAY-002`: Tables (column tracks, repeating `HeaderRows`, cell spans, `TH` scope, alternating rows/borders), Lists (`L`/`LI`/`Lbl`/`LBody`), clickable Links (`/Link` annotation + tag), and Document Outlines (bookmarks).
  - `TXT-002`: General OpenType `GSUB`/`GPOS`/`GDEF` lookup engine (`kern`, `liga`), verified against `hb-shape`.
  - `FNT-002`: CFF/OTF font embedding.
  - **Showcase PDFs:** Real multi-page styled Invoice & Executive Report in `tests/corpus/`, visually verified with `mutool` and passing `veraPDF 2b + ua1` + `qpdf --check`.
- [ ] **M4 — E-Invoicing & PDF 2.0 (`CNF-002`, `DOC-002`)**
  - Embedded files & `/AF`, PDF/A-3b, Factur-X / ZUGFeRD (Mustang validator), PDF 2.0, PDF/A-4, PDF/UA-2, Arlington grammar check.
- [ ] **M5 — Security & AcroForms (`COS-002`, `DOC-003`)**
  - AES-256 encryption (PDF 2.0), AcroForms with appearance streams.
- [ ] **M6 — Signatures, BiDi & SVG (`SIG-001`, `TXT-003`, `SVG-001`)**
  - `SmartPdf.Signatures` (PAdES via incremental updates), UAX #9 BiDi + Hebrew/Arabic shaping, `SmartPdf.Svg`.

## Backlog & Polish Notes

- Add a real `dotnet publish -p:PublishAot=true` smoke check job to `.github/workflows/ci.yml`.
- Decide default OFL font family for `SmartPdf.Fonts.Default` metapackage (`SmartPdf`).
- JPEG follow-up: set `/ColorTransform 0` for rare RGB JPEGs with no Adobe APP14 marker and `R`/`G`/`B` component IDs.
- PNG follow-up: read optional PNG `eXIf` orientation chunk.
- Add `SmartPdf.Core` preflight warning when a font has `IsRestrictedLicense` set outside PDF/A mode.
