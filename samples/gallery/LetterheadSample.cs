using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

namespace SmartPdf.Gallery;

internal static class LetterheadSample
{
    private const string LogoSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 36" width="120" height="36">
          <defs>
            <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
              <stop offset="0%" stop-color="#4F46E5"/>
              <stop offset="100%" stop-color="#06B6D4"/>
            </linearGradient>
          </defs>
          <rect x="0" y="2" width="32" height="32" rx="8" fill="url(#g)"/>
          <path d="M9 18 L15 24 L24 12" fill="none" stroke="#FFFFFF" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"/>
          <rect x="42" y="10" width="68" height="6" rx="3" fill="#0F172A"/>
          <rect x="42" y="21" width="46" height="4" rx="2" fill="#64748B"/>
        </svg>
        """;

    public static PdfDocument Create()
    {
        var indigo = Color.Parse("#4F46E5");
        var slate900 = Color.Parse("#0F172A");
        var slate600 = Color.Parse("#475569");
        var slate300 = Color.Parse("#CBD5E1");
        var emerald = Color.Parse("#059669");

        return new PdfDocument
        {
            Title = "Branded Letterhead with Watermark & Fold Marks",
            Language = "en-US",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Resources = [new("brand-logo", ResourceSource.Inline(Encoding.UTF8.GetBytes(LogoSvg)))],
            Theme = new Theme
            {
                Text = new TextStyle { FontSize = 10, Color = slate900, LineHeight = 1.55 },
                Heading1 = new TextStyle { FontSize = 18, Weight = FontWeight.Bold, Color = slate900 },
            },
            Sections =
            [
                new Section
                {
                    Page = new PageSetup { Size = PageSize.A4, Margin = new Edges { Top = 96, Right = 54, Bottom = 64, Left = 54 } },
                    Background = new Column(
                    [
                        new Positioned(new Box([]) { Style = new BoxStyle { Background = indigo } })
                        {
                            Anchor = Anchor.TopLeft, X = 0, Y = 0, Width = 595.28, Height = 8,
                        },
                        new Positioned(new Box([]) { Style = new BoxStyle { Background = slate300 } })
                        {
                            Anchor = Anchor.TopLeft, X = 10, Y = 297, Width = 14, Height = 0.5,
                        },
                        new Positioned(new Box([]) { Style = new BoxStyle { Background = slate300 } })
                        {
                            Anchor = Anchor.TopLeft, X = 10, Y = 595, Width = 14, Height = 0.5,
                        },
                        new Positioned(new Image("brand-logo") { Alt = "SmartPdf logo", Width = 120, Height = 36 })
                        {
                            Anchor = Anchor.TopLeft, X = 54, Y = 34, Width = 120,
                        },
                    ]),
                    Foreground = new Positioned(new Paragraph("CONFIDENTIAL")
                    {
                        Style = new TextStyle { FontSize = 62, Weight = FontWeight.Bold, Color = Color.Parse("#4F46E51C") },
                    })
                    {
                        Anchor = Anchor.Center, Rotation = -35,
                    },
                    Content =
                    [
                        new LayerStack(
                            new Box(
                            [
                                new Heading(1, "Quarterly Architecture Memo"),
                                new Spacer(4),
                                new Paragraph("Prepared for Engineering Leadership · December 2026")
                                {
                                    Style = new TextStyle { FontSize = 9, Color = slate600 },
                                },
                            ])
                            {
                                Style = new BoxStyle
                                {
                                    Padding = Edges.All(16),
                                    Background = Color.Parse("#F8FAFC"),
                                    Border = new Border { Width = 0.75, Color = slate300 },
                                    CornerRadius = 8,
                                },
                            })
                        {
                            Foreground =
                            [
                                new Positioned(new Box(
                                [
                                    new Paragraph("APPROVED")
                                    {
                                        Style = new TextStyle { FontSize = 7.5, Weight = FontWeight.Bold, Color = Color.White },
                                    },
                                ])
                                {
                                    Style = new BoxStyle
                                    {
                                        Padding = Edges.Symmetric(3, 8),
                                        Background = emerald,
                                        CornerRadius = 10,
                                    },
                                })
                                {
                                    Anchor = Anchor.TopRight, X = 12, Y = 12,
                                },
                            ],
                        },
                        new Spacer(20),
                        new Paragraph("This letterhead demonstrates pixel-exact layering on top of normal document flow:"),
                        new Spacer(8),
                        new List(
                        [
                            new ListItem([new Paragraph("Full-bleed accent bar and DIN fold marks anchored to page edges via Section.Background.")]),
                            new ListItem([new Paragraph("Inline vector SVG logo with a native PDF linear gradient (zero rasterisation).")]),
                            new ListItem([new Paragraph("Diagonal semi-transparent watermark in Section.Foreground with rotation around Anchor.Center.")]),
                            new ListItem([new Paragraph("Floating status badge pinned to the corner of a card via LayerStack + Positioned.")]),
                        ]),
                    ],
                },
            ],
        };
    }
}
