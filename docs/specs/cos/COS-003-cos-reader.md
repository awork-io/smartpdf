# COS-003: Pure-C# COS Reader for Existing PDFs

- **Status:** verified
- **Milestone:** M8
- **Dependencies:** COS-001
- **Normative References:** ISO 32000-1 §7.2–7.5, §7.7.3; ISO 32000-2 §7.2–7.5, §7.7.3

## Summary

`CosReader` opens an existing PDF into the COS object model: lexer and parser, classic and compressed cross-references, object streams and a flattened page tree. The input is untrusted: opening never throws and all work is bounded.

## Requirements

- **COS-003/R1** *(unit)*: The parser shall read every COS object type (null, boolean, integer, real, name with `#XX` escapes, literal string with balanced parentheses and escapes, hexadecimal string with an odd digit count, array, dictionary, stream, indirect reference), treat `%` comments and the six PDF white-space bytes as separators, and read `n g obj … endobj` definitions. A dictionary entry with a `null` value shall count as absent.
- **COS-003/R2** *(unit, validator:qpdf)*: The reader shall find the `%PDF-` header and the last `startxref`, and read classic cross-reference tables with several subsections, free entries and `/Prev` chains, cross-reference streams (`/W`, `/Index`, entry types 0–2), hybrid files (`/XRefStm`) and object streams (`/N`, `/First`, `/Extends`). `/FlateDecode` data with PNG or TIFF predictors shall be decoded. The newest entry of an object number shall win, including a free entry.
- **COS-003/R3** *(unit)*: `CosReader.TryOpen` shall return a `CosDocument` with the version (header, or a later catalog `/Version`), the trailer, the catalog, reference resolution and the pages of the flattened page tree, with inherited `/MediaBox`, `/CropBox`, `/Rotate` and `/Resources` and the page content streams. A reference to an undefined object shall resolve to `null`. Encrypted files shall be rejected with a message that says so.
- **COS-003/R4** *(unit)*: `TryOpen` and the `CosDocument` accessors shall not throw or hang on truncated, mutated or hostile input. Limits apply to the nesting and page tree depth (64), the cross-reference chain (256 sections), the number of entries, values and content streams, decompression (64 MB per stream, 256 MB of cross-reference and object streams per document) and the bytes parsed from overlapping objects. Cycles in `/Kids`, `/Prev`, `/Extends`, `/Length` and reference chains shall end.
- **COS-003/R5** *(validator:qpdf)*: The reader shall open documents that SmartPdf wrote, their `qpdf --object-streams=generate` and `--linearize` rewrites, and signed or incrementally updated files, and agree with qpdf on pages, objects and content.

## Non-Goals

- Encrypted files (no password handling).
- Repair of damaged files: no object scan when the cross-reference data is wrong, and no recovery from a wrong `/Length`.
- Filters other than `/FlateDecode`. Page content with other filters is exposed still encoded; `TryDecodeStream` reports the filter.
- Text extraction, content-stream parsing, and merging or editing pages.
