---
name: smartpdf
description: Create standards-compliant PDFs in .NET using SmartPdf's declarative C# record AST or compact JSON schema — including PDF/A-2b/3b/4, PDF/UA-1/2 accessibility, letterheads, watermarks and overlays, Factur-X/ZUGFeRD/XRechnung e-invoices, AcroForms, AES-256 encryption, PAdES signatures, SVG import, and merging, splitting, reordering or stamping existing PDFs. Use when generating, styling, editing, or debugging PDFs with SmartPdf.
---

# SmartPdf — Agent Usage Skill

SmartPdf is a **100% pure managed .NET** PDF creation library (zero native binaries, NativeAOT & Blazor WASM safe). It uses **one canonical declarative AST** (immutable C# records + `[...]` collection expressions) with **1:1 compact JSON parity** (`schema/smartpdf.schema.json`).

> **Never write nested fluent lambda chains** (QuestPDF style). Always construct immutable `PdfDocument` records or JSON matching `schema/smartpdf.schema.json`.

## 1. Choose the Right Package

| Package | When to use |
|---|---|
| `SmartPdf` | **Default choice.** Includes `SmartPdf.Core` + bundled OFL Noto Sans Regular, Bold & Italic + SVG images (`doc.Save("out.pdf")`, `doc.Render()`, `Pdf.RenderJson(json)`). |
| `SmartPdf.Core` | Engine only (zero font data, pure BCL). Bring your own TTF/OTF fonts via `Resources` or `RenderOptions.DefaultFont`. |
| `SmartPdf.EInvoice` | Generate **ZUGFeRD 2.3 / Factur-X 1.0 (EN 16931)** and **XRechnung 3.0** CII XML and attach to a PDF in one line (`doc.WithEInvoice(invoice)`). |
| `SmartPdf.Svg` | Part of `SmartPdf`. With `SmartPdf.Core`, allow SVG images with `options.WithSvg()`. Also inspects SVGs (`SvgDocument.Parse`). |
| `SmartPdf.Barcodes` | Pure-C# vector QR codes (including SEPA/EPC GiroCode via `EpcQrCode`), Code 128, and EAN-13 (`ToSvg()` works directly in `new Image(...)`). |
| `SmartPdf.Signatures` | Sign rendered PDFs with **PAdES B-B** detached CMS signatures (`PdfSigner.Sign(result.Revision!, cert, options)`). |

## 2. Quick Start (C#)

```csharp
using SmartPdf;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

var doc = new PdfDocument
{
    Title = "Quarterly Summary",
    Language = "en-US",
    Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
    Theme = new Theme
    {
        Styles =
        [
            new("muted", new TextStyle { FontSize = 8.5, Color = Color.Parse("#64748B") }),
            new("label", new TextStyle { FontSize = 8, Weight = FontWeight.Bold, Color = Color.Parse("#64748B") }),
        ],
    },
    Sections =
    [
        new Section
        {
            Page = new PageSetup { Size = PageSize.A4, Margin = Edges.Symmetric(Length.Mm(16), Length.Mm(18)) },
            Footer = new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()]) { StyleName = "muted" },
            Content =
            [
                new Heading(1, "Quarterly Summary"),
                new Paragraph(["Prepared with ", new Strong("SmartPdf"), "."]),
                new Table(
                [
                    new TableRow(["Metric", "Q3", "Q4"]),
                    new TableRow(["Revenue", "120,000 €", "148,500 €"]),
                ])
                {
                    Columns = [TableTrack.Fr(), TableTrack.Pt(90) with { Align = TextAlign.End }, TableTrack.Pt(90) with { Align = TextAlign.End }],
                    HeaderRows = 1,
                },
            ],
        },
    ],
};

// Convenience (throws PdfRenderException with exact diagnostics if PDF failed):
doc.Save("summary.pdf");

// Agent / production workflow (never throws — inspect Diagnostics & Layout):
var result = doc.Render();
```

## 3. Quick Start (Compact JSON — Best for LLM Generation)

Use `Pdf.RenderJson(json, options)` and validate against `schema/smartpdf.schema.json`.
JSON supports compact shorthand: plain strings in `"inlines"` and table `"cells"`, `"text"` shorthand on `paragraph`/`heading`/`listItem`/`cell`, numbers as points (`12`), or unit strings (`"20mm"`).

```json
{
  "title": "Quarterly Summary",
  "language": "en-US",
  "conformance": ["PdfA2b", "PdfUA1"],
  "sections": [{
    "page": { "size": "A4", "margin": "18mm" },
    "footer": { "type": "paragraph", "inlines": ["Page ", { "type": "pageNumber" }, " of ", { "type": "pageCount" }] },
    "content": [
      { "type": "heading", "level": 1, "text": "Quarterly Summary" },
      { "type": "paragraph", "inlines": ["Prepared with ", { "type": "strong", "inlines": ["SmartPdf"] }, "."] }
    ]
  }]
}
```

> **Security:** In JSON mode, external resources (`file` / `http`) are **denied by default** (`DenyAllResourceResolver`). Only pass an explicit allow-listed `IResourceResolver` when the host controls resource paths.

## 4. Layers & Exact Positioning (letterheads, watermarks, badges)

- `Section.Background` / `Section.Foreground`: one block painted on **every page** behind / on top of the content. It uses the physical page (ignores margins) and is an artifact (screen readers skip it). Use it for accent bars, fold marks, letterheads and watermarks. A `Box` without a height here fills the page.
- `Positioned(child)`: `Anchor` (`TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, `Center`), `X`/`Y`, optional `Width`/`Height`, `Rotation` (degrees clockwise). `X`/`Y` go **inward** from the anchored edge (with `Center`: right/down); negative values go outward. It only works inside a section layer or a `LayerStack` layer (`SPDF-LAY-009` otherwise). Put several in a `Column`; they take no space.
- `LayerStack(primary)`: `Primary` sets size and flow, `Background` / `Foreground` lists are drawn behind / on top and anchored to its bounds. Layer text is tagged and read. A `LayerStack` never splits across pages.

```csharp
using SmartPdf.Core.Model;

var section = new Section
{
    Background = new Positioned(new Box([]) { Style = new BoxStyle { Background = Color.Parse("#1D4ED8") } })
    {
        Width = Length.Mm(8), Height = Length.Mm(297),
    },
    Foreground = new Positioned(new Paragraph("CONFIDENTIAL") { Style = new TextStyle { FontSize = 72, Color = Color.Parse("#DC262640") } })
    {
        Anchor = Anchor.Center, Rotation = -35,
    },
    Content =
    [
        new LayerStack(new Box([new Paragraph("Total: 1,487.50 €")]) { Style = new BoxStyle { Padding = Edges.All(12) } })
        {
            Foreground = [new Positioned(new Paragraph("PAID")) { Anchor = Anchor.TopRight, X = 8, Y = 8 }],
        },
    ],
};
```

JSON: `"background"` / `"foreground"` on a section; `{"type":"positioned","anchor":"Center","rotation":-35,"child":{...}}`; `{"type":"stack","primary":{...},"foreground":[...]}`.

### Dense layouts (timelines, Gantt charts, cards)

- `Paragraph.MaxLines = 1` (JSON `"maxLines"`) cuts text to that many lines and ends it with `…`. `Table.Caption` takes it too. The removed text is not in the PDF; `LayoutBox.Text` shows what was painted. A `Link` keeps its full text as the annotation description.
- `BoxStyle.Clip = true` (JSON `"style": {"clip": true}`) paints children only inside the border, following `CornerRadius`. It gives progress bars in pills and round avatars. It only hides: clipped text is still extracted and read aloud, and cut-off content is not reported as overflow. Never use it to redact.
- For a chart, draw it as one SVG (`<text>` and `<clipPath>` work). When labels need wrapping or `MaxLines`, make the SVG the `Primary` of a `LayerStack` and put them on top with `Positioned`. See [`samples/gallery/TimelineGanttSample.cs`](https://github.com/awork-io/smartpdf/blob/main/samples/gallery/TimelineGanttSample.cs).

```csharp
using SmartPdf.Core.Model;

var bar = new Box([new Box([]) { Style = new BoxStyle { Width = 72, Height = 14, Background = Color.Parse("#1D4ED8") } }])
{
    Style = new BoxStyle { Width = 120, Height = 14, CornerRadius = 7, Background = Color.Parse("#3B82F6"), Clip = true },
};
var label = new Paragraph("Integrate CRM and newsletter sign-up") { MaxLines = 1 };
```

### Server limits

Rendering untrusted or data-driven documents: set `new RenderOptions { MaxPages = 200, CancellationToken = token }`. Over the limit gives `SPDF-LAY-010` and no PDF; a cancelled token throws `OperationCanceledException`. `Pdf.Render` and `doc.Render` keep the bundled fonts when you pass these options.

## 5. Images & Logos (JPEG, PNG, SVG)

`new Image("logo") { Alt = "Company logo", Width = Length.Mm(40) }` paints the resource `logo`. It works in content, table cells, layers, headers, footers and section backgrounds. Set `Width` or `Height`; the aspect ratio is kept. **Prefer SVG for logos and icons**: it stays vector.

```json
{
  "title": "Letterhead",
  "language": "en-US",
  "resources": { "logo": { "type": "inline", "data": "PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCA0MCAyMCI+PHJlY3Qgd2lkdGg9IjQwIiBoZWlnaHQ9IjIwIiBmaWxsPSIjMWU0MGFmIi8+PC9zdmc+" } },
  "sections": [{ "content": [{ "type": "image", "resourceName": "logo", "alt": "Company logo", "width": "40mm" }] }]
}
```

- `data` is base64. In C#: `ResourceSource.Inline(bytes)`; `ResourceSource.External(location)` needs a `ResourceResolver`.
- SVG `<text>`/`<tspan>` is real, searchable PDF text in `RenderOptions.DefaultFont`/`DefaultBoldFont`/`DefaultItalicFont` (Noto Sans with the `SmartPdf` package). `x`, `y`, `dx`, `dy`, `font-size`, `font-weight`, `font-style`, `fill`, `text-anchor`, opacity and `transform` work. Do not set `font-family` (ignored, with a warning); center vertically with `y`/`dy`, not `dominant-baseline`.
- SVG `<clipPath>` works (`userSpaceOnUse` and `objectBoundingBox`; `rect`, `circle`, `ellipse`, `polygon`, `path` inside).
- SVG `<image>`, `textPath`, filters, masks, patterns, strokes or gradients on text, and CSS `<style>` are **not supported**. They give an `SPDF-SVG-*` warning at the image's path. Use presentation attributes.

## Brand fonts and page helpers

Using your own brand font (e.g. Sofia Pro):

```csharp
using SmartPdf;
using SmartPdf.Core.Fonts;
using SmartPdf.Core.Layout;

TrueTypeFont Font(string file) => TrueTypeFont.TryParse(File.ReadAllBytes(file), out var font, out var error) ? font : throw new InvalidOperationException(error);
var options = new RenderOptions().WithFonts(Font("SofiaPro-Regular.otf"), Font("SofiaPro-Bold.otf"), Font("SofiaPro-Italic.otf"));
doc.Save("branded.pdf", options);
```

`WithFonts(regular, bold, italic)` replaces all three default fonts; a missing face is painted in `regular`, never in Noto. It also covers SVG text. Helpers for C#: `PageSize.A4.Landscape()`, `Edges.Only(bottom: 8)`, `Border.All(1, Color.Parse("#E2E8F0"))`.

## 6. Existing PDFs (merge, split, reorder, stamp)

```csharp
using SmartPdf;
using SmartPdf.Core.Model;

var a = File.ReadAllBytes("a.pdf");
var b = File.ReadAllBytes("b.pdf");

var merged = Pdf.Merge(a, b);                      // OperationResult: Pdf, Revision, Diagnostics, Succeeded
var picked = Pdf.ExtractPages(merged.Pdf, 4, 1, 2); // 1-based; reorder, subset, repeat
var single = Pdf.Split(merged.Pdf).Pages;           // one OperationResult per page
var stamped = Pdf.Stamp(a, (page, count) => new Positioned(new Paragraph($"Page {page} of {count}"))
{
    Anchor = Anchor.BottomRight, X = 24, Y = 16, Width = 80,
});
stamped.Save("stamped.pdf");                        // throws PdfRenderException if !Succeeded
```

- The overlay is a normal block laid out on the **visible page** (crop box and rotation applied) with **no margins**. Position things with `Positioned`; `PageNumber`/`PageCount` work.
- `StampOptions`: `Layer` (`Foreground`/`Background`; opaque page content hides a background stamp), `Pages` (1-based; default all), `Resources` (images the overlay names).
- `Stamp` rewrites the file and keeps bookmarks, forms, tags and attachments. `Merge`/`Split`/`ExtractPages` keep links and bookmarks but drop tags, attachments and PDF/A identification, and flatten form fields (`SPDF-OPS-004`/`005` warnings).
- Sign **after** merging or stamping (`PdfSigner.Sign(result.Revision!, ...)`); rewriting a signed file invalidates its signatures (`SPDF-OPS-007`).
- Encrypted input is rejected (`SPDF-OPS-001`).
- Existing invoice PDF → Factur-X: `Pdf.AttachFacturX(pdf, xml, FacturXConformanceLevel.EN16931)` (PDF/A-3b, fixes link Print flags, `Succeeded == false` if e.g. fonts are not embedded). `Pdf.ReadFacturX(pdf)` returns `Profile` + exact `Xml`. `Pdf.CheckPdfA3b(pdf)` lists common PDF/A-3b errors; it does not replace veraPDF.

## 7. Self-Correction Loop (Diagnostics & Layout Telemetry)

Never guess why a PDF failed or overflowed. Always inspect `result.Diagnostics` and `result.Layout`:

1. **Check `result.Succeeded` and `result.Diagnostics`:**
   - Every `Diagnostic` has `Code`, `Severity`, `Path` (JSON Pointer like `/sections/0/content/2`), `Message`, and `FixHint`.
   - Fix the exact node at `Path` and re-render.
2. **Check `result.Layout` (`LayoutReport`):**
   - Inspect `result.Layout.Pages` → `Boxes` (`NodePath`, `Bounds`, `BreakReason`, `Overflow`, `ResolvedFont`).
   - Catch overflowing boxes or unexpected page splits programmatically without OCR/screenshots.

## 8. Rules for Beautiful, Compliant PDFs

- **Accessibility (PDF/UA-1 / PDF/UA-2):** Always set `Title`, valid BCP-47 `Language` (e.g. `"en-US"`, `"de-DE"`), `Image.Alt` (or `AltText.Decorative` for decorative graphics), and `Label` on form fields (`TextField`, `CheckBox`, `Dropdown`). Under PDF/UA-1, do not skip heading levels (`H1` → `H2`, never `H1` → `H3`).
- **Pagination:** Use `BreakBefore = true`, `KeepTogether = true`, `KeepWithNext = true` on any block, `new PageBreak()` between blocks, or separate `Section`s to change page size/orientation/headers/footers. Set `HeaderRows = 1` on multi-page tables so headers repeat automatically.
- **Styling:** Put shared typography in `Theme` + `Theme.Styles` (`StyleName = "..."`). Use `FontWeight.Bold` for bold styles without hardcoding font resource names. Use `Box` (`Background`, `Border`, `CornerRadius`, `Padding`) + `Row`/`Column` (`Gap`) for cards, banners, and KPI grids.
- **Profiles:**
  - Archival + Accessible (PDF 1.7): `[ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1]`
  - E-Invoice / Attachments (PDF 1.7): `[ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA1]`
  - Modern PDF 2.0: `[ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2]`
  - **Never** combine `PdfA*` with `RenderOptions.Encryption` (forbidden by PDF/A).

See [references/recipes.md](references/recipes.md) for E-Invoicing (`SmartPdf.EInvoice`), AES-256 encryption, AcroForms, PAdES signing, SVG logo, and merge/stamp/sign snippets.
