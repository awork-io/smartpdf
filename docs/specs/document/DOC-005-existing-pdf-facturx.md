# DOC-005: Factur-X on Existing PDFs and PDF/A-3b Check

- **Status:** verified
- **Milestone:** M10
- **Dependencies:** COS-003, CNF-002, DOC-003, DOC-004, EINV-001
- **Normative References:** ISO 19005-3, ISO 32000-1 §7.11, §12.5 and §14.3, Factur-X 1.0 / ZUGFeRD 2.3

## Summary

An invoice PDF that another system produced (for example a billing provider) becomes a PDF/A-3b Factur-X (ZUGFeRD) file: `AttachFacturX` embeds the XML and adds what PDF/A-3b asks of the container. `ReadFacturX` reads the XML back. `CheckPdfA3b` finds the usual reasons why an existing file is not PDF/A-3b, without external tools.

## Requirements

- **DOC-005/R1** *(unit, validator:qpdf, validator:verapdf, validator:mustang)*: `PdfOperations.AttachFacturX` (and `Pdf.AttachFacturX`) shall rewrite an existing, unencrypted PDF as `%PDF-1.7` with all objects reachable from its catalog (pages, inherited attributes, fonts, images, annotations, forms, bookmarks, tags, other attachments and `/Info`). It shall embed the XML as `factur-x.xml` (`xrechnung.xml` for `XRechnung`) with MIME type `text/xml`, `/Params` with `/Size`, MD5 `/CheckSum` and `/ModDate`, and `/AFRelationship` `Alternative` (`Data` for `Minimum` and `BasicWL`), listed in `/Names /EmbeddedFiles` and the catalog `/AF`. An earlier invoice with the same name, or with the name the source XMP gives, shall be replaced. It shall write uncompressed XMP with `pdfaid:part` 3, `pdfaid:conformance` B and the `fx:` extension schema, keeping title, author, subject, keywords, creator tool, producer and dates of the source; keep a `/GTS_PDFA1` output intent or add the sRGB one; set the Print flag on `/Link` annotations unless turned off; and write a trailer `/ID`. The same input shall give the same bytes. The result shall be checked with R3 unless turned off; its errors make the operation fail. Unusable input shall give a diagnostic and no PDF.
- **DOC-005/R2** *(unit)*: `PdfOperations.ReadFacturX` (and `Pdf.ReadFacturX`) shall read `fx:ConformanceLevel` and `fx:DocumentFileName` from the catalog XMP, find the file of that name in `/AF` or `/Names /EmbeddedFiles`, remove `/FlateDecode` and return exactly the embedded bytes. A file without Factur-X metadata, a missing or unreadable XML, and a file that cannot be opened shall give an error diagnostic. An unknown conformance level shall give a warning and no profile.
- **DOC-005/R3** *(unit, validator:verapdf)*: `PdfOperations.CheckPdfA3b` (and `Pdf.CheckPdfA3b`) shall report, for an existing PDF: encryption; a header that is not `%PDF-1.n`; a missing trailer `/ID`; missing or non-PDF/A-3 XMP metadata; device colours without a matching `/GTS_PDFA1` output intent; a font in the resources of a page, form, pattern or annotation appearance that is not embedded, or an embedded CIDFontType2 without `/CIDToGIDMap`; an annotation (other than `Popup`) without the Print flag, with `Hidden`, `Invisible`, `NoView` or `ToggleNoView`, without an appearance (other than `Link`), or of a forbidden subtype; JavaScript, forbidden actions and forbidden additional actions; an embedded file without `/F`, `/UF`, `/AFRelationship`, a MIME `/Subtype` or an `/AF` association; LZW or external streams, interpolated images, `/NeedAppearances` and XFA.
- **DOC-005/R4** *(validator:qpdf, validator:verapdf, validator:mustang)*: A plain PDF whose link annotation has no Print flag, also as rewritten by `qpdf`, shall after `AttachFacturX` with an EN 16931 XML pass `CheckPdfA3b`, `veraPDF --flavour 3b`, Mustang and `qpdf --check`, and `ReadFacturX` shall return the XML byte for byte.

## Behavior

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-OPS-001` | Error | The file cannot be opened. |
| `SPDF-OPS-007` | Warning | The source is signed; the rewrite invalidates its signatures. |
| `SPDF-OPS-008` | Error | Part of the source cannot be read. |
| `SPDF-ATT-001` | Error | The XML file name is not a plain file name. |
| `SPDF-FX-003` | Error / Warning | A value of the Factur-X metadata is missing or unknown. |
| `SPDF-FX-004` | Error | The file has no Factur-X metadata. |
| `SPDF-FX-005` | Error | The XML that the metadata names is not attached. |
| `SPDF-FX-006` | Error | The attached XML cannot be decoded. |
| `SPDF-FX-007` | Error | There is no XML to attach. |
| `SPDF-PDFA-001` | Error | The file is encrypted. |
| `SPDF-PDFA-002` | Error | The header or trailer does not fit PDF/A-3. |
| `SPDF-PDFA-003` | Error | XMP metadata is missing, unreadable or does not declare PDF/A-3. |
| `SPDF-PDFA-004` | Error | Device colours without a matching output intent. |
| `SPDF-PDFA-005` | Error | A font is not embedded completely. |
| `SPDF-PDFA-006` | Error | An annotation does not fit PDF/A. |
| `SPDF-PDFA-007` | Error | A script or a forbidden action. |
| `SPDF-PDFA-008` | Error | An embedded file lacks a required entry. |
| `SPDF-PDFA-009` | Error | Another forbidden feature. |

## Non-Goals

- `CheckPdfA3b` is not a full validator. It does not check font programs (widths, encodings, `/CIDSet`), transparency blending spaces, XMP extension schemas or content operator limits. A clean result does not replace `veraPDF`.
- Repairing other PDF/A problems, such as embedding missing fonts or converting colours.
- Checking the XML against the profile; use `SmartPdf.EInvoice` to create it.
- Encrypted input, and keeping existing signatures valid. Sign after attaching.
- Reading the `zf:` metadata of ZUGFeRD 1.0 and 2.0.
