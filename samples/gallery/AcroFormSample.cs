using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

namespace SmartPdf.Gallery;

internal static class AcroFormSample
{
    public static PdfDocument Create() => new()
    {
        Title = "Customer Onboarding Form",
        Language = "en-US",
        Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
        Theme = new Theme
        {
            Text = new TextStyle { FontSize = 10, Color = Color.Parse("#0F172A"), LineHeight = 1.45 },
            Heading1 = new TextStyle { FontSize = 20, Weight = FontWeight.Bold, Color = Color.Parse("#0F172A") },
        },
        Sections =
        [
            new Section
            {
                Page = new PageSetup { Size = PageSize.A4, Margin = Edges.All(48) },
                Content =
                [
                    new Heading(1, "Customer Onboarding Form"),
                    new Paragraph("Fillable PDF/A-2b + PDF/UA-1 form with real AcroForm fields and appearance streams.")
                    {
                        Style = new TextStyle { FontSize = 9.5, Color = Color.Parse("#475569") },
                    },
                    new Spacer(18),
                    new TextField("company") { Label = "Company name", Value = "Acme GmbH", Width = 320, Required = true },
                    new Spacer(10),
                    new TextField("email") { Label = "Billing email", Placeholder = "billing@company.com", Width = 320, Required = true },
                    new Spacer(10),
                    new Dropdown("plan")
                    {
                        Label = "Subscription tier",
                        Options = ["Starter", "Business", "Enterprise"],
                        Selected = "Enterprise",
                        Width = 220,
                    },
                    new Spacer(10),
                    new TextField("notes") { Label = "Deployment notes", Multiline = true, Width = 420, Height = 72 },
                    new Spacer(12),
                    new CheckBox("einvoice") { Label = "Deliver ZUGFeRD / Factur-X hybrid invoices automatically", Checked = true },
                ],
            },
        ],
    };
}
