# CNF-002: Embedded Files, PDF/A-3b (Factur-X), PDF 2.0, PDF/A-4 & PDF/UA-2

- **Status:** verified
- **Milestone:** M4
- **Dependencies:** API-001, CNF-001, LAY-002
- **Normative References:** ISO 32000-2 §7.11 (file specifications), §7.11.4 (embedded files), §14.13 (associated files), §12.3.2.3 (structure destinations), §14.7.4 (namespaces); ISO 19005-3 (PDF/A-3b); ISO 19005-4 (PDF/A-4); ISO 14289-2 (PDF/UA-2); Factur-X 1.0 / ZUGFeRD 2; veraPDF rule sets `3b`, `4` and `ua2`

## Summary

Documents can carry files. A PDF/A-3b document with an XML invoice is the container of Factur-X / ZUGFeRD. PDF/A-4 and PDF/UA-2 write PDF 2.0.

## Requirements

- **CNF-002/R1** *(unit, validator:qpdf, validator:verapdf)*: `PdfDocument.Attachments` shall embed files. An `Attachment` has `Name`, `MimeType`, `Relationship` (`Data`, `Source`, `Alternative`, `Supplement`, `Unspecified`), `ResourceName`, and optionally `Description` and `Modified`. Each is written as a `/Filespec` (`/F`, `/UF`, `/EF`, `/AFRelationship`, `/Desc`) with an `/EmbeddedFile` stream (`/Subtype`, `/Params` with `/Size`, MD5 `/CheckSum` and `/ModDate`), listed in the Catalog's `/Names /EmbeddedFiles` tree (sorted by key bytes) and in its `/AF` array (document order).
- **CNF-002/R2** *(unit, validator:verapdf)*: `PdfA3b` shall declare `pdfaid:part=3` and `pdfaid:conformance=B` in XMP, embed the sRGB output intent, and accept attachments of any MIME type. A document with a `factur-x.xml` attachment shall pass veraPDF `3b` with no failed rule.
- **CNF-002/R3** *(unit, validator:verapdf, validator:qpdf)*: `PdfA4` shall write a `%PDF-2.0` header, declare `pdfaid:part=4` and `pdfaid:rev=2020` without `pdfaid:conformance`, embed the sRGB output intent, and pass veraPDF `4` and `qpdf --check`.
- **CNF-002/R4** *(unit, validator:verapdf, validator:qpdf)*: `PdfUA2` shall write a `%PDF-2.0` header and a structure tree whose elements are in the PDF 2.0 namespace (`http://iso.org/pdf2/ssn`), declare `pdfuaid:part=2` and `pdfuaid:rev=2024` (with an XMP extension schema when a PDF/A profile is also set), use structure destinations for bookmarks, and pass veraPDF `ua2` alone and combined with `PdfA4`.
- **CNF-002/R5** *(unit, validator:verapdf)*: Preflight shall reject impossible profile combinations, attachments the profile does not allow, unusable attachment names, MIME types, relationships and resources, and content that would fail the requested profiles. Negative tests shall prove that bypassing preflight makes veraPDF fail.
- **CNF-002/R6** *(unit)*: The new values shall be part of the JSON form and the schema, and the C# and JSON forms of a document shall render to the same bytes.

## Profiles

| Profiles | Header |
|---|---|
| none, `PdfA2b`, `PdfA3b`, `PdfUA1`, `PdfA2b`+`PdfUA1`, `PdfA3b`+`PdfUA1` | `%PDF-1.7` |
| `PdfA4`, `PdfUA2`, `PdfA4`+`PdfUA2` | `%PDF-2.0` |

Every other combination is rejected: a file declares one PDF/A part and one PDF/UA part, and PDF/A-4 and PDF/UA-2 need PDF 2.0 while PDF/A-2b, PDF/A-3b and PDF/UA-1 need PDF 1.7.

## Attachment Rules

- Bytes come from `Resources`, so external files are read only by the host's resolver.
- `Name` is the file name: not empty, no `/`, `\` or control characters, and unique in the document.
- `MimeType` is `type/subtype` of ASCII letters, digits, `_`, `+`, `.` and `-`.
- `/ModDate` is `Modified`, or `1970-01-01T00:00:00Z` when absent, so that output stays deterministic.
- Attachments are allowed without a profile and with `PdfA3b`, `PdfUA1` and `PdfUA2`. `PdfA2b` and `PdfA4` allow only PDF/A files as attachments, which SmartPdf cannot verify, so it rejects all attachments.
- `PdfUA2` requires a `Description`.

## PDF 2.0 Rules

- Every structure element names the PDF 2.0 namespace.
- `/ListNumbering /None` is written as `/Unordered`, because PDF/UA-2 does not allow `None` on a list with labels.
- With `PdfUA2`, a bookmark is a `GoTo` action with a page destination (`/D`) and a structure destination (`/SD`).
- `PdfUA2` does not require heading levels without gaps (`SPDF-UA-005` applies to `PdfUA1` only).

## Preflight Codes

All are errors; any error means no PDF is produced. The `SPDF-UA-*`, `SPDF-FNT-*`, `SPDF-IMG-*` and `SPDF-A-001` codes of CNF-001 apply to the new profiles of the same family.

| Code | Profile | Problem |
|---|---|---|
| `SPDF-CNF-001` | any | Profiles cannot be combined |
| `SPDF-ATT-001` | any | Attachment name unusable or used twice |
| `SPDF-ATT-002` | any | Invalid MIME type |
| `SPDF-ATT-003` | any | Attachment resource unavailable |
| `SPDF-ATT-004` | A-2b, A-4 | Attachments not allowed |
| `SPDF-ATT-005` | UA-2 | Attachment without description |
| `SPDF-ATT-006` | any | Unknown relationship |
| `SPDF-UA-008` | UA-2 | Private use characters in text (artifacts included), alternative text, link descriptions or attachment names and descriptions |

ISO 14289-2 §8.6 forbids private use characters in every human-readable text string. veraPDF 1.30.4 reports them in `/Alt` but not in link descriptions or attachment names and descriptions, so `SPDF-UA-008` for those has unit tests only.

## Non-Goals

- The Factur-X XMP extension properties (`fx:DocumentType`, `fx:DocumentFileName`, `fx:ConformanceLevel`, `fx:Version`) and validation of the invoice XML. The output is a conforming PDF/A-3b file that carries the XML; invoice software that reads these properties will not detect it as Factur-X yet.
- PDF/A-4f and PDF/A-4e, and attaching PDF/A files to PDF/A-2b or PDF/A-4.
- PDF/A level A and U.
