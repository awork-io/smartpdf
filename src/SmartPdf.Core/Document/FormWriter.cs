using System.Globalization;
using System.Text;
using SmartPdf.Core.Content;
using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// Writes form fields: one dictionary that is both field and widget annotation, with its appearance
/// (ISO 32000-1 §12.5.6.19 and §12.7).
/// </summary>
internal static class FormWriter
{
    private const int ReadOnlyFlag = 1;
    private const int RequiredFlag = 1 << 1;
    private const int MultilineFlag = 1 << 12;
    private const int ComboFlag = 1 << 17;

    // What a reader can type into a field of a Latin script form, besides the text the field already shows.
    private static readonly (int First, int Last)[] Typable =
    [
        (0x20, 0x7E), (0xA0, 0x17F), (0x2013, 0x2014), (0x2018, 0x201A), (0x201C, 0x201E), (0x2022, 0x2022),
        (0x2026, 0x2026), (0x20AC, 0x20AC), (0x2122, 0x2122),
    ];

    /// <summary>
    /// Adds the glyphs a reader may need to the font subset. Call after all pages are painted, so that the text of the
    /// pages decides what a shared glyph stands for.
    /// </summary>
    internal static void AddFillableGlyphs(VariableTextWidget widget, EmbeddedFont font)
    {
        if (widget.ReadOnly)
        {
            return;
        }

        var runes = widget is ChoiceWidget choice
            ? choice.Options.SelectMany(static option => (option ?? string.Empty).EnumerateRunes())
            : Typable.SelectMany(static range => Enumerable.Range(range.First, range.Last - range.First + 1)).Select(static c => new Rune(c));
        foreach (var rune in runes)
        {
            var glyph = widget.Font.GetGlyphId(rune.Value);
            if (glyph != 0 && rune.Value is not (0xFEFF or 0xFFFE) && !Rune.IsControl(rune))
            {
                font.TryMap(glyph, rune.ToString());
            }
        }
    }

    /// <summary>Writes one field.</summary>
    /// <param name="writer">The file writer.</param>
    /// <param name="widget">The field.</param>
    /// <param name="reference">The reference of the field.</param>
    /// <param name="page">The page that holds the widget.</param>
    /// <param name="fonts">The font dictionary of its appearance; empty for a check box.</param>
    /// <param name="fontName">The resource name of the field's font, if it has one.</param>
    /// <param name="structParent">The key of the widget in the parent tree.</param>
    internal static void Write(
        CosWriter writer,
        FormWidget widget,
        CosIndirectReference reference,
        CosIndirectReference page,
        CosDictionary fonts,
        CosName? fontName,
        int? structParent)
    {
        var appearance = widget.Appearance ?? throw new InvalidOperationException("The widget is on no page.");
        var dictionary = new CosDictionary
        {
            ["Type"] = new CosName("Annot"),
            ["Subtype"] = new CosName("Widget"),
            ["Rect"] = new CosArray
            {
                new CosReal(widget.X), new CosReal(widget.Y), new CosReal(widget.X + widget.Width), new CosReal(widget.Y + widget.Height),
            },

            // PDF/A requires the Print flag.
            ["F"] = new CosInteger(4),
            ["P"] = page,
            ["FT"] = new CosName(widget switch { CheckBoxWidget => "Btn", ChoiceWidget => "Ch", _ => "Tx" }),
            ["T"] = CosString.FromText(widget.Name),
        };
        if (!string.IsNullOrWhiteSpace(widget.Tooltip))
        {
            dictionary["TU"] = CosString.FromText(widget.Tooltip);

            // PDF/UA-2 asks for this when no Lbl element is in the Form element.
            dictionary["Contents"] = CosString.FromText(widget.Tooltip);
        }

        var flags = (widget.ReadOnly ? ReadOnlyFlag : 0) | (widget.Required ? RequiredFlag : 0) | widget switch
        {
            TextWidget { Multiline: true } => MultilineFlag,
            ChoiceWidget => ComboFlag,
            _ => 0,
        };
        if (flags != 0)
        {
            dictionary["Ff"] = new CosInteger(flags);
        }

        // Viewers that redraw a changed field keep its look.
        dictionary["MK"] = new CosDictionary
        {
            ["BC"] = Components(AppearanceBuilder.BorderColor),
            ["BG"] = Components(AppearanceBuilder.Background(widget)),
        };
        dictionary["BS"] = new CosDictionary { ["W"] = new CosReal(AppearanceBuilder.BorderWidth), ["S"] = new CosName("S") };

        if (widget is VariableTextWidget field && fontName is not null)
        {
            WriteText(dictionary, field, fontName);
            dictionary["AP"] = new CosDictionary
            {
                ["N"] = writer.WriteObject(AppearanceBuilder.ToXObject(appearance.Normal, widget, fonts)),
            };
        }
        else
        {
            var state = new CosName(((CheckBoxWidget)widget).Checked ? "Yes" : "Off");
            dictionary["V"] = state;
            dictionary["DV"] = state;
            dictionary["AS"] = state;
            dictionary["AP"] = new CosDictionary
            {
                ["N"] = new CosDictionary
                {
                    ["Yes"] = writer.WriteObject(AppearanceBuilder.ToXObject(appearance.Normal, widget, fonts)),
                    ["Off"] = writer.WriteObject(AppearanceBuilder.ToXObject(appearance.Off!, widget, fonts)),
                },
            };
        }

        if (structParent is { } key)
        {
            dictionary["StructParent"] = new CosInteger(key);
        }

        writer.WriteObject(reference, dictionary);
    }

    private static void WriteText(CosDictionary dictionary, VariableTextWidget field, CosName fontName)
    {
        string? value;
        if (field is ChoiceWidget choice)
        {
            dictionary["Opt"] = new CosArray(choice.Options.Select(static option => CosString.FromText(option ?? string.Empty)));
            value = choice.Selected;
        }
        else
        {
            var text = (TextWidget)field;
            value = text.Value;
            if (text.MaxLength is > 0)
            {
                dictionary["MaxLen"] = new CosInteger(text.MaxLength.Value);
            }
        }

        if (!string.IsNullOrEmpty(value))
        {
            dictionary["V"] = CosString.FromText(value);
            dictionary["DV"] = CosString.FromText(value);
        }

        var color = field.Color;
        var appearance = string.Create(
            CultureInfo.InvariantCulture,
            $"/{fontName} {field.FontSize:0.####} Tf {color.First:0.####} {color.Second:0.####} {color.Third:0.####} rg");
        dictionary["DA"] = new CosString(Encoding.ASCII.GetBytes(appearance));
        if (field.Quadding != 0)
        {
            dictionary["Q"] = new CosInteger(field.Quadding);
        }
    }

    private static CosArray Components(ContentColor color) => new() { new CosReal(color.First), new CosReal(color.Second), new CosReal(color.Third) };
}
