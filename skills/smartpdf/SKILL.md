---
name: smartpdf
description: Create standards-compliant PDFs in .NET using SmartPdf's declarative C# record AST or compact JSON schema — including PDF/A-2b/3b/4, PDF/UA-1/2 accessibility, Factur-X/ZUGFeRD/XRechnung e-invoices, AcroForms, AES-256 encryption, PAdES signatures, and SVG import. Use when generating, styling, or debugging PDFs with SmartPdf.
---

# SmartPdf — Agent Usage Skill

SmartPdf is a **100% pure managed .NET** PDF creation library (zero native binaries, NativeAOT & Blazor WASM safe). It uses **one canonical declarative AST** (immutable C# records + `[...]` collection expressions) with **1:1 compact JSON parity** (`schema/smartpdf.schema.json`).

> **Never write nested fluent lambda chains** (QuestPDF style). Always construct immutable `PdfDocument` records or JSON matching `schema/smartpdf.schema.json`.

## 1. Choose the Right Package

| Package | When to use |
|---|---|
| `SmartPdf` | **Default choice.** Includes `SmartPdf.Core` + bundled OFL Noto Sans Regular, Bold & Italic (`doc.Save("out.pdf")`, `doc.Render()`, `Pdf.RenderJson(json)`). |
| `SmartPdf.Core` | Engine only (zero font data, pure BCL). Bring your own TTF/OTF fonts via `Resources` or `RenderOptions.DefaultFont`. |
| `SmartPdf.EInvoice` | Generate **ZUGFeRD 2.3 / Factur-X 1.0 (EN 16931)** and **XRechnung 3.0** CII XML and attach to a PDF in one line (`doc.WithEInvoice(invoice)`). |
| `SmartPdf.Svg` | Parse SVG XML into a vector PDF Form XObject (`SvgDocument.Parse` → `SvgPdfWriter.Write`). |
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
        Styles = new StyleMap
        {
            ["muted"] = new TextStyle { FontSize = 8.5, Color = Color.Parse("#64748B") },
            ["label"] = new TextStyle { FontSize = 8, Weight = FontWeight.Bold, Color = Color.Parse("#64748B") },
        },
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

## 4. Self-Correction Loop (Diagnostics & Layout Telemetry)

Never guess why a PDF failed or overflowed. Always inspect `result.Diagnostics` and `result.Layout`:

1. **Check `result.Succeeded` and `result.Diagnostics`:**
   - Every `Diagnostic` has `Code`, `Severity`, `Path` (JSON Pointer like `/sections/0/content/2`), `Message`, and `FixHint`.
   - Fix the exact node at `Path` and re-render.
2. **Check `result.Layout` (`LayoutReport`):**
   - Inspect `result.Layout.Pages` → `Boxes` (`NodePath`, `Bounds`, `BreakReason`, `Overflow`, `ResolvedFont`).
   - Catch overflowing boxes or unexpected page splits programmatically without OCR/screenshots.

## 5. Rules for Beautiful, Compliant PDFs

- **Accessibility (PDF/UA-1 / PDF/UA-2):** Always set `Title`, valid BCP-47 `Language` (e.g. `"en-US"`, `"de-DE"`), `Image.Alt` (or `AltText.Decorative` for decorative graphics), and `Label` on form fields (`TextField`, `CheckBox`, `Dropdown`). Under PDF/UA-1, do not skip heading levels (`H1` → `H2`, never `H1` → `H3`).
- **Pagination:** Use `BreakBefore = true`, `KeepTogether = true`, `KeepWithNext = true` on any block, `new PageBreak()` between blocks, or separate `Section`s to change page size/orientation/headers/footers. Set `HeaderRows = 1` on multi-page tables so headers repeat automatically.
- **Styling:** Put shared typography in `Theme` + `Theme.Styles` (`StyleName = "..."`). Use `FontWeight.Bold` for bold styles without hardcoding font resource names. Use `Box` (`Background`, `Border`, `CornerRadius`, `Padding`) + `Row`/`Column` (`Gap`) for cards, banners, and KPI grids.
- **Profiles:**
  - Archival + Accessible (PDF 1.7): `[ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1]`
  - E-Invoice / Attachments (PDF 1.7): `[ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA1]`
  - Modern PDF 2.0: `[ConformanceProfile.PdfA4, ConformanceProfile.PdfUA2]`
  - **Never** combine `PdfA*` with `RenderOptions.Encryption` (forbidden by PDF/A).

See [references/recipes.md](references/recipes.md) for E-Invoicing (`SmartPdf.EInvoice`), AES-256 encryption, AcroForms, PAdES signing, and SVG embedding snippets.
