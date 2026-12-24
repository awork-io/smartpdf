using System.Text;

namespace SmartPdf.Core.Json;

/// <summary>Converts the paths of <see cref="System.Text.Json.JsonException"/> to JSON Pointers (RFC 6901).</summary>
internal static class JsonPointer
{
    internal static string FromExceptionPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        // The form is $.name[0]['name.with.dots'].
        var pointer = new StringBuilder();
        var i = 1;
        while (i < path.Length)
        {
            int start;
            int end;
            if (path.AsSpan(i).StartsWith("['", StringComparison.Ordinal))
            {
                start = i + 2;
                end = path.IndexOf("']", start, StringComparison.Ordinal);
                i = end + 2;
            }
            else if (path[i] == '[')
            {
                start = i + 1;
                end = path.IndexOf(']', start);
                i = end + 1;
            }
            else
            {
                start = i + 1;
                end = path.AsSpan(start).IndexOfAny('.', '[');
                end = end < 0 ? path.Length : start + end;
                i = end;
            }

            if (end < 0)
            {
                break;
            }

            pointer.Append('/').Append(Escape(path[start..end]));
        }

        return pointer.ToString();
    }

    internal static string ReplaceLast(string pointer, string segment) =>
        pointer[..(pointer.LastIndexOf('/') + 1)] + Escape(segment);

    internal static string Escape(string segment) =>
        segment.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
}
