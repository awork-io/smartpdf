using System.Diagnostics.CodeAnalysis;
using System.Text;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Barcodes;

/// <summary>Encodes text as an ISO/IEC 18004 QR code.</summary>
/// <remarks>
/// The text becomes one segment in numeric, alphanumeric or byte mode, whichever is the densest that holds all of it.
/// Byte mode writes UTF-8 without an ECI header.
/// </remarks>
public static class QrCode
{
    // The most digits that any QR code holds. Longer text is refused before it is looked at.
    private const int MostCharacters = 7089;

    private const string AlphanumericCharacters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    private const int NumericMode = 1;
    private const int AlphanumericMode = 2;
    private const int ByteMode = 4;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Encodes text in the smallest version that holds it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="level">The error correction level.</param>
    /// <returns>The modules of the symbol.</returns>
    /// <exception cref="ArgumentException">The text is empty, too long or not valid Unicode.</exception>
    public static QrMatrix Encode(string text, QrErrorCorrection level = QrErrorCorrection.M) =>
        TryEncode(text, level, out var matrix, out var error) ? matrix : throw new ArgumentException(error.Message, nameof(text));

    /// <summary>Encodes text in the smallest version that holds it, and reports text that cannot be encoded.</summary>
    /// <param name="text">The text.</param>
    /// <param name="level">The error correction level.</param>
    /// <param name="matrix">The modules of the symbol, when the result is <see langword="true"/>.</param>
    /// <param name="error">Why the text cannot be encoded, when the result is <see langword="false"/>.</param>
    /// <returns>Whether the text was encoded.</returns>
    public static bool TryEncode(
        string text,
        QrErrorCorrection level,
        [NotNullWhen(true)] out QrMatrix? matrix,
        [NotNullWhen(false)] out Diagnostic? error)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (level is < QrErrorCorrection.L or > QrErrorCorrection.H)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Use L, M, Q or H.");
        }

        matrix = null;
        if (text.Length == 0)
        {
            error = Problem("The text is empty.", "Pass the text that a scanner should read.");
            return false;
        }

        var tooLong = Problem(
            $"The text is too long for a QR code with error correction level {level}.",
            "Shorten the text or use a lower error correction level.");
        if (text.Length > MostCharacters)
        {
            error = tooLong;
            return false;
        }

        var mode = !text.AsSpan().ContainsAnyExceptInRange('0', '9') ? NumericMode
            : text.All(static c => AlphanumericCharacters.Contains(c, StringComparison.Ordinal)) ? AlphanumericMode
            : ByteMode;

        byte[] bytes = [];
        if (mode == ByteMode)
        {
            try
            {
                bytes = Utf8.GetBytes(text);
            }
            catch (EncoderFallbackException)
            {
                error = Problem("The text holds half of a surrogate pair and is not valid Unicode.", "Pass complete characters.");
                return false;
            }
        }

        var count = mode == ByteMode ? bytes.Length : text.Length;
        var dataBits = mode switch
        {
            NumericMode => (count / 3 * 10) + (count % 3 == 0 ? 0 : (count % 3 * 3) + 1),
            AlphanumericMode => (count / 2 * 11) + (count % 2 * 6),
            _ => count * 8,
        };

        for (var version = 1; version <= 40; version++)
        {
            var countBits = CountBits(mode, version);
            var capacity = QrBlocks.DataCodewords(version, level);
            if (4 + countBits + dataBits > capacity * 8 || count >= 1 << countBits)
            {
                continue;
            }

            var bits = new QrBitStream(capacity);
            bits.Append(mode, 4);
            bits.Append(count, countBits);
            AppendData(bits, mode, text, bytes);
            matrix = QrSymbolBuilder.Build(version, level, QrBlocks.AddErrorCorrection(bits.Finish(), version, level));
            error = null;
            return true;
        }

        error = tooLong;
        return false;
    }

    private static int CountBits(int mode, int version)
    {
        var (small, medium, large) = mode switch
        {
            NumericMode => (10, 12, 14),
            AlphanumericMode => (9, 11, 13),
            _ => (8, 16, 16),
        };
        return version <= 9 ? small : version <= 26 ? medium : large;
    }

    private static void AppendData(QrBitStream bits, int mode, string text, byte[] bytes)
    {
        if (mode == NumericMode)
        {
            // Three digits in 10 bits; the last one or two in 4 or 7.
            for (var i = 0; i < text.Length; i += 3)
            {
                var length = Math.Min(3, text.Length - i);
                var value = 0;
                foreach (var digit in text.AsSpan(i, length))
                {
                    value = (value * 10) + (digit - '0');
                }

                bits.Append(value, (length * 3) + 1);
            }
        }
        else if (mode == AlphanumericMode)
        {
            // Two characters in 11 bits; a last single one in 6.
            for (var i = 0; i + 1 < text.Length; i += 2)
            {
                bits.Append((AlphanumericCharacters.IndexOf(text[i]) * 45) + AlphanumericCharacters.IndexOf(text[i + 1]), 11);
            }

            if (text.Length % 2 == 1)
            {
                bits.Append(AlphanumericCharacters.IndexOf(text[^1]), 6);
            }
        }
        else
        {
            foreach (var value in bytes)
            {
                bits.Append(value, 8);
            }
        }
    }

    private static Diagnostic Problem(string message, string fixHint) =>
        BarcodeDiagnostics.Error("SPDF-BAR-001", string.Empty, message, fixHint, "BAR-001/R1");
}
