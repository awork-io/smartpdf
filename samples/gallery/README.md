# SmartPdf Sample Gallery

Runnable C# examples covering SmartPdf's core features. Zero native dependencies — works on Linux, macOS, and Windows.

## Run

```bash
dotnet run --project samples/gallery/SmartPdf.Gallery.csproj
```

Generated PDFs are written to `samples/gallery/output/` (pass `--out <dir>` to pick another directory):

| Output PDF | What it demonstrates |
| --- | --- |
| `01-invoice-zugferd-qr.pdf` | B2B invoice with **ZUGFeRD / Factur-X EN 16931** XML (`SmartPdf.EInvoice`), vector **SEPA GiroCode QR** (`SmartPdf.Barcodes`), repeating table headers, PDF/A-3b + PDF/UA-1 |
| `02-executive-report.pdf` | 2-page Q4 Executive Report rendered from **compact JSON** (`Pdf.RenderJson`) with KPI cards, multi-page table, and vector chart |
| `03-watermarked-letterhead.pdf` | Branded letterhead using `Section.Background` / `Foreground`, `Positioned` fold marks & rotated watermark, `LayerStack` badge, and inline **SVG** logo |
| `04-interactive-acroform.pdf` | Accessible PDF/A-2b + PDF/UA-1 **AcroForm** (`TextField`, `CheckBox`, `Dropdown`) |
| `05-merged-stamped-bundle.pdf` | `Pdf.Merge` + `Pdf.Stamp` (page numbers + diagonal `COPY` watermark) on existing PDFs |
| `06-existing-pdf-facturx.pdf` | `Pdf.AttachFacturX` + `Pdf.ReadFacturX` + `Pdf.CheckPdfA3b` turning an existing PDF into a PDF/A-3b Factur-X invoice |
| `07-project-timeline-gantt.pdf` | A4 landscape **project timeline**: Gantt chart (inline **SVG** grid and dependencies, clipped progress pills, one-line labels with `MaxLines`, task links) plus a repeating-header task schedule, PDF/A-2b + PDF/UA-1 |
