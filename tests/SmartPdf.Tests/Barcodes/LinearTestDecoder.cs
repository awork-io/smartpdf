using System.Globalization;
using System.Text;
using SmartPdf.Barcodes;
using Xunit;

namespace SmartPdf.Tests.Barcodes;

/// <summary>Reads Code 128 and EAN-13 module patterns back, with the tables of ISO/IEC 15417 and 15420.</summary>
internal static class LinearTestDecoder
{
    // Bar and space widths of the symbol values 0 to 105, six digits each.
    private const string Code128Widths =
        "212222222122222221121223121322131222122213122312132212221213221312231212112232122132122231113222123122123221"
        + "223211221132221231213212223112312131311222321122321221312212322112322211212123212321232121111323131123131321"
        + "112313132113132311211313231113231311112133112331132131113123113321133121313121211331231131213113213311213131"
        + "311123311321331121312113312311332111314111221411431111111224111422121124121421141122141221112214112412122114"
        + "122411142112142211241211221114413111241112134111111242121142121241114212124112124211411212421112421211212141"
        + "214121412121111143111341131141114113114311411113411311113141114131311141411131211412211214211232";

    private static readonly string[] EanLeft =
    [
        "0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011",
    ];

    private static readonly string[] EanParities =
    [
        "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL",
    ];

    internal static string Modules(LinearBarcode barcode) =>
        string.Concat(Enumerable.Range(0, barcode.ModuleCount).Select(i => barcode[i] ? '1' : '0'));

    /// <summary>Returns the symbol values without the stop pattern, after checking the check symbol.</summary>
    internal static List<int> Code128Symbols(string modules)
    {
        Assert.Equal(0, (modules.Length - 13) % 11);
        Assert.EndsWith("1100011101011", modules, StringComparison.Ordinal);
        var symbols = new List<int>();
        for (var at = 0; at < modules.Length - 13; at += 11)
        {
            var widths = new StringBuilder();
            var run = 1;
            for (var i = 1; i <= 11; i++)
            {
                if (i < 11 && modules[at + i] == modules[at + i - 1])
                {
                    run++;
                    continue;
                }

                widths.Append(run);
                run = 1;
            }

            Assert.Equal('1', modules[at]);
            var value = Enumerable.Range(0, Code128Widths.Length / 6)
                .Single(v => Code128Widths.AsSpan(v * 6, 6).SequenceEqual(widths.ToString()));
            symbols.Add(value);
        }

        var check = (symbols[0] + symbols.Take(symbols.Count - 1).Select(static (value, i) => value * i).Sum()) % 103;
        Assert.Equal(check, symbols[^1]);
        return symbols[..^1];
    }

    internal static string Code128(LinearBarcode barcode)
    {
        var symbols = Code128Symbols(Modules(barcode));
        var text = new StringBuilder();
        var setC = symbols[0] == 105;
        Assert.True(symbols[0] is 104 or 105, "The symbol starts with neither Start B nor Start C.");
        foreach (var value in symbols.Skip(1))
        {
            if (value == (setC ? 100 : 99))
            {
                setC = !setC;
            }
            else if (setC)
            {
                Assert.InRange(value, 0, 99);
                text.Append(value.ToString("00", CultureInfo.InvariantCulture));
            }
            else
            {
                Assert.InRange(value, 0, 94);
                text.Append((char)(value + 32));
            }
        }

        return text.ToString();
    }

    internal static string Ean13(LinearBarcode barcode)
    {
        var modules = Modules(barcode);
        Assert.Equal(95, modules.Length);
        Assert.Equal(("101", "01010", "101"), (modules[..3], modules[45..50], modules[92..]));

        var digits = new StringBuilder();
        var parity = new StringBuilder();
        for (var i = 0; i < 6; i++)
        {
            var code = modules.Substring(3 + (7 * i), 7);
            var left = Array.IndexOf(EanLeft, code);
            // G is the mirror image of R, which is the complement of L.
            var mirrored = Array.IndexOf(EanLeft, new string([.. code.Reverse().Select(Complement)]));
            digits.Append(left >= 0 ? left : mirrored);
            parity.Append(left >= 0 ? 'L' : 'G');
        }

        for (var i = 0; i < 6; i++)
        {
            digits.Append(Array.IndexOf(EanLeft, new string([.. modules.Substring(50 + (7 * i), 7).Select(Complement)])));
        }

        var all = Array.IndexOf(EanParities, parity.ToString()) + digits.ToString();
        Assert.Equal(13, all.Length);
        Assert.Equal(0, all.Select(static (c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum() % 10);
        return all;
    }

    private static char Complement(char module) => module == '1' ? '0' : '1';
}
