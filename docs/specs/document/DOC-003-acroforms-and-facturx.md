# DOC-003: AcroForms and the Factur-X XMP Schema

- **Status:** verified
- **Milestone:** M5
- **Dependencies:** API-001, CNF-001, CNF-002, LAY-002
- **Normative References:** ISO 32000-1 §12.5.6.19 (widget annotations), §12.7 (interactive forms), §14.8.4.5 (`Form` elements); ISO 19005-2 §6.3, §6.4; ISO 14289-1 §7.18; Factur-X 1.0 (XMP identification and extension schema)

## Summary

Documents can have text fields, check boxes and dropdowns that a reader fills in. Every field has its own appearance, so it looks the same in every viewer and stays valid PDF/A and PDF/UA. A Factur-X invoice identifies itself with the `fx:` XMP schema.

## Requirements

- **DOC-003/R1** *(unit, validator:qpdf, validator:verapdf)*: `TextField`, `CheckBox` and `Dropdown` blocks shall each write one merged field and widget dictionary (`/FT /Tx`, `/Btn`, `/Ch`) with `/T`, `/V`, `/DV`, `/Ff` and `/AP /N`, listed in the Catalog's `/AcroForm /Fields`. `/AcroForm /DR /Font` shall hold every font a `/DA` names. `/NeedAppearances` shall be absent. Preflight shall reject unusable names, values and options.
- **DOC-003/R2** *(unit, validator:verapdf)*: Every widget shall have `/F 4`, `/TU` from `Label`, `/StructParent` and a `Form` structure element whose only kid is an `OBJR`. A document with filled and empty fields shall pass veraPDF `2b` and `ua1` with no failed rule. A PDF/UA profile shall require `Label`.
- **DOC-003/R3** *(validator:mupdf)*: A filled text field, a checked and an unchecked check box, and a selected dropdown shall be visible when `mutool draw` renders the page, without warnings.
- **DOC-003/R4** *(unit, validator:verapdf, validator:qpdf)*: `PdfDocument.FacturX` shall write `fx:DocumentType`, `fx:DocumentFileName`, `fx:Version` and `fx:ConformanceLevel` in the namespace `urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#`, with its `pdfaExtension:schemas` description. Preflight shall require `PdfA3b` and an XML attachment with that file name. The result shall pass veraPDF `3b` and `qpdf --check`.
- **DOC-003/R5** *(unit)*: The new nodes and `FacturXMetadata` shall be part of the JSON form and the schema, and the C# and JSON forms of a document shall render to the same bytes.

## Form Fields

| Node | Properties |
|---|---|
| `TextField(Name)` | `Label`, `Value`, `Placeholder`, `Width`, `Height`, `Multiline`, `ReadOnly`, `Required`, `MaxLength` |
| `CheckBox(Name)` | `Label`, `Checked`, `Size`, `ReadOnly` |
| `Dropdown(Name)` | `Label`, `Options`, `Selected`, `Width`, `Height`, `ReadOnly` |

- The label is painted above a text field or dropdown and right of a check box, tagged `P`, before the `Form` element. It is also the tooltip.
- `Width` and `Height` size the field, not the label. Without `Width` the field takes the available width. Without `Height` it has one line, or four when `Multiline`. A `Row` keeps a field's `Width` like an image's.
- Field text takes the paragraph text style of its place (font, size, color, alignment). It is opaque.
- A placeholder is painted gray while the value is empty. It is part of the appearance, so it also prints until the field is filled.
- A field is never split across pages. It cannot be in a header, a footer or a repeated table header.
- The widget also carries the label as `/Contents`, which PDF/UA-2 asks for.
- An editable text field embeds, besides its own text, the font's glyphs for Basic Latin, Latin-1, Latin Extended-A and common punctuation, so that readers can type. A dropdown embeds the glyphs of all options. Read-only fields embed only what they show.

## Factur-X

`FacturXMetadata` has `ConformanceLevel` (required: `Minimum`, `BasicWL`, `Basic`, `EN16931`, `Extended`), `DocumentFileName` (`factur-x.xml`), `Version` (`1.0`) and `DocumentType` (`INVOICE`). The XMP values of the levels are `MINIMUM`, `BASIC WL`, `BASIC`, `EN 16931` and `EXTENDED`. The attachment has the MIME type `text/xml` or `application/xml` and the relationship `Alternative`, `Data` or `Source`. SmartPdf does not read or check the XML.

## Preflight Codes

All are errors.

| Code | Problem |
|---|---|
| `SPDF-FRM-001` | Field name empty, with `.` or control characters, or used twice |
| `SPDF-FRM-002` | `MaxLength` below 1, value longer than it, or line break in a single-line value |
| `SPDF-FRM-003` | Dropdown without options, with empty or repeated options, or `Selected` not an option |
| `SPDF-FRM-004` | Field without `Label` under PDF/UA |
| `SPDF-FRM-005` | Field in content that repeats on pages (reported by layout; the field is left out) |
| `SPDF-FX-001` | `FacturX` without `PdfA3b` |
| `SPDF-FX-002` | No attachment named `DocumentFileName` |
| `SPDF-FX-003` | Unusable attachment type or relationship, level, version or document type |

## Non-Goals

- Radio buttons, list boxes, push buttons, signature fields, editable combo boxes.
- JavaScript, actions, calculations, form submission.
- Right-to-left or complex-script input in fields.
- XFA.
- Generating or validating the invoice XML.
