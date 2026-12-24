# EINV-001: ZUGFeRD 2.3, Factur-X 1.0 and XRechnung 3.0

- **Status:** verified
- **Milestone:** M7
- **Dependencies:** CNF-002, DOC-003
- **Normative References:** EN 16931-1; UN/CEFACT Cross Industry Invoice D16B; Factur-X 1.0 / ZUGFeRD 2.3; XRechnung 3.0 (KoSIT)

## Summary

`SmartPdf.EInvoice` turns a typed `Invoice` into Cross Industry Invoice (CII) XML and, with one call, into a hybrid PDF/A-3b invoice. It is pure managed code on `System.Xml.Linq`, so it is AOT, trim and browser-wasm safe.

## Requirements

- **EINV-001/R1** *(unit)*: `Invoice` shall be an immutable record with value equality. `EInvoiceTotals.Calculate` shall derive line totals, allowance and charge totals, the VAT breakdown by category and rate, the tax basis, the grand total and the amount due from it, rounding every amount to two decimals, halves away from zero.
- **EINV-001/R2** *(unit, validator:mustang)*: `CiiXmlWriter.Write` shall produce deterministic UTF-8 CII XML with the guideline URN, the elements and the element order of the chosen profile (Factur-X Minimum, Basic WL, Basic, EN 16931, or XRechnung 3.0). Data that breaks a business rule shall be reported as an `SPDF-EINV-*` diagnostic with a path into the invoice; no XML is returned then. It shall not throw for invoice data.
- **EINV-001/R3** *(unit, validator:qpdf, validator:verapdf)*: `PdfDocument.WithEInvoice` shall attach the XML, set `PdfA3b` (replacing `PdfA2b`) and set matching `FacturXMetadata`. When the invoice has errors, no XML shall be attached, no PDF shall be produced and the render diagnostics shall name the errors.
- **EINV-001/R4** *(validator:mustang, validator:verapdf, validator:qpdf)*: The showcase invoice with a Factur-X EN 16931 invoice shall be valid for Mustang, pass veraPDF `3b` and `ua1` with no failed rule and pass `qpdf --check`.
- **EINV-001/R5** *(validator:mustang)*: The XML of an XRechnung 3.0 invoice shall be valid for Mustang with no error.

## Profiles

| `EInvoiceProfile` | Guideline URN | XMP level | File name | `/AFRelationship` |
|---|---|---|---|---|
| `FacturXMinimum` | `urn:factur-x.eu:1p0:minimum` | `MINIMUM` | `factur-x.xml` | `Data` |
| `FacturXBasicWL` | `urn:factur-x.eu:1p0:basicwl` | `BASIC WL` | `factur-x.xml` | `Data` |
| `FacturXBasic` | `urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic` | `BASIC` | `factur-x.xml` | `Alternative` |
| `FacturXEN16931` | `urn:cen.eu:en16931:2017` | `EN 16931` | `factur-x.xml` | `Alternative` |
| `XRechnung30` | `urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0` | `XRECHNUNG` | `xrechnung.xml` | `Alternative` |

- Minimum and Basic WL carry no lines, so their XML is data about the document, not another form of it.
- XRechnung also names the business process `urn:fdc:peppol.eu:2017:poacc:billing:01:1.0`, and its XMP version is `3.0`.
- A smaller profile leaves out what its schema does not have: for example contacts, the BIC and line descriptions.

## Amounts

- A line's net amount is `Quantity × NetUnitPrice`.
- An allowance or charge has a fixed `Amount`, or a `Percent` of the line total with the same VAT category and rate.
- The VAT of each category and rate is calculated once from its sum, not per line.
- The amount due is the grand total. Prepayments are not supported.
- `Iban`, `Bic` and `VatId` are written without spaces.

## Diagnostics

All are errors. In render diagnostics the paths start with `/eInvoice`.

| Code | Problem |
|---|---|
| `SPDF-EINV-001` | A required text is missing, or a line id is used twice |
| `SPDF-EINV-002` | Unknown country, currency or address scheme code, or a malformed unit code or VAT ID |
| `SPDF-EINV-003` | The seller has no VAT ID |
| `SPDF-EINV-004` | XRechnung misses the buyer reference, the seller contact, an electronic address, a city or post code, or the payment account |
| `SPDF-EINV-005` | VAT category, rate, exemption reason and buyer VAT ID do not fit together |
| `SPDF-EINV-006` | No lines, a negative price, a percent or VAT rate above 100, or a given or computed amount beyond one trillion |
| `SPDF-EINV-007` | An allowance or charge without a reason, without exactly one of amount and percent, or with no line of its VAT category and rate |
| `SPDF-EINV-008` | A text has characters that XML cannot hold |
| `SPDF-EINV-009` | An amount is due but there is neither a due date nor payment terms |

## Non-Goals

- Factur-X EXTENDED, UBL syntax, Order-X, reading or converting invoices.
- VAT categories other than `S`, `Z`, `E` and `AE`; prepayments; line-level allowances; invoice periods; preceding invoice references.
- Full checks of unit codes, IBAN check digits or VAT ID registration. Mustang and the recipient's validator stay the final authority.
- Deriving the visible pages from the invoice data. The caller keeps the two in step.
