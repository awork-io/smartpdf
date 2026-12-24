using System.Globalization;
using System.Text;

namespace SmartPdf.Core.Layout;

/// <summary>
/// Accepts only targets that are safe to open: a document from untrusted data must not carry scripts or local files.
/// </summary>
internal static class LinkUri
{
    internal static bool TryEncode(string? value, out string encoded)
    {
        encoded = string.Empty;
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https" or "mailto" or "tel"))
        {
            return false;
        }

        // PDF wants a 7-bit string. The text is otherwise kept as written.
        var result = new StringBuilder(trimmed.Length);
        foreach (var b in Encoding.UTF8.GetBytes(trimmed))
        {
            if (b is > (byte)' ' and < 0x7F)
            {
                result.Append((char)b);
            }
            else
            {
                result.Append(CultureInfo.InvariantCulture, $"%{b:X2}");
            }
        }

        encoded = result.ToString();
        return true;
    }
}
