using System.Globalization;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.EInvoice;
using SmartPdf.Tests.Fonts;

namespace SmartPdf.Tests.Showcase;

// Inside the namespace, so that the name wins over the namespace SmartPdf.EInvoice.
using EInvoice = SmartPdf.EInvoice.EInvoice;

/// <summary>
/// The showcase invoice: the C# form of <c>tests/corpus/invoice.json</c>. Fonts are external resources, so the JSON
/// stays readable and the host decides what they are.
/// </summary>
internal static class InvoiceShowcase
{
    private static readonly Color Navy = Color.Parse("#10294A");
    private static readonly Color Ink = Color.Parse("#1F2937");
    private static readonly Color Muted = Color.Parse("#64748B");
    private static readonly Color Line = Color.Parse("#DCE3EC");
    private static readonly Color Tint = Color.Parse("#F5F8FC");
    private static readonly Color Accent = Color.Parse("#5EEAD4");
    private static readonly Color Sky = Color.Parse("#B9CBE4");

    private static readonly (string Title, string Detail, decimal Quantity, decimal Price)[] Items =
    [
        ("Discovery workshop", "Two days on site with operations and dispatch", 2, 1450m),
        ("Stakeholder interviews", "Eight interviews with written summary", 8, 180m),
        ("User journey mapping", string.Empty, 1, 1200m),
        ("Information architecture", string.Empty, 1, 980m),
        ("Wireframes", "Desktop and mobile, 24 screens", 24, 95m),
        ("Visual design system", "Colors, type scale, components and icons", 1, 3600m),
        ("Dashboard design", string.Empty, 1, 1850m),
        ("Shipment tracking design", string.Empty, 1, 1420m),
        ("Clickable prototype", "For two rounds of usability tests", 1, 1650m),
        ("Usability testing", "Ten sessions, recorded and analysed", 10, 160m),
        ("Frontend implementation", string.Empty, 64, 115m),
        ("Backend integration", "Transport management and billing interfaces", 48, 125m),
        ("Single sign-on", string.Empty, 12, 125m),
        ("Role and permission model", string.Empty, 10, 125m),
        ("Reporting module", "Exports as PDF and CSV", 22, 115m),
        ("Notification service", string.Empty, 14, 115m),
        ("Map view", "Live positions with clustering", 18, 115m),
        ("Accessibility audit", "WCAG 2.2 AA with remediation list", 1, 1900m),
        ("Accessibility fixes", string.Empty, 16, 115m),
        ("Performance tuning", string.Empty, 12, 125m),
        ("Automated tests", "End-to-end coverage of the booking flow", 20, 105m),
        ("Deployment pipeline", string.Empty, 1, 1350m),
        ("Data migration", "Three years of shipment history", 1, 2200m),
        ("Documentation", string.Empty, 12, 95m),
        ("Team training", "Two half-day sessions", 2, 750m),
        ("Project management", string.Empty, 30, 105m),
        ("Go-live support", "On call during the first week", 5, 640m),
        ("Hosting setup", "First three months included", 1, 890m),
    ];

    /// <summary>Resolves the two font resources of the invoice to the test fonts.</summary>
    internal static RenderOptions Options { get; } = new() { ResourceResolver = new FontResolver() };

    /// <summary>The structured form of the same invoice, built from the same items.</summary>
    internal static EInvoice CreateEInvoice() => new()
    {
        Profile = EInvoiceProfile.FacturXEN16931,
        InvoiceNumber = "INV-2026-0042",
        IssueDate = new DateOnly(2026, 12, 18),
        DueDate = new DateOnly(2027, 1, 15),
        DeliveryDate = new DateOnly(2026, 12, 18),
        CurrencyCode = "EUR",
        BuyerReference = "C-10482",
        PurchaseOrderReference = "AL-88213",
        Seller = new EInvoiceParty
        {
            Name = "Nordlicht Studio GmbH",
            Address = new EInvoiceAddress { Street = "Speicherstadt 12", PostalCode = "20457", City = "Hamburg", CountryCode = "DE" },
            VatId = "DE 318 442 907",
            ElectronicAddress = "billing@nordlicht.example",
            Contact = new EInvoiceContact { Name = "Billing", Telephone = "+49 40 0000000", Email = "billing@nordlicht.example" },
        },
        Buyer = new EInvoiceParty
        {
            Name = "Aurora Logistics AG",
            Address = new EInvoiceAddress { Street = "Hafenstraße 48", PostalCode = "28217", City = "Bremen", CountryCode = "DE" },
            ElectronicAddress = "accounts-payable@aurora.example",
        },
        PaymentMeans = new EInvoicePaymentMeans
        {
            Iban = "DE89 3704 0044 0532 0130 00",
            Bic = "COBADEFFXXX",
            PaymentTerms = "Payment is due within 28 days of the issue date, without deduction.",
            Reference = "INV-2026-0042",
        },
        Lines =
        [
            .. Items.Select(static (item, index) => new EInvoiceLine
            {
                Id = (index + 1).ToString(CultureInfo.InvariantCulture),
                Name = item.Title,
                Description = item.Detail.Length == 0 ? null : item.Detail,
                Quantity = item.Quantity,
                NetUnitPrice = item.Price,
                VatRate = 19,
            }),
        ],
        Allowances = [new EInvoiceAllowanceCharge { Reason = "Partner discount 3 %", Percent = 3, VatRate = 19 }],
    };

    internal static PdfDocument Create()
    {
        var subtotal = Items.Sum(static i => i.Quantity * i.Price);
        var discount = Math.Round(subtotal * 0.03m, 2);
        var tax = Math.Round((subtotal - discount) * 0.19m, 2);

        return new PdfDocument
        {
            Title = "Invoice INV-2026-0042",
            Language = "en-GB",
            Author = "Nordlicht Studio GmbH",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Theme = new Theme
            {
                Text = new TextStyle { FontFamily = "regular", FontSize = 9.5, Color = Ink, LineHeight = 1.35 },
                Heading1 = new TextStyle { FontFamily = "bold", FontSize = 26, LineHeight = 1.15 },
                Heading2 = new TextStyle { FontFamily = "bold", FontSize = 12.5, Color = Navy },
                Strong = new TextStyle { FontFamily = "bold" },
                Link = new TextStyle { Color = Color.Parse("#1D4ED8") },
                Styles =
                [
                    new("brand", new TextStyle { FontFamily = "bold", FontSize = 19, Color = Color.White }),
                    new("tagline", new TextStyle { FontSize = 9, Color = Sky }),
                    new("sender", new TextStyle { FontSize = 8.5, Color = Sky }),
                    new("number", new TextStyle { FontFamily = "bold", FontSize = 11, Color = Accent, Align = TextAlign.End }),
                    new("label", new TextStyle { FontFamily = "bold", FontSize = 8, Color = Muted }),
                    new("party", new TextStyle { FontFamily = "bold", FontSize = 10.5, Color = Navy }),
                    new("detail", new TextStyle { FontSize = 8, Color = Muted }),
                    new("footer", new TextStyle { FontSize = 7.5, Color = Muted }),
                ],
            },
            Resources =
            [
                new("bold", ResourceSource.External("fonts/NotoSans-Bold.ttf")),
                new("regular", ResourceSource.External("fonts/NotoSans-Regular.ttf")),
            ],
            Sections =
            [
                new Section
                {
                    Page = new PageSetup { Margin = Edges.Symmetric(Length.Mm(14), Length.Mm(16)) },
                    Footer = Footer(),
                    Content =
                    [
                        Masthead(),
                        new Spacer(18),
                        Parties(),
                        new Spacer(16),
                        new Heading(2, "Services"),
                        new Spacer(6),
                        LineItems(),
                        new Spacer(12),
                        Totals(subtotal, discount, tax),
                        new Spacer(14),
                        new Heading(2, "Payment terms"),
                        new Spacer(4),
                        Terms(),
                        new Spacer(10),
                        new Paragraph(
                        [
                            "Questions about this invoice? Write to ",
                            new Link("billing@nordlicht.example") { Uri = "mailto:billing@nordlicht.example" },
                            " or visit ",
                            new Link("nordlicht.example/invoices") { Uri = "https://nordlicht.example/invoices" },
                            ".",
                        ]),
                    ],
                },
            ],
        };
    }

    private static Box Masthead() => new(
    [
        new Row(
        [
            new Column(
            [
                new Paragraph("Nordlicht Studio") { StyleName = "brand" },
                new Paragraph("Design and engineering for digital products") { StyleName = "tagline" },
                new Spacer(10),
                new Paragraph("Speicherstadt 12 · 20457 Hamburg · Germany") { StyleName = "sender" },
                new Paragraph("VAT ID DE 318 442 907") { StyleName = "sender" },
            ]),
            new Column(
            [
                new Heading(1, "Invoice") { Style = new TextStyle { Color = Color.White, Align = TextAlign.End } },
                new Paragraph("INV-2026-0042") { StyleName = "number" },
                new Spacer(6),
                new Paragraph("Amount due by 15 January 2027") { StyleName = "sender", Style = new TextStyle { Align = TextAlign.End } },
            ]),
        ]) { Gap = 16 },
    ])
    {
        Style = new BoxStyle
        {
            Background = Navy,
            CornerRadius = 10,
            Padding = Edges.Symmetric(18, 20),
        },
    };

    private static Row Parties() => new(
    [
        new Column(
        [
            new Paragraph("BILLED TO") { StyleName = "label" },
            new Spacer(3),
            new Paragraph("Aurora Logistics AG") { StyleName = "party" },
            new Paragraph("Accounts Payable\nHafenstraße 48\n28217 Bremen\nGermany"),
        ]),
        new Column(
        [
            new Paragraph("PROJECT") { StyleName = "label" },
            new Spacer(3),
            new Paragraph("Customer portal 2.0") { StyleName = "party" },
            new Paragraph("Purchase order AL-88213\nContact: Jana Petersen\nSeptember to December 2026"),
        ]),
        new Table(
        [
            new TableRow(["Issue date", "18 Dec 2026"]),
            new TableRow(["Due date", "15 Jan 2027"]),
            new TableRow(["Customer", "C-10482"]),
            new TableRow(["Currency", "EUR"]),
        ])
        {
            Columns = [TableTrack.Fr(), TableTrack.Auto with { Align = TextAlign.End }],
            HeaderColumns = 1,
            Style = new TableStyle
            {
                CellPadding = Edges.Symmetric(3, 2),
                RowBorder = new Border { Width = 0.5, Color = Line },
                HeaderText = new TextStyle { Color = Muted },
            },
        },
    ])
    {
        Gap = 18,
    };

    private static Table LineItems() => new(
    [
        new TableRow(["#", "Description", "Qty", "Unit price", "Amount"]),
        .. Items.Select(static (item, index) => new TableRow(
        [
            (index + 1).ToString(CultureInfo.InvariantCulture),
            item.Detail.Length == 0
                ? new TableCell(item.Title)
                : new TableCell([new Paragraph(item.Title), new Paragraph(item.Detail) { StyleName = "detail" }]),
            item.Quantity.ToString(CultureInfo.InvariantCulture),
            Money(item.Price),
            Money(item.Quantity * item.Price),
        ])),
    ])
    {
        HeaderRows = 1,
        Columns =
        [
            TableTrack.Pt(24),
            TableTrack.Fr(),
            TableTrack.Pt(34) with { Align = TextAlign.End },
            TableTrack.Pt(72) with { Align = TextAlign.End },
            TableTrack.Pt(76) with { Align = TextAlign.End },
        ],
        Style = new TableStyle
        {
            CellPadding = Edges.Symmetric(4.5, 6),
            HeaderBackground = Color.Parse("#E6EDF7"),
            AlternateRowBackground = Tint,
            RowBorder = new Border { Width = 0.5, Color = Line },
            Border = new Border { Width = 0.75, Color = Line },
            HeaderText = new TextStyle { FontFamily = "bold", FontSize = 8.5, Color = Navy },
        },
    };

    private static Row Totals(decimal subtotal, decimal discount, decimal tax) => new(
    [
        new Column([]),
        new Box(
        [
            new Table(
            [
                new TableRow(["Subtotal", Money(subtotal)]),
                new TableRow(["Partner discount 3 %", "−" + Money(discount)]),
                new TableRow(["VAT 19 %", Money(tax)]),
                new TableRow(["Total due", Money(subtotal - discount + tax)])
                {
                    Style = new TextStyle { FontFamily = "bold", FontSize = 12.5, Color = Navy },
                },
            ])
            {
                Columns = [TableTrack.Fr(), TableTrack.Auto with { Align = TextAlign.End }],
                HeaderColumns = 1,
                Style = new TableStyle
                {
                    CellPadding = Edges.Symmetric(3.5, 4),
                    RowBorder = new Border { Width = 0.5, Color = Color.Parse("#C7D2E0") },
                },
            },
        ])
        {
            Style = new BoxStyle
            {
                Width = 250,
                Background = Color.Parse("#EDF2F9"),
                CornerRadius = 8,
                Padding = Edges.Symmetric(8, 10),
            },
        },
    ])
    {
        KeepTogether = true,
    };

    private static List Terms() => new(
    [
        "Payment is due within 28 days of the issue date, without deduction.",
        "Transfer to IBAN DE89 3704 0044 0532 0130 00, BIC COBADEFFXXX.",
        "Quote the invoice number INV-2026-0042 as the payment reference.",
        "Late payments accrue interest of 9 percentage points above the base rate (§ 288 BGB).",
    ])
    {
        Ordered = true,
    };

    private static Column Footer() => new(
    [
        new Divider { Color = Line, Thickness = 0.75 },
        new Spacer(6),
        new Row(
        [
            new Paragraph("Nordlicht Studio GmbH · Amtsgericht Hamburg HRB 000000") { StyleName = "footer" },
            new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()])
            {
                StyleName = "footer",
                Style = new TextStyle { Align = TextAlign.End },
            },
        ]),
    ]);

    private static string Money(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture) + " €";

    private sealed class FontResolver : IResourceResolver
    {
        public ReadOnlyMemory<byte>? Resolve(string name, ExternalResource resource) => name switch
        {
            "regular" => TestFonts.Bytes("NotoSans-Regular.ttf"),
            "bold" => TestFonts.Bytes("NotoSans-Bold.ttf"),
            _ => null,
        };
    }
}
