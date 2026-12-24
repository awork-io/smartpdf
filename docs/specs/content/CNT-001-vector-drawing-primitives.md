# CNT-001: Vector Drawing and Styling Primitives

- **Status:** verified
- **Milestone:** M2
- **Dependencies:** COS-001, CNF-001
- **Normative References:** ISO 32000-2 §8.4 (graphics state), §8.5 (paths), §8.6 (colour spaces), §11 (transparency); ISO 19005-2 §6.2; ISO 14289-1 §7.1

## Summary

The vector operators that layout needs for styled boxes: cards, borders, divider rules, badges and clipped regions.
`SmartPdf.Core.Content.ContentStreamBuilder` writes them; all coordinates are PDF points with the origin at the lower left.

## Requirements

- **CNT-001/R1** *(unit)*: The builder shall save and restore the graphics state (`q`/`Q`), set line width (`w`), cap (`J`), join (`j`) and dash pattern (`d`), and clip to a rectangle (`re W n`). Saved states shall balance and nest with marked content sequences.
- **CNT-001/R2** *(unit)*: The builder shall set fill and stroke colours in DeviceRGB (`rg`/`RG`), DeviceGray (`g`/`G`) and DeviceCMYK (`k`/`K`), and opacity with `/ExtGState` entries (`ca`/`CA`) named `/GS1`, `/GS2`, …, one per distinct pair.
- **CNT-001/R3** *(unit)*: The builder shall fill and stroke rectangles and rounded rectangles (cubic Bézier corners, κ = 0.5522847498), stroke lines, and paint solid borders per side inside a box, without overlap between sides.
- **CNT-001/R4** *(unit, validator:qpdf, validator:verapdf, validator:mupdf)*: Vector shapes in artifacts and structure elements, including translucent ones, shall pass `qpdf --check` and veraPDF `2b` and `ua1`, and render without warnings.
- **CNT-001/R5** *(validator:mupdf)*: `mutool draw` shall render a rounded card, a hairline border, a dashed divider, a translucent badge and a clipped region without warnings, with the expected colours at sampled points.

## Behaviour

- A corner radius is limited to half the shorter side. A radius of 0 draws a plain rectangle.
- Borders wider than the box are cut off at the opposite side. A side of width 0 paints nothing.
- Negative sizes and colour components or opacities outside 0 to 1 are programming errors and throw. Layout must
  turn bad document values into diagnostics before it calls the builder.
- Every painting operation is recorded, so preflight `SPDF-UA-003` also covers vector content.

## Integration

- **Page resources.** The names used by `gs` come from `ContentStreamBuilder.GraphicsStates`. The document writer must
  put that dictionary into the page's `/Resources` as `/ExtGState` when it is not empty. `DocumentBuilder` does not do
  this yet, so a page that calls `SetOpacity` through it refers to a missing resource, which qpdf and veraPDF do not
  report. The R4 conformance tests add the entry with an incremental update until it does.
- **CMYK and PDF/A.** PDF/A-2b allows DeviceCMYK only with a CMYK output intent, and SmartPdf writes an sRGB one.
  `ContentStreamBuilder.UsesDeviceCmyk` lets preflight report this; preflight does not do so yet.

## Non-Goals

- Gradients, patterns, blend modes, soft masks and transparency groups.
- ICCBased, Separation and DeviceN colours.
- Free-form paths, arcs, ellipses and coordinate transforms.
- Dashed, double or rounded per-side borders, and different radii per corner.
