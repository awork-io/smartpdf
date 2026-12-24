# Roadmap

Every milestone is a **vertical slice** that ends **validator-green** (`qpdf --check`, `veraPDF`, and `pdftotext` where applicable). Progress is derived from `docs/specs/STATUS.md`, not tracked manually.

## Milestones

| Milestone | Vertical Slice | Primary Specs | Exit Gate |
|---|---|---|---|
| **M0 — Walking Skeleton** | COS object model & deterministic serializer (PDF 1.7/2.0), single page, minimal TrueType `glyf` embedding (`Type0`/`Identity-H` + `ToUnicode`), `ITextShaper` S0 (`cmap` + `hmtx`), validator Docker image & CI. | `COS-001`, `FNT-001` | `qpdf --check` clean + exact `pdftotext` round-trip in CI. |
| **M1 — Standards-First Hello World** | XMP metadata, bundled CC0 sRGB ICC OutputIntent, PDF/A-2b profile rules, `StructTreeRoot` + `BDC`/`EMC` marked content, PDF/UA-1 baseline, negative preflight tests. | `CNF-001` | `veraPDF` passes both `PDF/A-2b` and `PDF/UA-1` with 0 failed rules. |
| **M2 — Core Layout & Agent Ergonomics** | Declarative AST (`Document`, `Section`, `Heading`, `Paragraph`, `Row`, `Column`, `Box`, `Image`), Fragment Tree, multi-pass pagination (`PageNumber`/`PageCount`), headers/footers (`/Artifact`), UAX #14 line break & UAX #29 graphemes, JPEG passthrough + PNG embedding, structured `Diagnostic`s, `LayoutReport`, generated JSON Schema + C#/JSON byte-parity test. | `LAY-001`, `IMG-001`, `API-001`, `TXT-001` | Corpus passes `qpdf` + `veraPDF` + C#/JSON byte-identical parity + UAX #14/#29 official test files. |
| **M3 — Rich Documents & Typography** | Tables (tracks, repeating `HeaderRows`, spans, `TH` scope), lists, links, document outlines/bookmarks, general OpenType `GSUB`/`GPOS` lookup engine (`kern`, `liga`, `GDEF`), CFF/OTF embedding. | `LAY-002`, `TXT-002`, `FNT-002` | `veraPDF` PDF/UA-1 table/list/link checks green + `hb-shape` parity on Latin/Cyrillic/Greek corpus. |
| **M4 — E-Invoicing & PDF 2.0** | Embedded files & Associated Files (`/AF`), PDF/A-3b, Factur-X / ZUGFeRD profile, PDF 2.0, PDF/A-4, PDF/UA-2. | `CNF-002`, `DOC-002` | `veraPDF` PDF/A-3b/4 & PDF/UA-2 green + Mustang Factur-X validator green + Arlington grammar check. |
| **M5 — Security & Interactive Forms** | AES-256 encryption (PDF 2.0), permissions, AcroForms (text, checkbox, radio, dropdown, appearance streams). | `COS-002`, `DOC-003` | `qpdf --check` + decryption round-trip + AcroForm validator checks. |
| **M6 — Signatures, BiDi & SVG** | `SmartPdf.Signatures` (PAdES B-B/B-T/B-LT/B-LTA via incremental updates), UAX #9 BiDi + Hebrew & Arabic shaping, `SmartPdf.Svg` (SVG -> Canvas display list). | `SIG-001`, `TXT-003`, `SVG-001` | `pdfsig` valid signatures + `BidiTest.txt` + `hb-shape` Arabic/Hebrew parity. |
| **M7 — End-to-End E-Invoicing** | `SmartPdf.EInvoice`: typed invoice, CII XML (Factur-X / ZUGFeRD / XRechnung), one-line hybrid PDF/A-3b. | `EINV-001` | Mustang valid for hybrid PDF and XML + `veraPDF` 3b/UA-1 + `qpdf --check`. |

## Explicit Non-Goals (v1.0)

- **No PDF rasterizer / viewer** (SmartPdf creates PDFs; rendering to pixels is test-only via external tools).
- **No PDF reader / parser / editor in v1.0** (`Cos` keeps the object model separate from serialization so a reader can be added later without redesign).
- **No color-space conversion engine** (colors pass through in their declared sRGB, CMYK, ICC, or Spot space).
- **No HTML/CSS input** (use the typed declarative AST / JSON Schema).
- **No legacy PDF/A-1, XFA forms, or linearization** in v1.0.
- **No Indic / Universal Shaping Engine (USE) in pure C# for v1.0** (supported via the public `ITextShaper` escape hatch with an optional HarfBuzz plug-in).
