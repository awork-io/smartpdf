using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace SmartPdf.Core.Model;

/// <summary>
/// An sRGB color with alpha. A color is opaque unless <see cref="A"/> is set; the default value is opaque black.
/// </summary>
public readonly record struct Color
{
    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789ABCDEFabcdef");

    // Stored inverted so that default(Color) and an initializer without A are opaque.
    private readonly byte _transparency;

    /// <summary>Red component.</summary>
    public byte R { get; init; }

    /// <summary>Green component.</summary>
    public byte G { get; init; }

    /// <summary>Blue component.</summary>
    public byte B { get; init; }

    /// <summary>Alpha component: 255 is opaque, 0 is invisible.</summary>
    public byte A
    {
        get => (byte)(byte.MaxValue - _transparency);
        init => _transparency = (byte)(byte.MaxValue - value);
    }

    /// <summary>Gets opaque black.</summary>
    public static Color Black => default;

    /// <summary>Gets opaque white.</summary>
    public static Color White => Rgb(255, 255, 255);

    /// <summary>
    /// Creates an opaque color.
    /// </summary>
    /// <param name="r">Red.</param>
    /// <param name="g">Green.</param>
    /// <param name="b">Blue.</param>
    public static Color Rgb(byte r, byte g, byte b) => new() { R = r, G = g, B = b };

    /// <summary>
    /// Creates a color with alpha.
    /// </summary>
    /// <param name="r">Red.</param>
    /// <param name="g">Green.</param>
    /// <param name="b">Blue.</param>
    /// <param name="a">Alpha.</param>
    public static Color Rgba(byte r, byte g, byte b, byte a) => new() { R = r, G = g, B = b, A = a };

    /// <summary>
    /// Parses <c>"#RRGGBB"</c> or <c>"#RRGGBBAA"</c>.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <returns>The parsed color.</returns>
    /// <exception cref="FormatException">The text is not a hex color.</exception>
    public static Color Parse(string text) =>
        TryParse(text, out var color)
            ? color
            : throw new FormatException($"'{text}' is not a color. Use \"#RRGGBB\" or \"#RRGGBBAA\".");

    /// <summary>
    /// Tries to parse <c>"#RRGGBB"</c> or <c>"#RRGGBBAA"</c>.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="color">The parsed color.</param>
    /// <returns><see langword="true"/> if the text is a hex color.</returns>
    public static bool TryParse([NotNullWhen(true)] string? text, out Color color)
    {
        color = default;
        if (text is not { Length: 7 or 9 } || text[0] != '#' || text.AsSpan(1).ContainsAnyExcept(HexDigits))
        {
            return false;
        }

        var value = uint.Parse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (text.Length == 7)
        {
            value = (value << 8) | byte.MaxValue;
        }

        color = Rgba((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    /// <summary>
    /// Returns <c>"#RRGGBB"</c>, or <c>"#RRGGBBAA"</c> if the color is not opaque.
    /// </summary>
    public override string ToString() =>
        A == byte.MaxValue ? $"#{R:X2}{G:X2}{B:X2}" : $"#{R:X2}{G:X2}{B:X2}{A:X2}";
}
