# SVG-001: SVG Vector Import

- **Status:** verified
- **Milestone:** M6
- **Dependencies:** COS-001, CNF-001, LAY-001
- **Normative References:** SVG 1.1 (Second Edition) §7–§9, §11, §13.2, §14.5, Appendix F.6; ISO 32000-2 §7.10 (functions), §8.7.4.5 (axial and radial shadings), §8.10 (form XObjects), §11.6.5 (soft masks), §11.6.6 (transparency groups)

## Summary

`SmartPdf.Svg` reads SVG markup in managed code into an immutable display list and writes it as a vector PDF form
XObject. It has no native dependencies and runs on NativeAOT and `browser-wasm`.

## Requirements

- **SVG-001/R1** *(unit)*: `SvgDocument.Parse` and `TryParse` shall read, with `System.Xml.Linq` only, the elements, path commands, transforms and presentation attributes listed under "Supported Input", and resolve them to paths with absolute coordinates.
- **SVG-001/R2** *(unit)*: The result shall be an immutable `SvgGraphic` with its commands and `Diagnostic` entries. Parsing shall not throw for malformed or hostile markup. Everything that is dropped or ignored because it is unsupported or invalid shall be listed, and external resources shall never be loaded.
- **SVG-001/R3** *(unit, validator:qpdf, validator:verapdf)*: `SvgPdfWriter` shall write an `SvgGraphic` as a form XObject with `/BBox`, a `/Matrix` that turns y-down CSS pixels into y-up points, and its own `/Resources`, with `/ExtGState` for opacity and transparency group forms for translucent groups. A PDF/A-2b and PDF/UA-1 `/Figure` that shows the form shall pass veraPDF `2b` and `ua1` and `qpdf --check` with no failed rule.
- **SVG-001/R4** *(validator:mupdf)*: `mutool draw` shall render artwork with arcs, rounded rectangles, transforms, `use`, translucent shapes and groups and strokes without warnings, with the expected colours at sampled points and the right way up.
- **SVG-001/R5** *(unit)*: A `fill` of `url(#id)` that names a `linearGradient` or `radialGradient` shall become an `SvgGradient` of the path, with `x1 y1 x2 y2` or `cx cy r fx fy`, `gradientUnits`, `gradientTransform`, `spreadMethod`, the stops and what `href` inherits. `objectBoundingBox` units shall use the geometry bounding box of the path. Degenerate gradients shall follow SVG 1.1 §13.2.
- **SVG-001/R6** *(unit, validator:qpdf, validator:verapdf, validator:mupdf)*: `SvgPdfWriter` shall paint a gradient as an axial (type 2) or radial (type 3) shading with exponential and stitching functions, clipped to the path, without rasterising. `reflect` and `repeat` shall repeat the functions over the area of the path, and differing stop opacities shall become a luminosity soft mask. The output shall pass `qpdf --check` and veraPDF `2b` and `ua1`, and `mutool draw` shall show the colour progression.
- **SVG-001/R7** *(unit, validator:qpdf, validator:verapdf, validator:mupdf)*: An `Image` whose resource is SVG shall be painted as a vector form XObject by `Pdf.Render`, `Pdf.RenderJson` and any host that sets `RenderOptions.VectorDecoder`, wherever an image may stand. It shall be sized like a raster image, be a `/Figure` with `/Alt` or an artifact, be written once per resource, and report SVG diagnostics at the path of the `Image`. C# and JSON documents shall give identical bytes. The output shall pass `qpdf --check` and veraPDF `2b` and `ua1`, and `mutool draw` shall show the artwork.

## Supported Input

| Kind | Supported |
|---|---|
| Elements | `svg` (root), `g`, `a`, `defs`, `use`, `linearGradient`, `radialGradient`, `stop`, `path`, `rect` (with `rx`/`ry`), `circle`, `ellipse`, `line`, `polyline`, `polygon` |
| Path commands | `M L H V C S Q T A Z`, absolute and relative |
| Transforms | `matrix`, `translate`, `scale`, `rotate`, `skewX`, `skewY` |
| Properties | `fill`, `stroke`, `color`, `stroke-width`, `stroke-linecap`, `stroke-linejoin`, `stroke-miterlimit`, `stroke-dasharray`, `stroke-dashoffset`, `opacity`, `fill-opacity`, `stroke-opacity`, `fill-rule`, `display`, `visibility`; as attributes or in `style` |
| Gradients | `fill="url(#id)"` with an optional fallback paint; `stop-color`, `stop-opacity`, `offset`; inheritance through `href` |
| Colours | `#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa`, `rgb()`, `rgba()`, CSS named colours, `currentColor`, `transparent`, `none` |
| Size | `viewBox`, `width`, `height`, `preserveAspectRatio`; units `px pt pc in cm mm q em ex %` |

- Quadratic curves and arcs become cubic Bézier curves.
- `em` is 16 px and `ex` is 8 px. A percentage as the root `width` or `height` is ignored.
- Content outside the viewport is clipped by the form's `/BBox`.
- A gradient repeats at most 512 times and has at most 1,024 stops; `href` chains are followed 16 deep.
- A focal point outside the circle is moved just inside it.
- A `DOCTYPE` is skipped. Entities declared in it are not expanded, so markup that uses them is rejected.
- Elements and attributes of other namespaces (editor data), `title`, `desc` and `metadata` are ignored.
- Invalid path data is drawn up to the first error, as SVG requires.

## Images in Documents

`Image` takes an SVG resource like a JPEG or PNG. The `SmartPdf` package needs no setup; with `SmartPdf.Core`, use
`options.WithSvg()`, which sets `RenderOptions.VectorDecoder`.

```csharp
new Image("logo") { Alt = "Company logo", Width = Length.Mm(40) }
```

- The bytes are UTF-8, or UTF-16 with a byte order mark. They are read as SVG when they are neither JPEG nor PNG and
  start with `<`.
- The natural size is `WidthInPoints` × `HeightInPoints`. `Width` and `Height` work as for raster images.
- A diagnostic keeps its code and severity. Its `Path` is the `resourceName` of the `Image`; the message names the
  resource and the place in the SVG. With an Error the image is left out.

## Using the Form

The natural size is `WidthInPoints` × `HeightInPoints` with the lower left corner at the origin. The form is not
tagged: paint it with `Do` inside a `/Figure` that has `/Alt`, or inside an artifact. It uses DeviceRGB, so PDF/A
needs an sRGB output intent.

## Diagnostics

All have `RequirementId` `SVG-001/R2`. `Path` names the element, such as `/svg/g[2]/rect[1]`. Equal diagnostics are
listed once.

| Code | Severity | Problem |
|---|---|---|
| `SPDF-SVG-001` | Error | Not well-formed XML |
| `SPDF-SVG-002` | Error | The root is not an SVG `svg` element |
| `SPDF-SVG-003` | Error | Invalid or out-of-range `viewBox`, `width` or `height` |
| `SPDF-SVG-004` | Warning | No size; 300 × 150 is used |
| `SPDF-SVG-010` | Warning | Unsupported element dropped, such as `filter`, `mask`, `clipPath`, `foreignObject`, `text`, `image`, `pattern`, `style`, `symbol` or a nested `svg` |
| `SPDF-SVG-011` | Warning | Unsupported property ignored (`filter`, `mask`, `clip-path`, markers, `vector-effect`, `mix-blend-mode`, `paint-order`), a `url()` paint that is not a gradient fill (gradient strokes and patterns) replaced by its fallback or `none`, or `fr` |
| `SPDF-SVG-012` | Warning | Invalid or out-of-range value |
| `SPDF-SVG-013` | Warning | Error in path data |
| `SPDF-SVG-014` | Warning | `use` reference missing, external or cyclic |
| `SPDF-SVG-015` | Error | Over a limit: 16 M characters of markup, 100,000 elements, 1,000,000 path segments, 64 M attribute characters or 64 levels of nesting. Markup size, element count and nesting are checked before the XML tree is built |

`TryParse` returns `false` when there is an Error.

## Non-Goals

- Text, fonts, raster images, gradient strokes, focal radius (`fr`), patterns, clipping, masks, filters, markers and blend modes.
- CSS `style` elements and selectors, animation and scripts.
- Loading anything outside the SVG string.
