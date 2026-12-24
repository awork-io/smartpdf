# CNF-001: PDF/A-2b & PDF/UA-1 Baseline Conformance

- **Status:** verified
- **Milestone:** M1
- **Dependencies:** COS-001, FNT-001
- **Normative References:** ISO 19005-2 (PDF/A-2b); ISO 14289-1 (PDF/UA-1); Matterhorn Protocol 1.1; veraPDF rule sets `2b` and `ua1`

## Summary

Establishes cross-cutting conformance and accessibility from M1 so a minimal document with headings and paragraphs passes both `veraPDF --flavour 2b` and `veraPDF --flavour ua1` with zero failed rules.

## Requirements

- **CNF-001/R1** *(validator:verapdf)*: A PDF/A-2b document shall include valid XMP metadata (`/Metadata` stream on Catalog) declaring `pdfaid:part=2`, `pdfaid:conformance=B`, and matching Dublin Core title/creator fields.
- **CNF-001/R2** *(validator:verapdf)*: A PDF/A-2b document shall embed a CC0 sRGB ICC profile in `/OutputIntents` (`/S /GTS_PDFA1`) and declare deterministic `/ID` entries in the trailer.
- **CNF-001/R3** *(validator:verapdf)*: A PDF/UA-1 document shall declare `pdfuaid:part=1` in XMP, set `/ViewerPreferences << /DisplayDocTitle true >>`, set `/Lang` on the Catalog, and set `/MarkInfo << /Marked true >>`.
- **CNF-001/R4** *(validator:verapdf)*: Every visible page content item in a tagged document shall be wrapped in either a structure element (`BDC`/`EMC` linked via `/MCID` in `/StructTreeRoot` + `/ParentTree`) or marked as `/Artifact`.
- **CNF-001/R5** *(unit, validator:verapdf)*: Preflight validation shall emit structured `Diagnostic` entries (with JSON Pointer path, fix hint, and requirement ID) for missing `Title`, missing `Language`, missing `Image.Alt`, or forbidden PDF/A constructs (such as encryption).
- **CNF-001/R6** *(validator:verapdf)*: Negative preflight tests shall prove that bypassing preflight on a non-compliant document causes `veraPDF` to fail with the expected clause, and enabling preflight emits the corresponding SmartPdf diagnostic.

## Preflight Codes

All are errors with `RequirementId` `CNF-001/R5`; any error means no PDF is produced.

| Code | Profile | Problem |
|---|---|---|
| `SPDF-UA-001` | UA-1 | No title |
| `SPDF-UA-002` | UA-1 | No language |
| `SPDF-UA-003` | UA-1 | Content neither tagged nor marked as an artifact |
| `SPDF-UA-004` | UA-1 | Figure without alternative text (`Image.Alt`) |
| `SPDF-UA-005` | UA-1 | Skipped heading level |
| `SPDF-UA-006` | UA-1 | Invalid language tag |
| `SPDF-UA-007` | UA-1 | Text contains U+0000, U+FEFF, or U+FFFE |
| `SPDF-FNT-001` | A-2b, UA-1 | Missing glyph (`.notdef`) |
| `SPDF-FNT-002` | A-2b, UA-1 | Font licence forbids embedding |
| `SPDF-A-001` | A-2b | Encryption |
| `SPDF-SEC-001` | none | Encryption requested but not supported yet |

## Non-Goals

- PDF/A-3b embedded files / Factur-X (M4 / `CNF-002`).
- PDF/A-4 and PDF/UA-2 (M4 / `CNF-002`).
