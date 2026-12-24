using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

namespace SmartPdf.Tests.Json;

internal static class SampleDocuments
{
    /// <summary>A document that uses every node type and sets every property.</summary>
    internal static PdfDocument Full()
    {
        var style = new TextStyle
        {
            FontFamily = "body",
            Weight = FontWeight.Bold,
            FontSize = Length.Pt(11),
            Color = Color.Rgba(1, 2, 3, 4),
            LineHeight = 1.4,
            LetterSpacing = Length.Mm(0.1),
            Align = TextAlign.Justify,
        };

        return new PdfDocument
        {
            Title = "Rechnung 2026 – €",
            Language = "de-DE",
            Author = "SmartPdf",
            Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
            Theme = new Theme
            {
                Text = style,
                Paragraph = style,
                Heading1 = style,
                Heading2 = style,
                Heading3 = style,
                Heading4 = style,
                Heading5 = style,
                Heading6 = style,
                Strong = style,
                Emphasis = style,
                Link = style,
            },
            Resources =
            [
                new("logo", ResourceSource.External("logo.png")),
                new("body.font", ResourceSource.Inline(new byte[] { 0, 1, 254, 255 })),
            ],
            FacturX = new FacturXMetadata
            {
                ConformanceLevel = FacturXConformanceLevel.Extended,
                DocumentFileName = "xrechnung.xml",
                Version = "2.0",
                DocumentType = "ORDER",
            },
            Attachments =
            [
                new Attachment("body.font")
                {
                    Name = "factur-x.xml",
                    MimeType = "text/xml",
                    Relationship = AttachmentRelationship.Alternative,
                    Description = "Factur-X invoice",
                    Modified = new DateTimeOffset(2026, 1, 31, 9, 30, 0, TimeSpan.FromHours(-5)),
                },
            ],
            Sections =
            [
                new Section
                {
                    Page = new PageSetup
                    {
                        Size = new PageSize { Width = Length.Mm(100), Height = Length.Mm(200.5) },
                        Margin = new Edges { Top = Length.Pt(1), Right = Length.Pt(2), Bottom = Length.Pt(3), Left = Length.Pt(4) },
                    },
                    Header = new Paragraph("header"),
                    Footer = new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()]),
                    Background = new Positioned(new Spacer(Length.Pt(1)))
                    {
                        Anchor = Anchor.BottomRight,
                        X = Length.Pt(1),
                        Y = Length.Pt(2),
                        Width = Length.Pt(3),
                        Height = Length.Pt(4),
                        Rotation = -35,
                    },
                    Foreground = new Paragraph("watermark"),
                    Content =
                    [
                        new Heading(1, "Title") { Style = style, KeepWithNext = true },
                        new Paragraph([new Strong([new Emphasis("both")]), new TextRun("run") { Style = style }])
                        {
                            Style = style,
                            KeepTogether = true,
                            BreakBefore = true,
                        },
                        new Row([new Column([new Spacer(Length.Mm(3))]) { Gap = Length.Pt(2) }]) { Gap = Length.Mm(4) },
                        new Box([new Divider { Color = Color.Parse("#FF0000"), Thickness = Length.Pt(0.5) }])
                        {
                            Style = new BoxStyle
                            {
                                Padding = Edges.All(Length.Pt(5)),
                                Margin = Edges.Symmetric(Length.Pt(1), Length.Pt(2)),
                                Background = Color.White,
                                Border = new Border { Width = Length.Pt(1), Color = Color.Rgb(9, 9, 9) },
                                CornerRadius = Length.Pt(3),
                                Width = Length.Pt(100),
                                Height = Length.Pt(50),
                            },
                        },
                        new Image("logo") { Alt = "Logo", Width = Length.Mm(40), Height = Length.Mm(10) },
                        new Image("logo") { Alt = AltText.Decorative },
                        new TextField("text")
                        {
                            Label = "Text",
                            Value = "value",
                            Placeholder = "placeholder",
                            Width = Length.Pt(100),
                            Height = Length.Pt(30),
                            Multiline = true,
                            ReadOnly = true,
                            Required = true,
                            MaxLength = 10,
                        },
                        new CheckBox("check") { Label = "Check", Checked = true, Size = Length.Pt(10), ReadOnly = true },
                        new Dropdown("drop")
                        {
                            Label = "Drop",
                            Options = ["a", "b"],
                            Selected = "a",
                            Width = Length.Pt(80),
                            Height = Length.Pt(20),
                            ReadOnly = true,
                        },
                        new Paragraph([new Link("site") { Uri = "https://example.com", Alt = "Our site" }]),
                        new Table(
                        [
                            new TableRow([new TableCell("head") { ColSpan = 2, RowSpan = 1, Background = Color.White, Style = style }])
                            {
                                Background = Color.White,
                                Style = style,
                            },
                        ])
                        {
                            Columns = [TableTrack.Auto, TableTrack.Fr(2) with { Align = TextAlign.End }],
                            HeaderRows = 1,
                            HeaderColumns = 1,
                            Style = new TableStyle
                            {
                                CellPadding = Edges.All(Length.Pt(1)),
                                Border = new Border { Width = Length.Pt(1) },
                                RowBorder = new Border { Width = Length.Pt(1) },
                                ColumnBorder = new Border { Width = Length.Pt(1) },
                                HeaderBackground = Color.White,
                                AlternateRowBackground = Color.White,
                                Text = style,
                                HeaderText = style,
                            },
                        },
                        new PageBreak(),
                        new LayerStack(new Paragraph("primary"))
                        {
                            Background = [new Divider()],
                            Foreground = [new Positioned(new Paragraph("badge")) { Anchor = Anchor.TopRight }],
                        },
                        new List([new ListItem("item")])
                        {
                            Ordered = true,
                            Start = 3,
                            Indent = Length.Pt(20),
                            Gap = Length.Pt(2),
                            Style = style,
                        },
                    ],
                },
                new Section { Page = new PageSetup { Size = PageSize.Letter, Margin = Edges.All(Length.Zero) } },
            ],
        };
    }
}
