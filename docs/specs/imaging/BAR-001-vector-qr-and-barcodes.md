# BAR-001: Vector QR Codes, EPC Payment QR Codes, Code 128 and EAN-13

- **Status:** verified
- **Milestone:** M9
- **Dependencies:** COS-001, LAY-001, SVG-001
- **Normative References:** ISO/IEC 18004:2015 (QR Code, versions 1–40); ISO/IEC 15417 (Code 128); ISO/IEC 15420 (EAN/UPC); EPC069-12 v3 (SEPA credit transfer QR code); ISO 13616 (IBAN); ISO 9362 (BIC); ISO 32000-2 §8.10 (form XObjects)

## Summary

`SmartPdf.Barcodes` encodes QR codes, SEPA payment QR codes (GiroCode), Code 128 and EAN-13 in managed code and
draws them as vectors, either as SVG markup or as a PDF form XObject. It has no native dependencies and runs on
NativeAOT and `browser-wasm`.

## Requirements

- **BAR-001/R1** *(unit)*: `QrCode.Encode` shall encode text as an ISO/IEC 18004 QR code in the smallest version 1–40 that holds it at the requested error correction level `L`, `M`, `Q` or `H`, in numeric, alphanumeric or byte (UTF-8) mode, with Reed-Solomon error correction over GF(256), the mask with the lowest penalty of all eight, and format and version information. It shall return an immutable `QrMatrix` that gives SVG and an `IVectorGraphic` with a quiet zone of 4 modules by default. `QrCode.TryEncode` shall report text that is empty, too long or not valid Unicode as a `Diagnostic` instead of throwing.
- **BAR-001/R2** *(unit)*: `EpcQrCode` shall build the EPC069-12 version 002 payload of a SEPA credit transfer and encode it at error correction level `M`, in version 13 or smaller. It shall report a missing name, a wrong IBAN check sum, a malformed BIC, an amount outside 0.01–999,999,999.99 or with more than two decimals, fields that are too long or contain line breaks, both kinds of remittance information together, and a payload over 331 bytes, each as a `Diagnostic` with the field as its path.
- **BAR-001/R3** *(unit)*: `Code128.Encode` shall encode 1–128 printable ASCII characters with code sets B and C in the fewest symbols, with the modulo-103 check symbol and the stop pattern. `Ean13.Encode` shall encode 12 digits and add the check digit, or 13 digits and verify it, with L, G and R parity and longer guard bars. Both shall return a `LinearBarcode` with quiet zones that gives SVG and an `IVectorGraphic`, with the bars as one path of rectangles.
- **BAR-001/R4** *(unit, validator:qpdf, validator:verapdf, validator:mutool)*: A PDF/A-2b and PDF/UA-1 document with an EPC QR code, a Code 128 and an EAN-13 barcode, embedded as SVG images or as `IVectorGraphic` forms, shall contain no raster image, pass veraPDF `2b` and `ua1` and `qpdf --check` with no failed rule, and `mutool draw` shall paint every module in its colour.

## API

| Type | Members |
|---|---|
| `QrCode` | `Encode(text, level = M)`, `TryEncode(text, level, out matrix, out error)` |
| `QrMatrix` | `Version`, `ErrorCorrection`, `Mask`, `Size`, `this[row, column]`, `ToSvg(...)`, `ToVectorGraphic(...)` |
| `EpcQrCode` | `CreatePayload(payment)`, `TryCreatePayload(...)`, `Encode(payment)`, `TryEncode(...)` |
| `EpcPayment` | `BeneficiaryName`, `Iban`, `Amount`, `Bic`, `Purpose`, `Reference`, `Text`, `Information` |
| `Code128`, `Ean13` | `Encode(data)`, `TryEncode(data, out barcode, out error)` |
| `LinearBarcode` | `Data`, `ModuleCount`, `this[module]`, `LeftQuietZone`, `RightQuietZone`, `ToSvg(...)`, `ToVectorGraphic(...)` |

`Encode` and `CreatePayload` throw `ArgumentException` for what the `Try` methods report.

| Code | Requirement | Meaning |
|---|---|---|
| `SPDF-BAR-001` | R1 | The text cannot be a QR code. |
| `SPDF-BAR-002` | R2 | A payment field is missing or invalid. |
| `SPDF-BAR-003` | R3 | The data cannot be a Code 128 barcode. |
| `SPDF-BAR-004` | R3 | The digits are not an EAN-13 number. |

## Rules

- Sizes are in points. The default module is 2 pt for a QR code and 1 pt for a barcode with 50 pt high bars.
- The default colours are black on white. The foreground is opaque. The background is opaque or, with alpha 0, not
  painted. Scanners need a dark foreground on a light background; the colours are not checked.
- `ToSvg` needs no setup: the markup is the resource of an `Image`. A document shows an `IVectorGraphic` only through
  a `RenderOptions.VectorDecoder` of the host.
- The mask penalty counts every finder-like pattern, overlapping ones included, on the symbol with its format bits.
- A QR code holds one segment in the densest mode that holds all of the text. Byte mode writes UTF-8 without an ECI
  header, as EPC069-12 and common scanners expect.

```csharp
var payment = new EpcPayment { BeneficiaryName = "Muster GmbH", Iban = "DE89 3704 0044 0532 0130 00", Amount = 119m, Text = "Invoice 2026-001" };
var svg = EpcQrCode.Encode(payment).ToSvg();
var document = new PdfDocument
{
    Title = "Invoice",
    Resources = [new("girocode", ResourceSource.Inline(Encoding.UTF8.GetBytes(svg)))],
    Sections = [new Section { Content = [new Image("girocode") { Alt = "SEPA payment QR code" }] }],
};
```

## Non-Goals

- Micro QR, rMQR, kanji mode, ECI, structured append and mixed-mode segmentation.
- Data Matrix, PDF417, Aztec and other symbologies; GS1-128 (`FNC1`) and control characters in Code 128.
- Text under the bars. Add it as a `Paragraph`.
- A barcode node in the document model or JSON.
- Country-specific IBAN lengths, and the BIC that payments from outside the EEA need.
