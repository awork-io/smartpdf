namespace SmartPdf.Core.Text;

/// <summary>Chooses the OpenType script tag of a run.</summary>
internal static class OpenTypeScript
{
    /// <summary>
    /// Gets the tag for an ISO 15924 code. Without a code, the first Latin, Greek, Cyrillic, Hebrew, Arabic
    /// or Syriac character decides.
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

                // Punctuation that several scripts share, such as the Arabic comma, does not decide.
                case (>= 0x591 and <= 0x5FF) or (>= 0xFB1D and <= 0xFB4F):
                    return "hebr";
                case (>= 0x620 and <= 0x63F) or (>= 0x641 and <= 0x64A) or (>= 0x660 and <= 0x669)
                    or (>= 0x66E and <= 0x6D3) or (>= 0x6E5 and <= 0x6FF) or (>= 0x750 and <= 0x77F)
                    or (>= 0x870 and <= 0x8FF) or (>= 0xFB50 and <= 0xFD3D) or (>= 0xFD50 and <= 0xFDFF)
                    or (>= 0xFE70 and <= 0xFEFC):
                    return "arab";
                case >= 0x710 and <= 0x74F:
                    return "syrc";
            }
        }

        return "DFLT";
    }
}
