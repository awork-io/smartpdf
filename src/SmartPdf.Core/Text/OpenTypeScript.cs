namespace SmartPdf.Core.Text;

/// <summary>Chooses the OpenType script tag of a run.</summary>
internal static class OpenTypeScript
{
    /// <summary>
    /// Gets the tag for an ISO 15924 code. Without a code, the first Latin, Greek or Cyrillic letter decides.
    /// </summary>
    internal static string TagFor(string? script, string text) => script switch
    {
        null => Detect(text),
        "Hira" or "Kana" => "kana",
        "Laoo" => "lao ",
        "Nkoo" => "nko ",
        "Vaii" => "vai ",
        "Yiii" => "yi  ",
        _ => script.ToLowerInvariant(),
    };

    private static string Detect(string text)
    {
        foreach (var character in text)
        {
            switch ((int)character)
            {
                case (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or 0xAA or 0xBA
                    or (>= 0xC0 and <= 0x24F and not 0xD7 and not 0xF7)
                    or (>= 0x1E00 and <= 0x1EFF) or (>= 0x2C60 and <= 0x2C7F) or (>= 0xA720 and <= 0xA7FF):
                    return "latn";
                case (>= 0x370 and <= 0x3FF and not 0x37E and not 0x387) or (>= 0x1F00 and <= 0x1FFF):
                    return "grek";
                case >= 0x400 and <= 0x52F:
                    return "cyrl";
            }
        }

        return "DFLT";
    }
}
