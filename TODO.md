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
- [x] **M2.2 Wave A — Public Declarative AST + JSON Schema (`API-001`) & Vector Content Primitives (`CNT-001`)** *(this commit)*
  - `API-001` (`implemented`): Public immutable C# record AST, AOT-safe `System.Text.Json` source-gen serializer (deny-by-default resources), and drift-tested `schema/smartpdf.schema.json`.
  - `CNT-001` (`verified`): Vector drawing operators (`SaveState`/`RestoreState`, clipping, RGB/Gray/CMYK, `/ExtGState` opacity wired into `DocumentBuilder`, rectangles, rounded rectangles, lines, per-side borders) verified with `qpdf`, `veraPDF 2b + ua1`, and `mutool`.
- [x] **M2.2 Wave B — Fragment Tree, Multi-Pass Layout Engine & `SmartPdfRenderer` (`LAY-001`)** *(this commit)*
  - `LAY-001` (`verified`): Immutable Fragment Tree, multi-pass pagination (`KeepTogether`, `KeepWithNext`, `BreakBefore`, `PageNumber`/`PageCount` fixed-point), headers/footers (`/Artifact`), `LayoutReport` telemetry, AST JSON Pointer diagnostics, `SmartPdfRenderer.Render` / `RenderJson`, and byte-identical C# ↔ JSON parity verified with `qpdf`, `veraPDF 2b + ua1`, `pdftotext`, and `mutool`.
- [x] **M3-A — OpenType GSUB/GPOS Shaping (`TXT-002`)** *(this commit)*
  - `TXT-002` (`verified`): Pure C# `GDEF`/`GSUB`/`GPOS`/`kern` parser + `OpenTypeTextShaper` (default shaper in `SmartPdfRenderer`), verified against `hb-shape 8.3.0` (50,654/50,654 lines exact match) and `pdftotext` ligature round-trip.
- [x] **M3-B — Tables, Lists, Links, Outlines & Showcase Invoice (`LAY-002`)** (`43ee5e1`)
  - `LAY-002` (`verified`): `Table` (`TableTrack` `Fr`/`Pt`/`Auto`, spans, repeating `HeaderRows`, `THead`/`TBody`/`TH` scope), `List` (`L`/`LI`/`Lbl`/`LBody`), `Link` (`/Link` annotation + `OBJR`, safe schemes only), heading outlines, and the two-page `tests/corpus/invoice.json`, verified with `qpdf`, `veraPDF 2b + ua1`, `pdftotext` and `mutool`.
- [x] **M3-C — CFF/OTF Font Embedding (`FNT-002`)** *(this commit)*
  - `FNT-002` (`verified`): Pure C# CFF/OTF (`OTTO`) parser & CID-keyed `CffSubsetter` (`CIDFontType0` / `/FontFile3 /CIDFontType0C`), verified against `fontTools` (2,812 glyphs including CJK), `qpdf`, `veraPDF` §6.2.11, `pdftotext`, and `mutool`.
- [x] **M4 — Embedded Files /AF, PDF/A-3b, PDF 2.0, PDF/A-4 & PDF/UA-2 (`CNF-002`)** *(this commit)*
  - `CNF-002` (`verified`): `PdfDocument.Attachments` (`/Filespec`, `/EF`, `/AF`, `/AFRelationship`, pure-C# MD5 `/CheckSum`), `PdfA3b`, `PdfA4`, `PdfUA2` (PDF 2.0 + `http://iso.org/pdf2/ssn` namespaces + XMP extension schemas), verified with `veraPDF` `3b`, `4`, `ua2` (0 failed rules) and `qpdf --check`.

## Next Up (Active Queue)

- [ ] **API Polish & Zero-Config Experience (`API-002`)**
  - Compact agent-friendly JSON shorthand (plain strings inside `inlines`/`cells` and `"text"` shorthand on `paragraph`/`heading`/`cell`).
  - Implicit `double` → `Length` (points) in C# alongside `Length.Mm(...)` / `Length.In(...)`.
  - Named styles in `Theme.Styles` (`StyleName` on text/block nodes) so C# and JSON stay DRY.
  - `SmartPdf.Fonts.Default` (bundled OFL Noto Sans Regular + Bold) + `SmartPdf` zero-config metapackage.
- [ ] **M4-B — Factur-X / ZUGFeRD XMP Extension Schema (`fx:` metadata) + Mustang Validator**
- [ ] **M5 — Security & AcroForms (`COS-002`, `DOC-003`)**
  - AES-256 encryption (PDF 2.0), AcroForms with appearance streams.
- [ ] **M6 — Signatures, BiDi & SVG (`SIG-001`, `TXT-003`, `SVG-001`)**
  - `SmartPdf.Signatures` (PAdES via incremental updates), UAX #9 BiDi + Hebrew/Arabic shaping, `SmartPdf.Svg`.

## Backlog & Polish Notes

- Add a real `dotnet publish -p:PublishAot=true` smoke check job to `.github/workflows/ci.yml`.
- Second showcase: a multi-page executive report in `tests/corpus/`.
- Tables: split a row taller than a page, footer rows (`TFoot`), captions, vertical alignment.
- Links to headings inside the document, and underlines.
- Decide default OFL font family for `SmartPdf.Fonts.Default` metapackage (`SmartPdf`).
- JPEG follow-up: set `/ColorTransform 0` for rare RGB JPEGs with no Adobe APP14 marker and `R`/`G`/`B` component IDs.
- PNG follow-up: read optional PNG `eXIf` orientation chunk.
- Add `SmartPdf.Core` preflight warning when a font has `IsRestrictedLicense` set outside PDF/A mode.
