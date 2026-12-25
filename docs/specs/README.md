# Specifications Guide

Every feature in SmartPdf starts as a concise Markdown specification in `docs/specs/<area>/`.

## Directory Layout

| Area | Prefix | Scope |
|---|---|---|
| `cos/` | `COS` | PDF object model, serialization, reading, xref/object streams, filters, encryption, incremental updates |
| `fonts/` | `FNT` | OpenType parsing, subsetting, Type0/Identity-H embedding, `ToUnicode` CMaps |
| `text/` | `TXT` | Shaping contract (`ITextShaper`), UAX #14/#29/#9, GSUB/GPOS |
| `imaging/` | `IMG` | JPEG passthrough, PNG parsing/soft masks, SVG display list |
| `content/` | `CNT` | Content streams, graphics state, color spaces, XObjects, `BDC`/`EMC` marked content |
| `document/` | `DOC` | Catalog, pages, XMP, structure tree, outlines, links, `/AF` embedded files, AcroForms |
| `conformance/` | `CNF` | PDF/A-2b/3b/4, PDF/UA-1/2, Factur-X profiles and preflight rules |
| `layout/` | `LAY` | Measure/paginate engine, Fragment Tree, tables, lists, headers/footers |
| `api/` | `API` | Public AST records, `NodeList<T>`, JSON Schema parity, diagnostics, `LayoutReport` |
| `signatures/` | `SIG` | PAdES digital signatures via incremental updates (`SmartPdf.Signatures`) |
| `einvoice/` | `EINV` | ZUGFeRD / Factur-X / XRechnung CII XML and hybrid invoices (`SmartPdf.EInvoice`) |

## Requirement ID Format

- File name: `<AREA>-<NNN>-<kebab-slug>.md` (e.g. `COS-001-writer-and-objects.md`)
- Requirement ID: `<AREA>-<NNN>/R<n>` (e.g. `COS-001/R1`)
- Status values: `draft` | `accepted` | `implemented` | `verified`
- Verification methods: `unit` | `validator:<tool>` | `golden` | `oracle:<name>`

## Spec Template

```markdown
# <AREA>-<NNN>: <Title>

- **Status:** draft | accepted | implemented | verified
- **Milestone:** M0
- **Dependencies:** none | COS-001
- **Normative References:** ISO 32000-2 §7.5 (cite clauses only; never paste ISO text)

## Summary

Short 2–3 sentence overview of what this spec covers.

## Requirements

- **<AREA>-<NNN>/R1** *(unit, validator:qpdf)*: The writer shall ...
- **<AREA>-<NNN>/R2** *(validator:verapdf)*: ...

## Non-Goals

- Explicitly list out-of-scope items for this spec.
```

## Linking Specs to Tests

Tag xUnit tests with `[Spec("COS-001/R1")]` (one or more attributes per test method). See [STATUS.md](STATUS.md) for current traceability.
