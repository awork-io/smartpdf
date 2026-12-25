using System.Text;
using SmartPdf.Barcodes;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;

namespace SmartPdf.Gallery;

internal static class InvoiceWithZugferdSample
{
    public static (PdfDocument Document, Invoice EInvoice) Create()
    {
        var invoice = new Invoice
        {
            Profile = EInvoiceProfile.FacturXEN16931,
            InvoiceNumber = "INV-2026-042",
            IssueDate = new DateOnly(2026, 12, 25),
            DueDate = new DateOnly(2027, 1, 24),
            CurrencyCode = "EUR",
            Seller = new EInvoiceParty
            {
                Name = "Nordlicht Studio GmbH",
                VatId = "DE123456789",
                Address = new EInvoiceAddress
                {
                    Street = "Am Sandtorkai 42",
                    PostalCode = "20457",
                    City = "Hamburg",
                    CountryCode = "DE",
                },
                Contact = new EInvoiceContact { Name = "Billing Desk", Telephone = "+49 40 5550100", Email = "billing@nordlicht.example" },
            },
            Buyer = new EInvoiceParty
            {
                Name = "Kundenwerk AG",
                VatId = "DE987654321",
                Address = new EInvoiceAddress
                {
                    Street = "Torstrasse 101",
                    PostalCode = "10119",
                    City = "Berlin",
                    CountryCode = "DE",
                },
            },
            PaymentMeans = new EInvoicePaymentMeans
            {
                Iban = "DE89370400440532013000",
                Bic = "COBADEFFXXX",
                PaymentTerms = "Net 30 days. Scan the SEPA GiroCode QR to pay directly from your banking app.",
            },
            Lines =
            [
                new EInvoiceLine { Id = "1", Name = "Design System Architecture", Quantity = 16, UnitCode = "HUR", NetUnitPrice = 145.00m, VatRate = 19m },
                new EInvoiceLine { Id = "2", Name = "PDF/A-3b & Factur-X Integration", Quantity = 24, UnitCode = "HUR", NetUnitPrice = 155.00m, VatRate = 19m },
                new EInvoiceLine { Id = "3", Name = "Accessibility Audit (PDF/UA-1)", Quantity = 8, UnitCode = "HUR", NetUnitPrice = 140.00m, VatRate = 19m },
            ],
        };

        var totals = EInvoiceTotals.Calculate(invoice);
        var giroCode = EpcQrCode.Encode(new EpcPayment
        {
            BeneficiaryName = invoice.Seller.Name,
            Iban = invoice.PaymentMeans!.Iban!,
            Bic = invoice.PaymentMeans.Bic,
            Amount = totals.DuePayable,
            Text = $"Invoice {invoice.InvoiceNumber}",
        });
        var qrSvg = giroCode.ToSvg(moduleSize: 3, quietZone: 2);

        var slate900 = Color.Parse("#0F172A");
        var slate600 = Color.Parse("#475569");
        var slate200 = Color.Parse("#E2E8F0");
        var slate50 = Color.Parse("#F8FAFC");
        var indigo600 = Color.Parse("#4F46E5");

        var doc = new PdfDocument
        {
            Title = $"Invoice {invoice.InvoiceNumber}",
            Language = "en-GB",
            Author = invoice.Seller.Name,
            Conformance = [ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA1],
            Resources = [new("girocode", ResourceSource.Inline(Encoding.UTF8.GetBytes(qrSvg)))],
            Theme = new Theme
            {
                Text = new TextStyle { FontSize = 9.5, Color = slate900, LineHeight = 1.45 },
                Heading1 = new TextStyle { FontSize = 22, Weight = FontWeight.Bold, Color = slate900 },
                Heading2 = new TextStyle { FontSize = 11, Weight = FontWeight.Bold, Color = indigo600 },
                Styles =
                [
                    new("muted", new TextStyle { FontSize = 8.5, Color = slate600 }),
                    new("label", new TextStyle { FontSize = 7.5, Weight = FontWeight.Bold, Color = slate600, LetterSpacing = 0.6 }),
                    new("total", new TextStyle { FontSize = 11, Weight = FontWeight.Bold, Color = slate900 }),
                ],
            },
            Sections =
            [
                new Section
                {
                    Page = new PageSetup { Size = PageSize.A4, Margin = Edges.Symmetric(42, 44) },
                    Footer = new Paragraph("Nordlicht Studio GmbH · Am Sandtorkai 42 · 20457 Hamburg · VAT DE123456789")
                    {
                        StyleName = "muted",
                        Style = new TextStyle { Align = TextAlign.Center },
                    },
                    Content =
                    [
                        new Row(
                        [
                            new Column(
                            [
                                new Paragraph("NORDLICHT STUDIO GMBH") { StyleName = "label" },
                                new Heading(1, $"Invoice {invoice.InvoiceNumber}"),
                                new Paragraph($"Issued {invoice.IssueDate:yyyy-MM-dd} · Due {invoice.DueDate:yyyy-MM-dd}") { StyleName = "muted" },
                            ])
                            {
                                Gap = 2,
                            },
                            new Box(
                            [
                                new Paragraph("BILL TO") { StyleName = "label" },
                                new Paragraph(invoice.Buyer.Name) { Style = new TextStyle { Weight = FontWeight.Bold } },
                                new Paragraph($"{invoice.Buyer.Address.Street}, {invoice.Buyer.Address.PostalCode} {invoice.Buyer.Address.City}") { StyleName = "muted" },
                                new Paragraph($"VAT {invoice.Buyer.VatId}") { StyleName = "muted" },
                            ])
                            {
                                Style = new BoxStyle
                                {
                                    Padding = Edges.All(10),
                                    Background = slate50,
                                    Border = new Border { Width = 0.75, Color = slate200 },
                                    CornerRadius = 6,
                                },
                            },
                        ])
                        {
                            Gap = 16,
                        },
                        new Spacer(20),
                        new Table(
                        [
                            new TableRow(["#", "Description", "Hours", "Rate", "Amount"]),
                            .. invoice.Lines.Select(line => new TableRow(
                            [
                                line.Id,
                                line.Name,
                                $"{line.Quantity:0.#}",
                                $"€{line.NetUnitPrice:N2}",
                                $"€{line.Quantity * line.NetUnitPrice:N2}",
                            ])),
                        ])
                        {
                            Columns =
                            [
                                TableTrack.Pt(30),
                                TableTrack.Fr(3),
                                TableTrack.Pt(55) with { Align = TextAlign.End },
                                TableTrack.Pt(80) with { Align = TextAlign.End },
                                TableTrack.Pt(85) with { Align = TextAlign.End },
                            ],
                            HeaderRows = 1,
                            Style = new TableStyle
                            {
                                CellPadding = Edges.Symmetric(8, 8),
                                HeaderBackground = slate900,
                                HeaderText = new TextStyle { Color = Color.White, Weight = FontWeight.Bold, FontSize = 8.5 },
                                RowBorder = new Border { Width = 0.5, Color = slate200 },
                                AlternateRowBackground = slate50,
                            },
                        },
                        new Spacer(18),
                        new Row(
                        [
                            new Box(
                            [
                                new Row(
                                [
                                    new Image("girocode") { Alt = "SEPA GiroCode payment QR code", Width = 72, Height = 72 },
                                    new Column(
                                    [
                                        new Paragraph("PAY BY SEPA GIROCODE") { StyleName = "label" },
                                        new Paragraph($"IBAN {invoice.PaymentMeans.Iban}") { Style = new TextStyle { FontSize = 8.5, Weight = FontWeight.Bold } },
                                        new Paragraph($"BIC {invoice.PaymentMeans.Bic}") { StyleName = "muted" },
                                        new Paragraph(invoice.PaymentMeans.PaymentTerms!) { StyleName = "muted" },
                                    ])
                                    {
                                        Gap = 3,
                                    },
                                ])
                                {
                                    Gap = 12,
                                },
                            ])
                            {
                                Style = new BoxStyle
                                {
                                    Padding = Edges.All(12),
                                    Background = slate50,
                                    Border = new Border { Width = 0.75, Color = slate200 },
                                    CornerRadius = 6,
                                },
                            },
                            new Box(
                            [
                                TotalRow("Net subtotal", $"€{totals.TaxBasisTotal:N2}", "muted"),
                                TotalRow("VAT (19%)", $"€{totals.TaxTotal:N2}", "muted"),
                                new Spacer(4),
                                new Divider { Color = slate200, Thickness = 0.75 },
                                new Spacer(4),
                                TotalRow("Total due", $"€{totals.DuePayable:N2}", "total"),
                            ])
                            {
                                Style = new BoxStyle
                                {
                                    Padding = Edges.All(12),
                                    Border = new Border { Width = 0.75, Color = slate200 },
                                    CornerRadius = 6,
                                },
                            },
                        ])
                        {
                            Gap = 20,
                        },
                    ],
                },
            ],
        }.WithEInvoice(invoice);

        return (doc, invoice);
    }

    private static Row TotalRow(string label, string value, string styleName) => new(
    [
        new Paragraph(label) { StyleName = styleName },
        new Paragraph(value) { StyleName = styleName, Style = new TextStyle { Align = TextAlign.End } },
    ]);
}
