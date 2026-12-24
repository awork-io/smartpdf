using System.Globalization;
using System.Text;
using SmartPdf.Core.Cos;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Tokens;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosSerializationTests
{
    // Ported from typst/pdf-writer src/object.rs `test_primitive_objects`.
    [Fact]
    [Spec("COS-001/R2")]
    public void Scalars_UsePdfSyntaxWithoutExponents()
    {
        Assert.Equal("true", CosText.Serialize(CosBoolean.True));
        Assert.Equal("false", CosText.Serialize(CosBoolean.False));
        Assert.Equal("78", CosText.Serialize(new CosInteger(78)));
        Assert.Equal("-9223372036854775808", CosText.Serialize(new CosInteger(long.MinValue)));
        Assert.Equal("4.22", CosText.Serialize(new CosReal(4.22)));
        Assert.Equal("0.0000001184", CosText.Serialize(new CosReal(1.184e-7)));
        Assert.Equal("42000000000000", CosText.Serialize(new CosReal(4.2e13)));
        Assert.Equal("-3", CosText.Serialize(new CosReal(-3.0)));
        Assert.Equal("0", CosText.Serialize(new CosReal(-0.0)));
        Assert.Equal("7 0 R", CosText.Serialize(new CosIndirectReference(7)));
        Assert.Equal("null", CosText.Serialize(CosNull.Instance));
    }

    [Fact]
    [Spec("COS-001/R2")]
    public void Reals_IgnoreTheCurrentCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("1.5", CosText.Serialize(new CosReal(1.5)));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // Ported from typst/pdf-writer src/object.rs `test_arrays` and `test_dicts`.
    [Fact]
    [Spec("COS-001/R2")]
    public void Containers_Nest()
    {
        Assert.Equal("[]", CosText.Serialize(new CosArray()));
        Assert.Equal("[[1 2] 3]", CosText.Serialize(new CosArray { new CosArray { new CosInteger(1), new CosInteger(2) }, new CosInteger(3) }));
        Assert.Equal("<< >>", CosText.Serialize(new CosDictionary()));
        Assert.Equal(
            "<< /A 1 /B << /C [/D 12 0 R] >> >>",
            CosText.Serialize(new CosDictionary
            {
                ["A"] = new CosInteger(1),
                ["B"] = new CosDictionary { ["C"] = new CosArray { new CosName("D"), new CosIndirectReference(12) } },
            }));
    }

    [Fact]
    [Spec("COS-001/R2")]
    public void Streams_MustBeIndirectObjects()
    {
        var stream = new CosStream("x"u8.ToArray());

        Assert.Throws<InvalidOperationException>(() => CosText.Serialize(new CosArray { stream }));
    }

    // Ported from typst/pdf-writer src/object.rs `test_primitive_objects`.
    [Theory]
    [Spec("COS-001/R3")]
    [InlineData("Filter", "/Filter")]
    [InlineData("A B", "/A#20B")]
    [InlineData("~+c", "/~+c")]
    [InlineData("/A-B", "/#2FA-B")]
    [InlineData("<A>", "/#3CA#3E")]
    [InlineData("#", "/#23")]
    [InlineData("\n", "/#0A")]
    [InlineData("()[]{}%", "/#28#29#5B#5D#7B#7D#25")]
    [InlineData("Ä", "/#C3#84")]
    [InlineData("", "/")]
    public void Names_EscapeDelimitersWhitespaceAndNonAscii(string name, string expected) =>
        Assert.Equal(expected, CosText.Serialize(new CosName(name)));

    // Inputs ported from typst/pdf-writer src/object.rs `test_primitive_objects`.
    // SmartPdf always escapes parentheses, so it does not need pdf-writer's balance detection.
    [Theory]
    [Spec("COS-001/R3")]
    [InlineData("Hello, World!", "(Hello, World!)")]
    [InlineData("()", @"(\(\))")]
    [InlineData(")()", @"(\)\(\))")]
    [InlineData("\\", @"(\\)")]
    [InlineData("\n\ta", @"(\n\ta)")]
    [InlineData(@"\n", @"(\\n)")]
    [InlineData("a\u0014b", @"(a\024b)")]
    [InlineData("\n\u007F\u001F", @"(\n\177\037)")]
    [InlineData("\r\b\f", @"(\r\b\f)")]
    [InlineData("\u00FF\u00AA", "<FFAA>")]
    public void Strings_UseLiteralForAsciiAndHexForBinary(string latin1, string expected) =>
        Assert.Equal(expected, CosText.Serialize(new CosString(CosText.Bytes(latin1))));

    // Inputs ported from typst/pdf-writer src/object.rs `test_primitive_objects`.
    [Theory]
    [Spec("COS-001/R3")]
    [InlineData("Hallo", "(Hallo)")]
    [InlineData("\U0001F600!", "<FEFFD83DDE000021>")]
    [InlineData("\u00DC", "<FEFF00DC>")]
    public void TextStrings_UseUtf16OnlyBeyondPrintableAscii(string text, string expected) =>
        Assert.Equal(expected, CosText.Serialize(CosString.FromText(text)));

    [Fact]
    [Spec("COS-001/R3")]
    public void Strings_HonorAnExplicitFormat()
    {
        Assert.Equal("<4142>", CosText.Serialize(new CosString("AB"u8.ToArray(), CosStringFormat.Hex)));
        Assert.Equal(@"(A\377)", CosText.Serialize(new CosString(new byte[] { 0x41, 0xFF }, CosStringFormat.Literal)));
    }

    [Theory]
    [Spec("COS-001/R3")]
    [InlineData(CosStringFormat.Literal)]
    [InlineData(CosStringFormat.Hex)]
    public void Strings_RoundTripEveryByteThroughPdfPig(CosStringFormat format)
    {
        var all = Enumerable.Range(0, 256).Select(static i => (byte)i).ToArray();
        var revision = SamplePdf.Create(extendCatalog: (_, catalog) => catalog["Probe"] = new CosString(all, format));

        using var document = PdfDocument.Open(revision.Bytes.ToArray(), new ParsingOptions { UseLenientParsing = false });
        var probe = document.Structure.Catalog.CatalogDictionary.Data["Probe"];
        var actual = probe switch
        {
            StringToken literal => literal.GetBytes(),
            HexToken hex => [.. hex.Bytes],
            _ => throw new InvalidOperationException($"Unexpected token {probe.GetType().Name}."),
        };

        Assert.Equal(all, actual);
    }

    [Fact]
    [Spec("COS-001/R3")]
    public void Names_RoundTripEveryAllowedByte()
    {
        var all = Enumerable.Range(1, 255).Select(static i => (byte)i).ToArray();

        var written = CosText.Serialize(new CosName(all));

        Assert.All(written, static c => Assert.InRange(c, '!', '~'));
        Assert.Equal(all, DecodeName(written));
    }

    /// <summary>Independent decoder for ISO 32000 name syntax.</summary>
    private static byte[] DecodeName(string written)
    {
        var bytes = new List<byte>();
        for (var i = 1; i < written.Length; i++)
        {
            if (written[i] == '#')
            {
                bytes.Add(Convert.FromHexString(written.AsSpan(i + 1, 2))[0]);
                i += 2;
            }
            else
            {
                bytes.Add((byte)written[i]);
            }
        }

        return [.. bytes];
    }
}
