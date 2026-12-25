using System.Text;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosParserTests
{
    [Fact]
    [Spec("COS-003/R1")]
    public void EveryDirectObjectType_IsRead()
    {
        var array = Assert.IsType<CosArray>(Parse("[null true false 42 -7 +3 1.5 -.25 4. /N (s) <48> [1] <</K 1>> 12 3 R]"));

        Assert.Equal(15, array.Count);
        Assert.Same(CosNull.Instance, array[0]);
        Assert.Same(CosBoolean.True, array[1]);
        Assert.Same(CosBoolean.False, array[2]);
        Assert.Equal([42L, -7, 3], array.Skip(3).Take(3).Select(static v => Assert.IsType<CosInteger>(v).Value));
        Assert.Equal([1.5, -0.25, 4], array.Skip(6).Take(3).Select(static v => Assert.IsType<CosReal>(v).Value));
        Assert.Equal(new CosName("N"), array[9]);
        Assert.Equal("s"u8.ToArray(), Bytes(array[10]));
        Assert.Equal("H"u8.ToArray(), Bytes(array[11]));
        Assert.Equal(1, Assert.IsType<CosInteger>(Assert.Single(Assert.IsType<CosArray>(array[12]))).Value);
        Assert.Equal(1, Assert.IsType<CosInteger>(Assert.IsType<CosDictionary>(array[13])["K"]).Value);
        Assert.Equal(new CosIndirectReference(12, 3), array[14]);
    }

    [Theory]
    [Spec("COS-003/R1")]
    [InlineData("/Name", "Name")]
    [InlineData("/A#20B#23#2f", "A B#/")]
    [InlineData("/", "")]
    [InlineData("/A#G1#2", "A#G1#2")]
    [InlineData("/Gr#C3#BCn", "Grün")]
    public void Names_UnescapeHexCodes(string syntax, string expected) =>
        Assert.Equal(new CosName(expected), Parse(syntax));

    [Fact]
    [Spec("COS-003/R1")]
    public void Names_EndAtDelimiters()
    {
        var array = Assert.IsType<CosArray>(Parse("[/A/B(c)/D[]]"));

        Assert.Equal(new CosName("A"), array[0]);
        Assert.Equal(new CosName("B"), array[1]);
        Assert.Equal(new CosName("D"), array[3]);
        Assert.Equal(5, array.Count);
    }

    [Theory]
    [Spec("COS-003/R1")]
    [InlineData("()", "")]
    [InlineData("(a (b (c)) d)", "a (b (c)) d")]
    [InlineData(@"(\n\r\t\b\f\(\)\\)", "\n\r\t\b\f()\\")]
    [InlineData(@"(\101\60\7x\0533)", "A0\u0007x+3")]
    [InlineData(@"(a\qb)", "aqb")]
    [InlineData("(ab\\\r\ncd\\\ref\\\ngh)", "abcdefgh")]
    [InlineData("(a\r\nb\rc\nd)", "a\nb\nc\nd")]
    public void LiteralStrings_FollowTheEscapeRules(string syntax, string expected)
    {
        var text = Assert.IsType<CosString>(Parse(syntax));

        Assert.Equal(Encoding.Latin1.GetBytes(expected), text.Bytes.ToArray());
        Assert.Equal(CosStringFormat.Literal, text.Format);
    }

    [Theory]
    [Spec("COS-003/R1")]
    [InlineData("<>", "")]
    [InlineData("<48 65\n6c6C\t6F>", "48656C6C6F")]
    [InlineData("<901FA>", "901FA0")]
    public void HexStrings_PadAnOddDigitCountWithZero(string syntax, string expected)
    {
        var text = Assert.IsType<CosString>(Parse(syntax));

        Assert.Equal(expected, Convert.ToHexString(text.Bytes.Span));
        Assert.Equal(CosStringFormat.Hex, text.Format);
    }

    [Fact]
    [Spec("COS-003/R1")]
    public void CommentsAndAllWhiteSpaceBytes_SeparateTokens()
    {
        var array = Assert.IsType<CosArray>(Parse("% lead\r\n[\0%x (\n1\f2\t3\r4\n5 6%)]\r]"));

        Assert.Equal([1L, 2, 3, 4, 5, 6], array.Select(static v => ((CosInteger)v).Value));
    }

    [Fact]
    [Spec("COS-003/R1")]
    public void DictionaryEntries_WithNullValuesAreAbsentAndTheLastDuplicateWins()
    {
        var dictionary = Assert.IsType<CosDictionary>(Parse("<< /A null /B 1 %c\n /B 2 /C <<>> >>"));

        Assert.False(dictionary.ContainsKey("A"));
        Assert.Equal(2, ((CosInteger)dictionary["B"]).Value);
        Assert.Empty(Assert.IsType<CosDictionary>(dictionary["C"]));
    }

    [Fact]
    [Spec("COS-003/R1")]
    public void References_AreToldApartFromNumbers()
    {
        var array = Assert.IsType<CosArray>(Parse("[1 0 R 2 3 4 0 R 0 0 R 9999999999 0 R 5]"));

        Assert.Equal(new CosIndirectReference(1), array[0]);
        Assert.Equal(2, ((CosInteger)array[1]).Value);
        Assert.Equal(3, ((CosInteger)array[2]).Value);
        Assert.Equal(new CosIndirectReference(4), array[3]);

        // No object can have these numbers, so the references are to undefined objects.
        Assert.Same(CosNull.Instance, array[4]);
        Assert.Same(CosNull.Instance, array[5]);
        Assert.Equal(5, ((CosInteger)array[6]).Value);
    }

    [Fact]
    [Spec("COS-003/R1")]
    public void IntegersBeyondSixtyFourBits_BecomeReals() =>
        Assert.Equal(1e20, Assert.IsType<CosReal>(Parse("100000000000000000000")).Value);

    [Theory]
    [Spec("COS-003/R1")]
    [Spec("COS-003/R4")]
    [InlineData("")]
    [InlineData("[1 2")]
    [InlineData("<< /A 1")]
    [InlineData("<< 1 2 >>")]
    [InlineData("(open")]
    [InlineData("(open\\")]
    [InlineData("<12")]
    [InlineData("<1G>")]
    [InlineData("/A#00")]
    [InlineData("tru")]
    [InlineData("nullx")]
    [InlineData("1.2.3")]
    [InlineData("-")]
    [InlineData("]")]
    [InlineData(">")]
    [InlineData("{")]
    public void MalformedSyntax_IsRejected(string syntax) => Assert.Throws<CosFormatException>(() => Parse(syntax));

    [Fact]
    [Spec("COS-003/R4")]
    public void NumbersTooLargeForADouble_AreRejected() =>
        Assert.Throws<CosFormatException>(() => Parse(new string('9', 400)));

    [Theory]
    [Spec("COS-003/R4")]
    [InlineData("[", "]")]
    [InlineData("<</A ", ">>")]
    public void NestingDeeperThanTheLimit_IsRejected(string open, string close)
    {
        Parse(Nest(64));
        Assert.Throws<CosFormatException>(() => Parse(Nest(65)));
        Assert.Throws<CosFormatException>(() => Parse(Nest(1_000_000)));

        string Nest(int depth) =>
            string.Concat(Enumerable.Repeat(open, depth)) + "1" + string.Concat(Enumerable.Repeat(close, depth));
    }

    [Fact]
    [Spec("COS-003/R1")]
    public void IndirectObjectDefinition_IsRead()
    {
        var (reference, value) = ReadObject("7 2 obj\n<< /A 1 >>\nendobj\n");

        Assert.Equal(new CosIndirectReference(7, 2), reference);
        Assert.True(((CosDictionary)value).ContainsKey("A"));
    }

    [Theory]
    [Spec("COS-003/R1")]
    [InlineData("3 0 obj << /Length 5 >> stream\nhello\nendstream endobj")]
    [InlineData("3 0 obj<</Length 5>>stream\r\nhello\r\nendstream\rendobj")]
    [InlineData("3 0 obj << /Length 5 >>\nstream\rhelloendstream\nendobj")]
    [InlineData("3 0 obj << /Length 9 0 R >> stream\nhello\nendstream endobj")]
    public void StreamDefinition_KeepsTheEncodedData(string syntax)
    {
        var (_, value) = ReadObject(syntax, static _ => new CosInteger(5));

        var stream = Assert.IsType<CosStream>(value);
        Assert.Equal("hello"u8.ToArray(), stream.Data.ToArray());
        Assert.True(stream.Dictionary.ContainsKey("Length"));
        Assert.Equal(CosStreamCompression.None, stream.Compression);
    }

    [Theory]
    [Spec("COS-003/R1")]
    [Spec("COS-003/R4")]
    [InlineData("1 0 obj 5")]
    [InlineData("1 obj 5 endobj")]
    [InlineData("0 0 obj 5 endobj")]
    [InlineData("1 70000 obj 5 endobj")]
    [InlineData("1 0 obj << >> stream\nhello\nendstream endobj")]
    [InlineData("1 0 obj << /Length 4 >> stream\nhello\nendstream endobj")]
    [InlineData("1 0 obj << /Length 500 >> stream\nhello\nendstream endobj")]
    [InlineData("1 0 obj << /Length -1 >> stream\nhello\nendstream endobj")]
    [InlineData("1 0 obj << /Length 5 >> stream hello endstream endobj")]
    [InlineData("1 0 obj 5 stream\nhello\nendstream endobj")]
    public void MalformedDefinitions_AreRejected(string syntax) =>
        Assert.Throws<CosFormatException>(() => ReadObject(syntax));

    private static CosObject Parse(string syntax)
    {
        var parser = new CosParser(Encoding.UTF8.GetBytes(syntax));
        return parser.ReadValue();
    }

    private static (CosIndirectReference Reference, CosObject Value) ReadObject(
        string syntax,
        Func<CosObject, CosObject>? resolve = null)
    {
        var definition = CosIndirectObject.Read(Encoding.ASCII.GetBytes(syntax), 0, resolve ?? (static value => value));
        return (definition.Reference, definition.Value);
    }

    private static byte[] Bytes(CosObject value) => Assert.IsType<CosString>(value).Bytes.ToArray();
}
