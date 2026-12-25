using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using SmartPdf.Core.Diagnostics;
using SmartPdf.Core.Model;

namespace SmartPdf.Barcodes;

/// <summary>
/// The QR code of a SEPA credit transfer, known as GiroCode or EPC QR code: EPC069-12, version 002, in UTF-8. Banking
/// apps read it and fill in the transfer.
/// </summary>
public static class EpcQrCode
{
    // EPC069-12 limits the payload, which keeps the symbol at version 13 or below.
    private const int MostBytes = 331;

    private const decimal MostAmount = 999_999_999.99m;

    /// <summary>Returns the text of the QR code.</summary>
    /// <param name="payment">The transfer.</param>
    /// <returns>The lines of the payload, separated by line feeds.</returns>
    /// <exception cref="ArgumentException">A field is missing or invalid.</exception>
    public static string CreatePayload(EpcPayment payment) =>
        TryCreatePayload(payment, out var payload, out var errors)
            ? payload
            : throw new ArgumentException(string.Join(' ', errors.Select(static error => error.Message)), nameof(payment));

    /// <summary>Returns the text of the QR code, and reports every field that is missing or invalid.</summary>
    /// <param name="payment">The transfer.</param>
    /// <param name="payload">The lines of the payload, when the result is <see langword="true"/>.</param>
    /// <param name="errors">What is wrong, with the field as the path; empty when the result is <see langword="true"/>.</param>
    /// <returns>Whether the transfer is valid.</returns>
    public static bool TryCreatePayload(EpcPayment payment, [NotNullWhen(true)] out string? payload, out NodeList<Diagnostic> errors)
    {
        ArgumentNullException.ThrowIfNull(payment);
        var problems = new List<Diagnostic>();
        void Report(string path, string message, string fixHint) =>
            problems.Add(BarcodeDiagnostics.Error("SPDF-BAR-002", path, message, fixHint, "BAR-001/R2"));

        // A field is one line of the payload.
        void CheckText(string path, string? value, int most)
        {
            if (value is not null && (value.Length > most || !IsOneLine(value)))
            {
                Report(path, $"The field {path[1..]} holds up to {most} characters on one line.", "Shorten it and remove line breaks.");
            }
        }

        if (string.IsNullOrWhiteSpace(payment.BeneficiaryName))
        {
            Report("/beneficiaryName", "The name of the beneficiary is missing.", "Set who is paid.");
        }

        CheckText("/beneficiaryName", payment.BeneficiaryName, 70);

        var iban = payment.Iban?.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant() ?? string.Empty;
        if (!IsIban(iban))
        {
            Report("/iban", "The IBAN is not valid: its form or its check digits are wrong.", "Copy the IBAN from the account.");
        }

        var bic = payment.Bic?.Trim().ToUpperInvariant() ?? string.Empty;
        if (bic.Length > 0 && !IsBic(bic))
        {
            Report("/bic", "A BIC has 8 or 11 characters, such as COBADEFFXXX.", "Correct the BIC or leave it out.");
        }

        if (payment.Amount is { } amount && (amount < 0.01m || amount > MostAmount || decimal.Round(amount, 2) != amount))
        {
            Report("/amount", "The amount is from 0.01 to 999999999.99 euros, in whole cents.", "Round to cents or leave it out.");
        }

        var purpose = payment.Purpose ?? string.Empty;
        if (purpose.Length > 4 || !purpose.All(char.IsAsciiLetterOrDigit))
        {
            Report("/purpose", "A purpose code is up to 4 letters or digits.", "Use an ISO 20022 code such as GDDS.");
        }

        CheckText("/reference", payment.Reference, 35);
        CheckText("/text", payment.Text, 140);
        CheckText("/information", payment.Information, 70);
        if (!string.IsNullOrEmpty(payment.Reference) && !string.IsNullOrEmpty(payment.Text))
        {
            Report("/text", "A transfer has a reference or a text, not both.", "Leave one of them out.");
        }

        string[] lines =
        [
            "BCD", "002", "1", "SCT", bic, payment.BeneficiaryName ?? string.Empty, iban,
            payment.Amount is { } euros ? "EUR" + euros.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty,
            purpose, payment.Reference ?? string.Empty, payment.Text ?? string.Empty, payment.Information ?? string.Empty,
        ];

        // Empty lines at the end are left out.
        var text = string.Join('\n', lines).TrimEnd('\n');
        if (problems.Count == 0 && Encoding.UTF8.GetByteCount(text) > MostBytes)
        {
            Report(string.Empty, $"The payload is over {MostBytes} bytes.", "Shorten the name, the text or the information.");
        }

        errors = [.. problems];
        payload = problems.Count == 0 ? text : null;
        return payload is not null;
    }

    /// <summary>Returns the QR code of a transfer, with error correction level M as EPC069-12 requires.</summary>
    /// <param name="payment">The transfer.</param>
    /// <returns>The modules of the symbol.</returns>
    /// <exception cref="ArgumentException">A field is missing or invalid.</exception>
    public static QrMatrix Encode(EpcPayment payment) => QrCode.Encode(CreatePayload(payment), QrErrorCorrection.M);

    /// <summary>Returns the QR code of a transfer, and reports every field that is missing or invalid.</summary>
    /// <param name="payment">The transfer.</param>
    /// <param name="matrix">The modules of the symbol, when the result is <see langword="true"/>.</param>
    /// <param name="errors">What is wrong, with the field as the path; empty when the result is <see langword="true"/>.</param>
    /// <returns>Whether the transfer was encoded.</returns>
    public static bool TryEncode(EpcPayment payment, [NotNullWhen(true)] out QrMatrix? matrix, out NodeList<Diagnostic> errors)
    {
        matrix = TryCreatePayload(payment, out var payload, out errors) ? QrCode.Encode(payload, QrErrorCorrection.M) : null;
        return matrix is not null;
    }

    // Runes give U+FFFD for half of a surrogate pair, so that is refused too.
    private static bool IsOneLine(string value) =>
        !value.EnumerateRunes().Any(static rune => Rune.IsControl(rune) || rune.Value is 0x2028 or 0x2029 or 0xFFFD);

    // ISO 13616: country, two check digits and the account; the whole number modulo 97 is 1.
    private static bool IsIban(string iban)
    {
        if (iban.Length is < 15 or > 34 || !iban.All(char.IsAsciiLetterOrDigit)
            || !char.IsAsciiLetter(iban[0]) || !char.IsAsciiLetter(iban[1])
            || !char.IsAsciiDigit(iban[2]) || !char.IsAsciiDigit(iban[3]))
        {
            return false;
        }

        var remainder = 0;
        for (var i = 0; i < iban.Length; i++)
        {
            // The first four characters count last, and letters stand for 10 to 35.
            var character = iban[(i + 4) % iban.Length];
            remainder = char.IsAsciiDigit(character)
                ? ((remainder * 10) + (character - '0')) % 97
                : ((remainder * 100) + (character - 'A' + 10)) % 97;
        }

        return remainder == 1;
    }

    // ISO 9362: institution (4), country (2 letters), location (2) and optionally a branch (3).
    private static bool IsBic(string bic) =>
        bic.Length is 8 or 11 && bic.All(char.IsAsciiLetterOrDigit) && char.IsAsciiLetter(bic[4]) && char.IsAsciiLetter(bic[5]);
}
