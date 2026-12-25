# Architecture

SmartPdf is a **creation-first, pure managed .NET** PDF engine built around a single core assembly layered by namespace, a fragment-tree seam between layout and PDF emission, and cross-cutting tagging and conformance.

## Package Strategy

Ship few NuGet packages. Split a package only when a component has different dependencies, large data assets, or a distinct audience:

| Package | Contents | Why separate |
|---|---|---|
| `SmartPdf.Core` | Full engine: COS, Fonts, Text, Imaging, Content, Document, Conformance, Layout, Model, JSON, Diagnostics | Single assembly; avoids freezing premature `public` internal seams. Zero non-BCL dependencies. |
| `SmartPdf.Fonts.Default` | Noto Sans Regular and Bold (SIL OFL 1.1) | Keeps font binaries and OFL license separate from the Apache-2.0 engine. |
| `SmartPdf` | `SmartPdf.Core` + `SmartPdf.Fonts.Default` and the `Pdf.Render` entry point | Zero-config "hello world" experience. |
| `SmartPdf.Signatures` *(M6)* | PAdES digital signatures | Depends on `System.Security.Cryptography.Pkcs` (not available on all targets). |
| `SmartPdf.Svg` *(M6)* | SVG-to-Canvas display list importer | Independent long-tail feature set. |
| `SmartPdf.EInvoice` *(M7)* | ZUGFeRD / Factur-X / XRechnung invoice model, CII XML, `WithEInvoice` | Business domain with its own code lists and rules; BCL only. |

`System.Text.Json` source generation lives inside `SmartPdf.Core` because C# <-> JSON parity is a core contract, not an add-on.

## Namespace Layering (Inside `SmartPdf.Core`)

Dependencies point **downward only** and are enforced by `ArchitectureTests`:

```text
Model / Json / Diagnostics   (Public immutable AST, JSON Schema/serializer, diagnostics)
          │
          ▼
        Layout               (AST -> multi-pass Measure/Paginate -> Fragment Tree + LayoutReport)
          │
          ▼
     Conformance             (Profiles as rule sets & preflight checks; PDF/A, PDF/UA policies)
          │
          ▼
       Document              (Catalog, Pages, XMP, Outlines, Annotations, Structure Tree, /AF, Forms, OutputIntents)
          │
          ▼
       Content               (Content-stream builder, graphics state, color spaces, XObjects, shadings, BDC/EMC)
      ╱   │   ╲
     ▼    ▼    ▼
    Cos  Text  Imaging       (Cos: PDF objects/serializer/reader/filters/encryption seam)
          │                  (Text: UAX #14/#29/#9, GSUB/GPOS shaping; Fonts: OpenType parse/subset)
          ▼                  (Imaging: JPEG/PNG header & stream parsing — no pixel rasterizer)
        Fonts
```

Key boundary rules:
- `Fonts`, `Text`, and `Imaging` **know nothing about PDF** (`Cos`, `Content`, `Document`).
- `Cos` separates the **object model** (`CosObject` hierarchy with byte strings) from the **serializer** (`CosWriter`) and the **reader** (`CosReader`, COS-003), which share it. The reader treats input as untrusted and bounds all work.
- `Cos` supports **placeholder reservation + patching** and **incremental updates** (needed for PAdES signatures) plus a **per-object transform seam** (needed for AES-256 encryption).

## Rendering Pipeline

```text
PdfDocument (C# AST or JSON)
   │
   ├─► 1. Preflight & Resource Resolution
   │      Validate AST structure, named resources, and Conformance profile rules -> Diagnostics
   │
   ├─► 2. Shaping & Layout (Measure -> Paginate -> Fixed-Point Pass for PageNumber/PageCount)
   │      Produces an immutable Fragment Tree (pages, positioned boxes, glyph runs, semantic roles, break reasons)
   │      + LayoutReport telemetry
   │
   ├─► 3. Document & Content Emission
   │      Walks Fragment Tree -> emits Content streams with BDC/EMC marked content
   │      + Structure Tree (PDF/UA) + XMP + OutputIntents + Font Subsets (Type0/Identity-H + ToUnicode)
   │
   └─► 4. COS Serialization
          Deterministic byte stream -> RenderResult { Pdf, Diagnostics, Layout }
```

### Why the Fragment Tree Seam Matters
- **Layout unit tests** assert exact box positions, page breaks, and overflows without parsing PDF bytes.
- **Layout telemetry (`LayoutReport`)** is derived directly from the Fragment Tree.
- **Accessibility (PDF/UA)** attaches naturally: semantic layout nodes (`Heading`, `Paragraph`, `Table`, `List`, `Figure`, `Link`) emit structure elements alongside marked content (`MCID`), while headers/footers emit `/Artifact` automatically.

## Cross-Cutting Contracts

1. **Glyph-Run Contract (Day 1):** `ITextShaper.Shape(text, font, options)` (options carry script, direction, and features) returns glyph IDs, advances, offsets, and UTF-16/Unicode clusters. Everything downstream operates on glyph runs — never raw strings — and emits `/ActualText` from clusters.
2. **One Font Embedding Path:** Always Type0 (`CIDFontType2` / `CIDFontType0`) with `Identity-H`, embedded subset, and `ToUnicode` CMap. No Standard 14 or simple 8-bit fonts. Retain original GIDs in v1 (unused glyphs emptied) so content streams can be written before subset finalization.
3. **Color Management:** Color spaces (`ICCBased`, `Separation`, `DeviceN`) live in `Content`; `OutputIntent` lives in `Document`; profile rules live in `Conformance`. Colors pass through in their declared space (no color-space conversion engine); bundle a CC0 sRGB ICC profile for PDF/A.
4. **Determinism:** No wall-clock timestamps or random IDs in output bytes unless explicitly supplied in `Metadata`.
