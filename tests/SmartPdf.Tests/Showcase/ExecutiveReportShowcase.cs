using System.Globalization;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Layout;
using SmartPdf.Core.Model;
using SmartPdf.Tests.Fonts;

namespace SmartPdf.Tests.Showcase;

/// <summary>
/// The showcase report of a fictional company: the C# form of <c>tests/corpus/executive-report.json</c>. Every figure
/// in the key metrics, the table and the chart comes from one list of markets, so the pages cannot contradict each other.
/// </summary>
internal static class ExecutiveReportShowcase
{
    private static readonly Color Indigo950 = Color.Parse("#1E1B4B");
    private static readonly Color Indigo800 = Color.Parse("#3730A3");
    private static readonly Color Indigo600 = Color.Parse("#4F46E5");
    private static readonly Color Indigo300 = Color.Parse("#A5B4FC");
    private static readonly Color Indigo200 = Color.Parse("#C7D2FE");
    private static readonly Color Indigo50 = Color.Parse("#EEF2FF");
    private static readonly Color Slate900 = Color.Parse("#0F172A");
    private static readonly Color Slate700 = Color.Parse("#334155");
    private static readonly Color Slate500 = Color.Parse("#64748B");
    private static readonly Color Slate200 = Color.Parse("#E2E8F0");
    private static readonly Color Slate50 = Color.Parse("#F8FAFC");
    private static readonly Color Teal600 = Color.Parse("#0D9488");
    private static readonly Color Teal50 = Color.Parse("#F0FDFA");
    private static readonly Color Amber600 = Color.Parse("#D97706");
    private static readonly Color Amber50 = Color.Parse("#FFFBEB");
    private static readonly Color Emerald700 = Color.Parse("#047857");

    /// <summary>The regions and their markets. ARR is in millions of euros; growth and retention are percentages.</summary>
    private static readonly (string Name, Color Bar, (string Name, decimal Arr, int Growth, int Retention, int Customers)[] Markets)[] Regions =
    [
        ("Europe", Indigo600,
        [
            ("DACH", 9.8m, 28, 117, 486),
            ("United Kingdom & Ireland", 4.9m, 33, 119, 241),
            ("Nordics", 3.6m, 29, 121, 198),
            ("France", 2.9m, 26, 114, 152),
            ("Benelux", 1.9m, 31, 118, 117),
            ("Southern Europe", 1.4m, 22, 111, 96),
            ("Central & Eastern Europe", 0.9m, 38, 116, 83),
        ]),
        ("North America", Teal600,
        [
            ("United States · East", 6.1m, 36, 123, 214),
            ("United States · West", 5.3m, 34, 122, 187),
            ("United States · Central", 2.4m, 29, 117, 104),
            ("Canada", 1.4m, 27, 115, 71),
        ]),
        ("Asia-Pacific", Amber600,
        [
            ("Japan", 2.1m, 41, 119, 58),
            ("Australia & New Zealand", 1.8m, 32, 118, 74),
            ("Southeast Asia", 1.1m, 47, 116, 49),
            ("India", 0.7m, 52, 113, 38),
        ]),
        ("Latin America & Middle East", Slate500,
        [
            ("Brazil", 1.0m, 24, 109, 44),
            ("Middle East", 0.7m, 44, 121, 27),
            ("Mexico", 0.6m, 21, 108, 22),
        ]),
    ];

    /// <summary>Resolves the two font resources of the report to the test fonts.</summary>
    internal static RenderOptions Options { get; } = new() { ResourceResolver = new FontResolver() };

    internal static PdfDocument Create()
    {
        var total = Totals.Of(Regions.SelectMany(static r => r.Markets));
        return new PdfDocument
        {
            Title = "Meridian Cloud Q4 2026 Executive Report",
            Language = "en-GB",
            Author = "Meridian Cloud SE",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Theme = new Theme
            {
                Text = new TextStyle { FontFamily = "regular", FontSize = 9.5, Color = Slate700, LineHeight = 1.45 },
                Heading1 = new TextStyle { FontFamily = "bold", FontSize = 29, LineHeight = 1.15, Color = Color.White },
                Heading2 = new TextStyle { FontFamily = "bold", FontSize = 13.5, LineHeight = 1.3, Color = Indigo950 },
                Strong = new TextStyle { FontFamily = "bold", Color = Slate900 },
                Emphasis = new TextStyle { Color = Indigo600 },
                Link = new TextStyle { FontFamily = "bold", Color = Indigo600 },
                Styles =
                [
                    new("running", new TextStyle { FontSize = 7.5, Color = Slate500 }),
                    new("brand", new TextStyle { FontFamily = "bold", FontSize = 7.5, Color = Indigo800, LetterSpacing = 0.8 }),
                    new("eyebrow", new TextStyle { FontFamily = "bold", FontSize = 8, Color = Indigo300, LetterSpacing = 1.2 }),
                    new("lede", new TextStyle { FontSize = 10.5, Color = Indigo200 }),
                    new("badge", new TextStyle { FontFamily = "bold", FontSize = 26, Color = Color.White, LineHeight = 1.15, Align = TextAlign.Center }),
                    new("badge-year", new TextStyle { FontFamily = "bold", FontSize = 8, Color = Indigo200, LetterSpacing = 0.8, Align = TextAlign.Center }),
                    new("meta-label", new TextStyle { FontFamily = "bold", FontSize = 7, Color = Indigo300, LetterSpacing = 0.8 }),
                    new("meta", new TextStyle { FontSize = 9, Color = Color.White }),
                    new("kpi-label", new TextStyle { FontFamily = "bold", FontSize = 7, Color = Slate500, LetterSpacing = 0.6 }),
                    new("kpi", new TextStyle { FontFamily = "bold", FontSize = 26, Color = Slate900, LineHeight = 1.25 }),
                    new("kpi-delta", new TextStyle { FontFamily = "bold", FontSize = 8.5, Color = Emerald700 }),
                    new("caption", new TextStyle { FontSize = 7.5, Color = Slate500 }),
                    new("guidance", new TextStyle { FontFamily = "bold", FontSize = 14, Color = Indigo950 }),
                    new("bar-label", new TextStyle { FontSize = 8.5 }),
                    new("bar-value", new TextStyle { FontFamily = "bold", FontSize = 8.5, Color = Slate900, Align = TextAlign.End }),
                    new("callout", new TextStyle { Color = Indigo950 }),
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
                    Page = new PageSetup { Margin = Edges.Symmetric(Length.Mm(12), Length.Mm(16)) },
                    Header = RunningHeader(),
                    Footer = RunningFooter(),
                    Content =
                    [
                        Hero(),
                        new Spacer(14),
                        KeyMetrics(total),
                        new Spacer(18),
                        .. ExecutiveSummary(total),
                        new Spacer(16),
                        new Heading(2, "Regional performance"),
                        new Spacer(4),
                        new Paragraph("Annual recurring revenue at quarter end, growth against Q4 2025 and trailing twelve-month net revenue retention.")
                        {
                            KeepWithNext = true,
                        },
                        new Spacer(8),
                        RegionTable(total),
                        new Spacer(20),
                        ArrMix(total),
                        new Spacer(20),
                        .. Initiatives(),
                        new Spacer(20),
                        Outlook(),
                        new Spacer(16),
                        NextSteps(),
                    ],
                },
            ],
        };
    }

    private static Column RunningHeader() => new(
    [
        new Row(
        [
            new Paragraph("MERIDIAN CLOUD") { StyleName = "brand" },
            new Paragraph("Q4 2026 Executive Report · Confidential")
            {
                StyleName = "running",
                Style = new TextStyle { Align = TextAlign.End },
            },
        ]),
        new Spacer(5),
        new Divider { Color = Slate200, Thickness = 0.75 },
        new Spacer(12),
    ]);

    private static Column RunningFooter() => new(
    [
        new Spacer(10),
        new Divider { Color = Slate200, Thickness = 0.75 },
        new Spacer(5),
        new Row(
        [
            new Paragraph("Meridian Cloud SE · For the Supervisory Board · Unaudited figures") { StyleName = "running" },
            new Box([
                new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()])
                {
                    StyleName = "running",
                    Style = new TextStyle { Align = TextAlign.End },
                },
            ])
            {
                Style = new BoxStyle { Width = 90 },
            },
        ]),
    ]);

    private static Box Hero() => new(
    [
        new Row(
        [
            new Column(
            [
                new Paragraph("QUARTERLY BUSINESS REVIEW") { StyleName = "eyebrow" },
                new Spacer(6),
                new Heading(1, "Q4 Executive Report"),
                new Spacer(4),
                new Paragraph("Record recurring revenue, stronger retention and a clear path to durable profitability.")
                {
                    StyleName = "lede",
                },
            ]),
            new Box(
            [
                new Paragraph("Q4") { StyleName = "badge" },
                new Paragraph("FY 2026") { StyleName = "badge-year" },
            ])
            {
                Style = new BoxStyle { Width = 82, Background = Indigo600, CornerRadius = 12, Padding = Edges.Symmetric(12, 6) },
            },
        ])
        {
            Gap = 22,
        },
        new Spacer(16),
        new Divider { Color = Indigo800, Thickness = 0.75 },
        new Spacer(10),
        new Row(
        [
            Metadata("REPORTING PERIOD", "1 October – 31 December 2026"),
            Metadata("PREPARED BY", "Office of the CEO and CFO"),
            Metadata("PUBLISHED", "14 January 2027"),
        ])
        {
            Gap = 16,
        },
    ])
    {
        Style = new BoxStyle { Background = Indigo950, CornerRadius = 14, Padding = Edges.Symmetric(20, 24) },
    };

    private static Column Metadata(string label, string value) => new(
    [
        new Paragraph(label) { StyleName = "meta-label" },
        new Spacer(2),
        new Paragraph(value) { StyleName = "meta" },
    ]);

    private static Row KeyMetrics(Totals total) => new(
    [
        Metric(Indigo600, Indigo50, "ANNUAL RECURRING REVENUE", Millions(total.Arr), $"+{Whole(total.Growth)} % year over year", "Plan: €46.0M · 106 % attained"),
        Metric(Teal600, Teal50, "NET REVENUE RETENTION", $"{Whole(total.Retention)} %", "+4 pts year over year", "Trailing twelve months"),
        Metric(Amber600, Amber50, "GROSS MARGIN", "81.4 %", "+2.6 pts year over year", "Infrastructure cost per seat −18 %"),
    ])
    {
        Gap = 10,
    };

    // The accent is the outer box showing above the tinted inner one, which gives a coloured top edge with round corners.
    private static Box Metric(Color accent, Color tint, string label, string value, string delta, string caption) => new(
    [
        new Box(
        [
            new Paragraph(label) { StyleName = "kpi-label" },
            new Spacer(3),
            new Paragraph(value) { StyleName = "kpi" },
            new Paragraph(delta) { StyleName = "kpi-delta" },
            new Spacer(2),
            new Paragraph(caption) { StyleName = "caption" },
        ])
        {
            Style = new BoxStyle { Background = tint, CornerRadius = 7, Padding = Edges.Symmetric(10, 12) },
        },
    ])
    {
        Style = new BoxStyle
        {
            Background = accent,
            CornerRadius = 8,
            Padding = new Edges { Top = 3 },
        },
    };

    private static BlockNode[] ExecutiveSummary(Totals total) =>
    [
        new Heading(2, "Executive summary"),
        new Spacer(5),
        new Paragraph(
        [
            "Meridian closed the fourth quarter at ",
            new Strong($"{Millions(total.Arr)} annual recurring revenue"),
            $", up {Whole(total.Growth)} % on the prior year and ahead of plan for the sixth quarter in a row. Expansion in existing accounts did most of the work: net revenue retention reached ",
            new Strong($"{Whole(total.Retention)} %"),
            ", driven by workflow automation and the new analytics tier. ",
            new Emphasis("Enterprise customers now contribute more than half of new recurring revenue."),
        ]),
        new Spacer(7),
        new Paragraph(
        [
            "Efficiency improved alongside growth. Gross margin rose to ",
            new Strong("81.4 %"),
            " after the platform moved to a unified data layer, and free cash flow was positive for the full quarter. Our focus for 2027 is to keep this profile while we scale the North American field organisation and fulfil the regulatory commitments of our financial-services customers.",
        ]),
    ];

    private static Table RegionTable(Totals total) => new(
    [
        new TableRow(["Market", "ARR (€M)", "Share", "Growth", "NRR", "Customers"]),
        .. Regions.SelectMany(region => (IEnumerable<TableRow>)
        [
            Figures(region.Name, Totals.Of(region.Markets), total.Arr) with
            {
                Style = new TextStyle { FontFamily = "bold", Color = Indigo950 },
            },
            .. region.Markets.Select(market => Figures(
                new TableCell([new Box([new Paragraph(market.Name)]) { Style = new BoxStyle { Padding = new Edges { Left = 10 } } }]),
                Totals.Of([market]),
                total.Arr)),
        ]),
        Figures("Total", total, total.Arr) with
        {
            Style = new TextStyle { FontFamily = "bold", FontSize = 10.5, Color = Indigo950 },
        },
    ])
    {
        HeaderRows = 1,
        Columns =
        [
            TableTrack.Fr(),
            TableTrack.Pt(62) with { Align = TextAlign.End },
            TableTrack.Pt(52) with { Align = TextAlign.End },
            TableTrack.Pt(58) with { Align = TextAlign.End },
            TableTrack.Pt(52) with { Align = TextAlign.End },
            TableTrack.Pt(68) with { Align = TextAlign.End },
        ],
        Style = new TableStyle
        {
            CellPadding = Edges.Symmetric(3, 8),
            HeaderBackground = Indigo950,
            HeaderText = new TextStyle { FontFamily = "bold", FontSize = 8, Color = Color.White },
            AlternateRowBackground = Slate50,
            RowBorder = new Border { Width = 0.5, Color = Slate200 },
            Border = new Border { Width = 0.75, Color = Slate200 },
            Text = new TextStyle { FontSize = 8.5, LineHeight = 1.35 },
        },
    };

    private static TableRow Figures(TableCell name, Totals figures, decimal companyArr) => new(
    [
        name,
        figures.Arr.ToString("0.0", CultureInfo.InvariantCulture),
        $"{Whole(figures.Arr / companyArr * 100)} %",
        $"+{Whole(figures.Growth)} %",
        $"{Whole(figures.Retention)} %",
        figures.Customers.ToString("N0", CultureInfo.InvariantCulture),
    ]);

    // Bars are plain boxes. The labels carry every value, so the chart reads the same without seeing it.
    private static Column ArrMix(Totals total)
    {
        const double track = 260;
        var largest = Regions.Max(static r => Totals.Of(r.Markets).Arr);
        return new Column(
        [
            new Heading(2, "Where recurring revenue comes from"),
            new Spacer(8),
            .. Regions.Select(region =>
            {
                var arr = Totals.Of(region.Markets).Arr;
                return new Row(
                [
                    new Box([new Paragraph(region.Name) { StyleName = "bar-label" }]) { Style = new BoxStyle { Width = 150 } },
                    new Box(
                    [
                        new Box([])
                        {
                            Style = new BoxStyle
                            {
                                Width = Math.Round(track * (double)(arr / largest), 2),
                                Height = 8,
                                Background = region.Bar,
                                CornerRadius = 4,
                            },
                        },
                    ])
                    {
                        Style = new BoxStyle
                        {
                            Width = track,
                            Background = Indigo50,
                            CornerRadius = 4,
                            Margin = new Edges { Top = 2.5, Bottom = 6 },
                        },
                    },
                    new Paragraph($"{Millions(arr)} · {Whole(arr / total.Arr * 100)} %") { StyleName = "bar-value" },
                ])
                {
                    Gap = 8,
                };
            }),
        ])
        {
            KeepTogether = true,
        };
    }

    private static BlockNode[] Initiatives() =>
    [
        new Heading(2, "Key strategic initiatives"),
        new Spacer(6),
        new List(
        [
            Initiative(
                "Scale the North American enterprise motion.",
                "Grow the field team from 22 to 34 quota carriers and open a Chicago hub by the end of Q2."),
            Initiative(
                "Ship the automation studio to general availability.",
                "Move 140 design partners to paid plans and make no-code workflows part of every enterprise offer."),
            Initiative(
                "Earn the trust of regulated industries.",
                "Complete the DORA readiness programme and offer customer-managed encryption keys in all regions."),
            Initiative(
                "Protect the efficiency gains.",
                "Hold gross margin above 80 % and keep the sales and marketing payback period under 18 months."),
        ])
        {
            Ordered = true,
            Gap = 6,
        },
    ];

    private static ListItem Initiative(string title, string detail) =>
        new([new Paragraph([new Strong(title), " " + detail])]);

    private static Column Outlook() => new(
    [
        new Heading(2, "Outlook for Q1 2027"),
        new Spacer(8),
        new Row(
        [
            Guidance("RECURRING REVENUE", "€51.5M – €52.5M", "Exit run rate on 31 March"),
            Guidance("NET REVENUE RETENTION", "116 % or higher", "Two large renewals fall due"),
            Guidance("GROSS MARGIN", "80 % to 82 %", "Includes the Chicago hub"),
        ])
        {
            Gap = 10,
        },
    ])
    {
        KeepTogether = true,
    };

    private static Box Guidance(string label, string value, string note) => new(
    [
        new Paragraph(label) { StyleName = "kpi-label" },
        new Paragraph(value) { StyleName = "guidance" },
        new Paragraph(note) { StyleName = "caption" },
    ])
    {
        Style = new BoxStyle
        {
            Border = new Border { Width = 0.75, Color = Slate200 },
            CornerRadius = 8,
            Padding = Edges.Symmetric(8, 12),
        },
    };

    private static Box NextSteps() => new(
    [
        new Paragraph(
        [
            "Explore the live metrics at ",
            new Link("meridian.example/reports/q4-2026") { Uri = "https://meridian.example/reports/q4-2026" },
            " or send questions to ",
            new Link("investors@meridian.example") { Uri = "mailto:investors@meridian.example" },
            ". The next report covers Q1 2027 and is due on 15 April 2027.",
        ])
        {
            StyleName = "callout",
        },
    ])
    {
        KeepTogether = true,
        Style = new BoxStyle
        {
            Background = Indigo50,
            Border = new Border { Width = 0.75, Color = Indigo200 },
            CornerRadius = 8,
            Padding = Edges.Symmetric(10, 14),
        },
    };

    private static string Millions(decimal amount) => "€" + amount.ToString("0.0", CultureInfo.InvariantCulture) + "M";

    private static string Whole(decimal value) =>
        Math.Round(value, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>The figures of one or more markets: sums, and averages weighted by revenue.</summary>
    private readonly record struct Totals(decimal Arr, decimal PriorArr, decimal WeightedRetention, int Customers)
    {
        internal decimal Growth => ((Arr / PriorArr) - 1) * 100;

        internal decimal Retention => WeightedRetention / Arr;

        internal static Totals Of(IEnumerable<(string Name, decimal Arr, int Growth, int Retention, int Customers)> markets) =>
            markets.Aggregate(
                default(Totals),
                static (sum, market) => new Totals(
                    sum.Arr + market.Arr,
                    sum.PriorArr + (market.Arr / (1 + (market.Growth / 100m))),
                    sum.WeightedRetention + (market.Arr * market.Retention),
                    sum.Customers + market.Customers));
    }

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
