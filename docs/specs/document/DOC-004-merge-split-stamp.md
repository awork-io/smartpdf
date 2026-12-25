# DOC-004: Merge, Split, Extract and Stamp Existing PDFs

- **Status:** verified
- **Milestone:** M8
- **Dependencies:** COS-001, COS-003, LAY-004, SIG-001
- **Normative References:** ISO 32000-2 §7.7, §8.10, §12.3, §12.5, §12.7

## Summary

`PdfOperations` (and the zero-config `Pdf` facade) builds new PDFs from existing, unencrypted ones: merge several files, split a file into single pages, extract or reorder pages, and stamp a SmartPdf layout onto pages. Every operation rewrites the file from the objects that are reachable from the result, so unused objects are dropped. Input is untrusted: operations report `Diagnostic`s and do not throw for bad files.

## Requirements

- **DOC-004/R1** *(unit, validator:qpdf, validator:pdftotext, validator:mutool)*: `Merge` shall append the pages of all sources in order, copy each source's reachable objects with new numbers, apply inherited `/MediaBox`, `/CropBox`, `/Rotate` and `/Resources` to the page, build one page tree, keep link annotations with their destinations (explicit and named) pointing to the copied pages, and concatenate the bookmarks of all sources. The output shall be `%PDF-2.0` if any source is 2.0, else `%PDF-1.7`. An empty list, or a source that is empty, damaged, encrypted or has no pages, shall give an error diagnostic and no PDF.
- **DOC-004/R2** *(unit, validator:qpdf, validator:pdftotext, validator:mutool)*: `Split` shall give one PDF per page, and `ExtractPages` one PDF with the given 1-based pages in the given order, repeats allowed. Each result shall hold only objects reachable from its pages. Links to a page that was left out shall be removed with a warning; bookmarks to it shall be dropped. A page number outside the document shall give an error diagnostic and no PDF.
- **DOC-004/R3** *(unit, validator:qpdf, validator:pdftotext, validator:mutool)*: `Stamp` shall lay out an overlay, per page or one for all, at the visible size of each selected page (crop box, turned by `/Rotate`), so that `Positioned`, anchors, rotation, opacity, images and the page number and page count fields work. It shall add the overlay as a Form XObject with its own `/Resources`, keep the page content inside a balanced `q … Q`, and paint behind (`Background`) or on top (`Foreground`). Everything else in the document (bookmarks, forms, tags, attachments, metadata) shall stay. URI links in the overlay shall stay clickable.
- **DOC-004/R4** *(validator:qpdf, validator:pdftotext, validator:mutool, validator:pdfsig)*: The results of all operations on SmartPdf documents and on their `qpdf --object-streams=generate` rewrites shall pass `qpdf --check`, extract their text with `pdftotext`, draw with `mutool` without warnings, and be signable with `PdfSigner`.
- **DOC-004/R5** *(unit)*: The README and the agent skill shall show `Pdf.Merge`, `Pdf.Split`, `Pdf.ExtractPages` and `Pdf.Stamp` with C# blocks that compile.

## Behavior

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-OPS-001` | Error | A file cannot be opened: empty, damaged or encrypted. |
| `SPDF-OPS-002` | Error | There are no pages to work with. |
| `SPDF-OPS-003` | Error | A page number is outside the document. |
| `SPDF-OPS-004` | Warning | Merge, split or extract left out tags, attachments, layer settings or page labels. SmartPdf documents are always tagged, so merging them warns. |
| `SPDF-OPS-005` | Warning | Form fields were flattened: their appearance stays, they cannot be filled in. |
| `SPDF-OPS-006` | Warning | Links to pages that were left out were removed. |
| `SPDF-OPS-007` | Warning | The source is signed; the rewrite invalidates its signatures. |
| `SPDF-OPS-008` | Error | Part of a source cannot be read. The PDF is incomplete. |
| `SPDF-OPS-009` | Error | An overlay cannot be used as a stamp, or a result would be too large. |

Problems in an overlay keep their layout codes, with paths under `/overlay`. A form field in a stamp is `SPDF-FRM-005`.

## Non-Goals

- Passwords and encrypted input.
- Incremental stamping: the file is rewritten, so existing signatures do not stay valid. Sign after stamping.
- Keeping PDF/A or PDF/UA conformance. Results are not checked against a profile.
- Carrying tags, form fields, attachments, XMP metadata, output intents, layer settings and page labels through merge, split and extract.
- Removing unused entries from a `/Resources` dictionary that pages share; that needs content parsing.
