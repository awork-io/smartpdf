using System.Diagnostics.CodeAnalysis;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Barcodes;

/// <summary>Encodes an article number as an EAN-13 barcode (ISO/IEC 15420).</summary>
public static class Ean13
{
    private const string EdgeGuard = "101";
    private const string CentreGuard = "01010";

    // The L codes of the digits. R is the complement of L, and G is R read backwards.
    private static readonly string[] LeftCodes =
    [
        "0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011",
    ];

    // Which of L and G the six left digits use; this is how the first digit is encoded.
    private static readonly string[] Parities =
    [
        "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL",
    ];

    /// <summary>Encodes an article number.</summary>
    /// <param name="digits">12 digits, or 13 whose last is the check digit.</param>
    /// <returns>The barcode, with all 13 digits as its data.</returns>
    /// <exception cref="ArgumentException">The text is not 12 or 13 digits, or the check digit is wrong.</exception>
    public static LinearBarcode Encode(string digits) =>
        TryEncode(digits, out var barcode, out var error) ? barcode : throw new ArgumentException(error.Message, nameof(digits));

    /// <summary>Encodes an article number, and reports one that is not valid.</summary>
    /// <param name="digits">12 digits, or 13 whose last is the check digit.</param>
    /// <param name="barcode">The barcode, when the result is <see langword="true"/>.</param>
    /// <param name="error">Why the number is not valid, when the result is <see langword="false"/>.</param>
    /// <returns>Whether the number was encoded.</returns>
    public static bool TryEncode(string digits, [NotNullWhen(true)] out LinearBarcode? barcode, [NotNullWhen(false)] out Diagnostic? error)
    {
        ArgumentNullException.ThrowIfNull(digits);
        barcode = null;
        if (digits.Length is not (12 or 13) || digits.AsSpan().ContainsAnyExceptInRange('0', '9'))
        {
            error = Problem("An EAN-13 number has 12 digits, or 13 with the check digit.", "Pass digits only.");
            return false;
        }

        var check = CheckDigit(digits.AsSpan(0, 12));
        if (digits.Length == 13 && digits[12] != check)
        {
            error = Problem($"The check digit of '{digits}' should be {check}.", "Correct the number, or pass the first 12 digits.");
            return false;
        }

        var number = string.Concat(digits.AsSpan(0, 12), [check]);
        var parity = Parities[number[0] - '0'];

        var pattern = EdgeGuard
            + string.Concat(Enumerable.Range(0, 6).Select(i =>
                parity[i] == 'L' ? LeftCodes[number[i + 1] - '0'] : new string([.. Right(number[i + 1]).Reverse()])))
            + CentreGuard
            + string.Concat(number.Skip(7).Select(Right))
            + EdgeGuard;

        var modules = pattern.Select(static module => module == '1').ToArray();
        var guards = new bool[modules.Length];
        guards.AsSpan(0, EdgeGuard.Length).Fill(true);
        guards.AsSpan((modules.Length - CentreGuard.Length) / 2, CentreGuard.Length).Fill(true);
        guards.AsSpan(modules.Length - EdgeGuard.Length).Fill(true);

        // The quiet zones of GS1 are wider on the left, where the first digit is printed.
        barcode = new LinearBarcode(number, modules, leftQuietZone: 11, rightQuietZone: 7, guards);
        error = null;
        return true;
    }

    private static string Right(char digit) =>
        new([.. LeftCodes[digit - '0'].Select(static module => module == '1' ? '0' : '1')]);

    // Weights 1 and 3 in turn; the check digit fills the sum up to a multiple of 10.
    private static char CheckDigit(ReadOnlySpan<char> digits)
    {
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            sum += (digits[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        return (char)('0' + ((10 - (sum % 10)) % 10));
    }

    private static Diagnostic Problem(string message, string fixHint) =>
        BarcodeDiagnostics.Error("SPDF-BAR-004", string.Empty, message, fixHint, "BAR-001/R3");
}
