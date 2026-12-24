using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// Draws form fields. SmartPdf draws every appearance itself, so viewers need no <c>/NeedAppearances</c>, which
/// PDF/A forbids.
/// </summary>
internal static class AppearanceBuilder
{
    /// <summary>The width of the area that holds the arrow of a dropdown.</summary>
    internal const double ArrowWidth = 14;

    /// <summary>The width of a field's border.</summary>
    internal const double BorderWidth = 0.75;

    internal static readonly ContentColor BorderColor = ContentColor.Rgb(0.5412, 0.5804, 0.651);

    private static readonly ContentColor Fill = ContentColor.Rgb(1, 1, 1);
    private static readonly ContentColor ReadOnlyFill = ContentColor.Rgb(0.9529, 0.9569, 0.9647);
    private static readonly ContentColor Mark = ContentColor.Rgb(0.0627, 0.1608, 0.2902);

    /// <summary>The background of a field.</summary>
    internal static ContentColor Background(FormWidget widget) => widget.ReadOnly ? ReadOnlyFill : Fill;

    internal static WidgetAppearance Build(FormWidget widget, DocumentBuilder document)
    {
        if (widget is CheckBoxWidget)
        {
            var on = Frame(widget);
            CheckMark(on, widget.Width, widget.Height);
            return new WidgetAppearance(on, Frame(widget));
        }

        var content = Frame(widget);
        var field = (VariableTextWidget)widget;

        // The font is needed for /DA even while there is no text.
        document.Font(field.Font);
        content.BeginVariableText();
        content.SaveState();
        content.ClipRectangle(
            BorderWidth, BorderWidth, Math.Max(0, widget.Width - (2 * BorderWidth)), Math.Max(0, widget.Height - (2 * BorderWidth)));
        foreach (var text in field.Text)
        {
            var (_, name, font) = document.Font(text.Run.Font);
            content.SetFillColor(text.Color);
            content.ShowGlyphRun(text.Run, font, name, text.FontSize, text.X, text.Y);
        }

        content.RestoreState();
        content.EndMarkedContent();

        if (widget is ChoiceWidget)
        {
            Arrow(content, widget.Width, widget.Height);
        }

        return new WidgetAppearance(content, Off: null);
    }

    /// <summary>Returns the form XObject of one appearance state.</summary>
    internal static CosStream ToXObject(ContentStreamBuilder content, FormWidget widget, CosDictionary fonts)
    {
        var resources = new CosDictionary();
        if (fonts.Count > 0)
        {
            resources["Font"] = fonts;
        }

        var stream = content.ToStream();
        stream.Dictionary["Type"] = new CosName("XObject");
        stream.Dictionary["Subtype"] = new CosName("Form");
        stream.Dictionary["BBox"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosReal(widget.Width), new CosReal(widget.Height) };
        stream.Dictionary["Resources"] = resources;
        return stream;
    }

    // Background and border.
    private static ContentStreamBuilder Frame(FormWidget widget)
    {
        var content = new ContentStreamBuilder();
        var (width, height) = (widget.Width, widget.Height);
        if (width > BorderWidth && height > BorderWidth)
        {
            content.SetFillColor(Background(widget));
            content.DrawRectangle(0, 0, width, height, PathPaint.Fill);
            content.SetStrokeColor(BorderColor);
            content.SetLineWidth(BorderWidth);
            content.DrawRectangle(BorderWidth / 2, BorderWidth / 2, width - BorderWidth, height - BorderWidth, PathPaint.Stroke);
        }

        return content;
    }

    private static void CheckMark(ContentStreamBuilder content, double width, double height)
    {
        content.SetStrokeColor(Mark);
        content.SetLineWidth(Math.Min(width, height) * 0.13);
        content.SetLineCap(LineCapStyle.Round);
        content.DrawLine(width * 0.22, height * 0.52, width * 0.42, height * 0.3);
        content.DrawLine(width * 0.42, height * 0.3, width * 0.78, height * 0.72);
    }

    private static void Arrow(ContentStreamBuilder content, double width, double height)
    {
        var (centre, middle) = (width - (ArrowWidth / 2), height / 2);
        if (centre < 3)
        {
            return;
        }

        content.SetStrokeColor(BorderColor);
        content.SetLineWidth(1.25);
        content.SetLineCap(LineCapStyle.Round);
        content.DrawLine(centre - 3, middle + 1.5, centre, middle - 1.5);
        content.DrawLine(centre, middle - 1.5, centre + 3, middle + 1.5);
    }
}
