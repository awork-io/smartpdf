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

- [x] **API Polish & Zero-Config Experience (`API-002`)** (`4363e7b`, `ec43a1a`)
  - `API-002` (`verified`): JSON string shorthand (`inlines`, `cells`, `"text"`), implicit `double` → `Length`, `Theme.Styles` + `StyleName`, `SmartPdf.Fonts.Default` and `SmartPdf` (`doc.Save`, `doc.WriteTo`, `doc.Render`, `Pdf.Render`, `Pdf.RenderJson`), verified with `qpdf` and `veraPDF 2b + ua1`.
- [x] **M5-A — Pure C# AES-256 PDF 2.0 Encryption (`COS-002`)** *(this commit)*
  - `COS-002` (`verified`): Pure managed C# AES-256 + SHA-384/512 + ISO 32000-2 V=5/R=6 (`CosEncryptionTransform`, `PdfEncryption`, `PdfPermissions`), zero `System.Security.Cryptography` / Blazor WASM safe, verified with NIST FIPS 197, `qpdf --check`/`--decrypt`/`--show-encryption`, Poppler, and MuPDF.
- [x] **M5-B & M4-B — Accessible AcroForms & Complete Factur-X XMP (`DOC-003`)** *(this commit)*
  - `DOC-003` (`verified`): `TextField`, `CheckBox`, `Dropdown` with `/AP` normal appearance streams and PDF/UA `Form`/`OBJR` tags (`veraPDF 2b/3b/4/ua1/ua2`, `qpdf`, `mutool`), plus complete Factur-X 1.0 `fx:` XMP extension schema (`FacturXMetadata`, all 5 conformance levels, `veraPDF 3b + ua1`).

- [x] **M6 — Signatures, BiDi & SVG (`SIG-001`, `TXT-003`, `SVG-001`)** *(this commit)*
  - `SIG-001` (`verified`): `SmartPdf.Signatures` (`PdfSigner.Sign` PAdES B-B via incremental updates + `RenderResult.Revision`), verified with `qpdf`, `pdfsig -nocert` (RSA/ECDSA/PDF 1.7/2.0/twice-signed), tamper detection, and `veraPDF 2b`.
  - `TXT-003` (`verified`): Pure-C# UAX #9 BiDi (all 91,707 `BidiCharacterTest` + 770,241 `BidiTest` Unicode 18 cases!) + Arabic joining + `GPOS` MarkToBase/MarkToLigature/MarkToMark + contextual `GSUB 6`/`GPOS 8`, matching `hb-shape` on Hebrew & Arabic.
  - `SVG-001` (`verified`): `SmartPdf.Svg` pure-C# SVG-to-vector Form XObject importer (paths/arcs/transforms/transparency groups/`use`-bomb guard), verified with `qpdf`, `veraPDF 2b + ua1`, and `mutool`.

- [x] **M7 — E-Invoicing (`SmartPdf.EInvoice` + Mustang Validator)** *(this commit)*
  - `EINV-001` (`verified`): typed `EInvoice` model, pure-C# CII D16B writer (Factur-X Minimum, Basic WL, Basic, EN 16931, XRechnung 3.0) with business-rule diagnostics, one-line `doc.WithEInvoice(invoice)` for hybrid PDF/A-3b, verified with Mustang 2.27.0 (pinned), `veraPDF 3b + ua1` and `qpdf`.

- [x] **M9 — Layers and Positioning (`LAY-004`)** *(this commit)*
  - `LAY-004` (`verified`): full-page `Section.Background`/`Foreground` (artifacts), `Positioned` (`Anchor`, offsets, size, clockwise `Rotation`) and `Stack` overlays, verified with `qpdf`, `veraPDF 2b + ua1` and `mutool` pixel checks on a DIN 5008 letterhead.

- [x] **M8-A — Reading Existing PDFs (`COS-003`)**
  - `COS-003` (`verified`): Pure-C# `CosReader.TryOpen` → `CosDocument`/`CosPage` (classic, stream and hybrid cross-references, object streams, predictors, flattened page tree, bounded for untrusted input), verified against `qpdf` object by object on its own rewrites of signed and updated SmartPdf files.

- [x] **M8-B — Merge, Split, Extract & Stamp (`DOC-004`)**
  - `DOC-004` (`verified`): `PdfOperations` / `Pdf.Merge`, `Split`, `ExtractPages`, `Stamp` on top of `CosReader` (reachable-object copy, named destinations, bookmarks, form flattening, overlay as Form XObject), verified with `qpdf`, `pdftotext`, `mutool` pixel comparisons and `pdfsig`.

- [x] **M10 — Factur-X on Existing PDFs (`DOC-005`)**
  - `DOC-005` (`verified`): `PdfOperations` / `Pdf.AttachFacturX`, `ReadFacturX` and `CheckPdfA3b` for invoice PDFs from other systems, verified with `veraPDF 3b` (also the negative cases), Mustang, `qpdf` and `mutool`.

- [x] **M11 — Truncation, Clipping & Render Limits (`LAY-005`)**
  - `LAY-005` (`verified`): `Paragraph.MaxLines` with ellipsis, `BoxStyle.Clip` following `CornerRadius`, `RenderOptions.MaxPages` and `CancellationToken`, plus the `07-project-timeline-gantt` gallery sample, verified with `qpdf`, `veraPDF 2b + ua1`, `pdftotext` and `mutool` pixel checks.

- [x] **M12 — v0.3.0: SVG Clip Paths & Text, Brand Fonts (`SVG-001/R8–R9`, `API-003`)**
  - `SVG-001` (`verified`): `<clipPath>` as real PDF clip paths, `<text>`/`<tspan>` as searchable PDF text in the document's fonts (`SvgWriteOptions` for `SvgPdfWriter`), verified with `qpdf`, `veraPDF 2b + ua1` (and `4 + ua2` for text), `pdftotext` and `mutool` pixel checks.
  - `API-003` (`verified`): `Border.All`, `Edges.Only`, `PageSize.Landscape()`, `RenderOptions.WithFonts`.

## Next Up (Active Queue)

Nothing is scheduled. Pick from the backlog.

## Backlog & Polish Notes

- SVG text: `dominant-baseline`, strokes and gradients on text, and `font-family` mapped to `Resources` are not supported. A `clipPath` of several shapes cannot mix in `evenodd`.
- `AttachFacturX`: not yet tried on a real billing-provider invoice; only on SmartPdf and Chromium output.
- `CheckPdfA3b`: not checked are font programs (widths, encodings, `/CIDSet`), blending spaces and XMP extension schemas.
- Operations: merge tag trees, AcroForm fields, attachments and page labels instead of dropping or flattening them.
- Operations: prune shared `/Resources` on split (needs content parsing); cache bookmarks across the pages of one `Split`.
- Reader: `SmartPdf.Signatures` still has its own small `CosParser`/`PdfRevisionReader`; move it to `CosReader`.
- Reader: no repair of damaged files (wrong `/Length` or offsets) and only `/FlateDecode`; widen if real files need it.
- E-invoicing: invoice period, preceding invoice reference (corrections), prepaid amount, line-level allowances, seller tax number without VAT ID, VAT categories `K`/`G`/`O`.
- Wire `PdfEncryption` into `RenderOptions` / `DocumentBuilder` (selecting PDF 2.0 and rejecting PDF/A + encryption).
- Fix empty compressed `CosStream` writing 0 bytes (so `mutool` accepts empty Flate streams).
- Add a real `dotnet publish -p:PublishAot=true` smoke check job to `.github/workflows/ci.yml`.
- Second showcase: a multi-page executive report in `tests/corpus/`.
- Layers: split a `Stack` across pages (it moves as a whole today).
- Tables: split a row taller than a page, footer rows (`TFoot`), captions, vertical alignment.
- Links to headings inside the document, and underlines.
- `MaxPages` is checked while pages are filled; a huge document is still measured first. Use the `CancellationToken` for a time limit.
- `SmartPdf.Fonts.Default`: the Bold face (2.000, 2015) is older than Regular (2.007); take both from one Noto release.
- JPEG follow-up: set `/ColorTransform 0` for rare RGB JPEGs with no Adobe APP14 marker and `R`/`G`/`B` component IDs.
- PNG follow-up: read optional PNG `eXIf` orientation chunk.
- Add `SmartPdf.Core` preflight warning when a font has `IsRestrictedLicense` set outside PDF/A mode.
