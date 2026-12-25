using System.Diagnostics.CodeAnalysis;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Barcodes;

/// <summary>
/// Encodes printable ASCII as a Code 128 barcode (ISO/IEC 15417). Code set B holds the characters; code set C holds
/// two digits per symbol and is used where that makes the barcode shorter.
/// </summary>
public static class Code128
{
    // A longer barcode is too wide for any page and scanner.
    private const int MostCharacters = 128;

    private const int QuietZone = 10;
    private const int SwitchToC = 99;
    private const int SwitchToB = 100;
    private const int StartB = 104;
    private const int StartC = 105;
    private const int Stop = 106;

    // The widths of bars and spaces in turn, by symbol value.
    private static readonly string[] Patterns =
    (
        "212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 "
        + "123122 123221 223211 221132 221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 "
        + "232121 111323 131123 131321 112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 "
        + "313121 211331 231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 "
        + "111422 121124 121421 141122 141221 112214 112412 122114 122411 142112 142211 241211 221114 413111 241112 134111 "
        + "111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 "
        + "114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 2331112"
    ).Split(' ');

    /// <summary>Encodes text.</summary>
    /// <param name="data">1 to 128 printable ASCII characters, from space to <c>~</c>.</param>
    /// <returns>The barcode.</returns>
    /// <exception cref="ArgumentException">The data is empty, too long or has other characters.</exception>
    public static LinearBarcode Encode(string data) =>
        TryEncode(data, out var barcode, out var error) ? barcode : throw new ArgumentException(error.Message, nameof(data));

    /// <summary>Encodes text, and reports text that cannot be encoded.</summary>
    /// <param name="data">1 to 128 printable ASCII characters, from space to <c>~</c>.</param>
    /// <param name="barcode">The barcode, when the result is <see langword="true"/>.</param>
    /// <param name="error">Why the data cannot be encoded, when the result is <see langword="false"/>.</param>
    /// <returns>Whether the data was encoded.</returns>
    public static bool TryEncode(string data, [NotNullWhen(true)] out LinearBarcode? barcode, [NotNullWhen(false)] out Diagnostic? error)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length is 0 or > MostCharacters || data.AsSpan().ContainsAnyExceptInRange(' ', '~'))
        {
            barcode = null;
            error = BarcodeDiagnostics.Error(
                "SPDF-BAR-003",
                string.Empty,
                $"A Code 128 barcode holds 1 to {MostCharacters} printable ASCII characters.",
                "Remove other characters or use a QR code.",
                "BAR-001/R3");
            return false;
        }

        var symbols = Symbols(data);
        var check = symbols[0];
        for (var i = 1; i < symbols.Count; i++)
        {
            check = (check + (symbols[i] * i)) % 103;
        }

        symbols.Add(check);
        symbols.Add(Stop);
        barcode = new LinearBarcode(data, Modules(symbols), QuietZone, QuietZone);
        error = null;
        return true;
    }

    // The start symbol and the data symbols of the shortest encoding.
    private static List<int> Symbols(string data)
    {
        bool Pair(int i) => i + 1 < data.Length && char.IsAsciiDigit(data[i]) && char.IsAsciiDigit(data[i + 1]);

        // The fewest symbols from each position on, while in code set B and in code set C, worked out from the end.
        // A switch is one symbol and is followed by data in the new set.
        const int Impossible = int.MaxValue / 2;
        var inB = new int[data.Length + 2];
        var inC = new int[data.Length + 2];
        var switchInB = new bool[data.Length];
        var switchInC = new bool[data.Length];
        for (var i = data.Length - 1; i >= 0; i--)
        {
            var stayB = 1 + inB[i + 1];
            var stayC = Pair(i) ? 1 + inC[i + 2] : Impossible;
            var toC = Pair(i) ? 2 + inC[i + 2] : Impossible;
            var toB = 2 + inB[i + 1];
            switchInB[i] = toC < stayB;
            switchInC[i] = toB < stayC;
            inB[i] = Math.Min(stayB, toC);
            inC[i] = Math.Min(stayC, toB);
        }

        var setC = Pair(0) && 1 + inC[2] < inB[0];
        var symbols = new List<int> { setC ? StartC : StartB };
        for (var i = 0; i < data.Length;)
        {
            if (setC ? switchInC[i] : switchInB[i])
            {
                setC = !setC;
                symbols.Add(setC ? SwitchToC : SwitchToB);
            }

            if (setC)
            {
                symbols.Add(((data[i] - '0') * 10) + (data[i + 1] - '0'));
                i += 2;
            }
            else
            {
                symbols.Add(data[i] - ' ');
                i++;
            }
        }

        return symbols;
    }

    private static bool[] Modules(List<int> symbols)
    {
        var modules = new List<bool>();
        foreach (var symbol in symbols)
        {
            var bar = true;
            foreach (var width in Patterns[symbol])
            {
                modules.AddRange(Enumerable.Repeat(bar, width - '0'));
                bar = !bar;
            }
        }

        return [.. modules];
    }
}
