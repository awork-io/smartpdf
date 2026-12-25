using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>Reads PDF text strings and dates (ISO 32000-1 §7.9.2 and §7.9.4).</summary>
internal static partial class PdfTextString
{
    // PDFDocEncoding differs from Latin-1 from 0x80 to 0xA0 (ISO 32000-1 Annex D).
    private const string Upper =
        "\u2022\u2020\u2021\u2026\u2014\u2013\u0192\u2044\u2039\u203A\u2212\u2030\u201E\u201C\u201D\u2018"
        + "\u2019\u201A\u2122\uFB01\uFB02\u0141\u0152\u0160\u0178\u017D\u0131\u0142\u0153\u0161\u017E\uFFFD\u20AC";

    internal static string Decode(CosString text)
    {
        var bytes = text.Bytes.Span;
        if (bytes is [0xFE, 0xFF, ..])
        {
            return Encoding.BigEndianUnicode.GetString(bytes[2..]);
        }

        if (bytes is [0xEF, 0xBB, 0xBF, ..])
        {
            return Encoding.UTF8.GetString(bytes[3..]);
        }

        return string.Create(bytes.Length, text, static (characters, source) =>
        {
            var input = source.Bytes.Span;
            for (var i = 0; i < characters.Length; i++)
            {
                characters[i] = input[i] is >= 0x80 and <= 0xA0 ? Upper[input[i] - 0x80] : (char)input[i];
            }
        });
    }

    /// <summary>A date such as <c>D:20261201093000+01'00'</c>, or <c>null</c> if it is none. Without a zone it is UTC.</summary>
    internal static DateTimeOffset? Date(CosString text)
    {
        var match = DatePattern().Match(Decode(text));
        if (!match.Success)
        {
            return null;
        }

        int Part(int group, int fallback) =>
            match.Groups[group].Success ? int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture) : fallback;

        var offset = new TimeSpan(Part(8, 0), Part(9, 0), 0);
        try
        {
            return new DateTimeOffset(
                Part(1, 1), Part(2, 1), Part(3, 1), Part(4, 0), Part(5, 0), Part(6, 0),
                match.Groups[7].Value == "-" ? -offset : offset);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"^(?:D:)?(\d{4})(\d{2})?(\d{2})?(\d{2})?(\d{2})?(\d{2})?(?:([+\-Z])(?:(\d{2})'?(?:(\d{2})'?)?)?)?")]
    private static partial Regex DatePattern();
}
