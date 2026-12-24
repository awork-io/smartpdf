# IMG-001: JPEG and PNG Images

- **Status:** verified
- **Milestone:** M2
- **Dependencies:** COS-001, CNF-001
- **Normative References:** ITU-T T.81 (JPEG); ISO/IEC 15948 (PNG); ICC.1 (colour profiles); CIPA DC-008 (Exif); ISO 32000-2 §8.9

## Summary

Reads JPEG and PNG files in managed code and embeds them as image XObjects. JPEG data is copied unchanged.

## Requirements

- **IMG-001/R1** *(unit)*: `SmartPdf.Core.Imaging` shall read width, height, colour space (Gray, RGB, CMYK with the Adobe APP14 transform), the ICC profile (APP2) and the Exif orientation (APP1) of a JPEG without decoding pixels. `JpegImage.TryParse` shall return an error for invalid input and never throw.
- **IMG-001/R2** *(unit)*: `SmartPdf.Core.Imaging` shall read Grayscale, RGB, Indexed, Grayscale+Alpha and RGBA PNGs at every bit depth PNG allows, with `tRNS` transparency and an `iCCP` profile, and split alpha into a separate mask. `PngImage.TryParse` shall return an error for invalid input and never throw.
- **IMG-001/R3** *(unit, validator:qpdf)*: `SmartPdf.Core.Content` shall embed JPEG data unchanged with `/DCTDecode`, and PNG samples and alpha with `/FlateDecode`, with a `/SMask` for alpha and a `/ColorSpace` of DeviceGray, DeviceRGB, DeviceCMYK, ICCBased or Indexed that matches the image.
- **IMG-001/R4** *(validator:verapdf)*: A tagged document with JPEG and PNG images, including transparent PNGs, in `/Figure` elements with `/Alt` shall pass veraPDF `2b` and `ua1` and `qpdf --check`.
- **IMG-001/R5** *(validator:mupdf)*: `mutool draw` shall render the embedded images without warnings, and the rendered pixels shall match the source colours, transparency and orientation.

The Ubuntu build of MuPDF has no colour management, so R5 renders with `-N`. veraPDF checks the embedded profiles.

## Supported Input

| Format | Accepted | Rejected |
|---|---|---|
| JPEG | Baseline, extended and progressive Huffman; 8 bit; 1, 3 or 4 components | Arithmetic, lossless, hierarchical, 12 bit |
| PNG | All colour types and bit depths, Adam7 interlace | Unknown critical chunks; more than 256 MiB of decoded samples |

- An ICC profile that is damaged, too new (above version 4) or for another colour space is ignored. The image keeps its
  device colour space and `HasIgnoredIccProfile` is true.
- Exif orientation is applied when the image is drawn. `DisplayWidth` and `DisplayHeight` are the size after rotation.

## Preflight Codes

| Code | Severity | Profile | Problem |
|---|---|---|---|
| `SPDF-IMG-001` | Error | A-2b | CMYK image without a usable ICC profile |
| `SPDF-IMG-002` | Warning | all | The embedded ICC profile was ignored |

Both use `RequirementId` `IMG-001/R4`.

## Non-Goals

- GIF, TIFF, WebP, JPEG 2000 and SVG.
- Resampling, recompression or colour conversion of pixels.
- `/Interpolate`, which PDF/A forbids.
