using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class CosObjectModelTests
{
    [Fact]
    [Spec("COS-001/R1")]
    public void Scalars_HoldTheirValues()
    {
        Assert.IsAssignableFrom<CosObject>(CosNull.Instance);
        Assert.True(CosBoolean.True.Value);
        Assert.False(CosBoolean.False.Value);
        Assert.Same(CosBoolean.True, CosBoolean.From(true));
        Assert.Equal(long.MinValue, new CosInteger(long.MinValue).Value);
        Assert.Equal(4.22, new CosReal(4.22).Value);
    }

    [Theory]
    [Spec("COS-001/R1")]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Real_RejectsValuesPdfCannotExpress(double value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosReal(value));

    [Fact]
    [Spec("COS-001/R1")]
    public void Names_CompareByBytes()
    {
        CosName fromText = "Type";
        var fromBytes = new CosName("Type"u8.ToArray());

        Assert.Equal(fromText, fromBytes);
        Assert.Equal(fromText.GetHashCode(), fromBytes.GetHashCode());
        Assert.NotEqual(fromText, new CosName("type"));
        Assert.Equal("Ä"u8.ToArray(), new CosName("Ä").Bytes.ToArray());
    }

    [Fact]
    [Spec("COS-001/R1")]
    public void Names_RejectNulByte() => Assert.Throws<ArgumentException>(() => new CosName("a\0b"));

    [Fact]
    [Spec("COS-001/R1")]
    public void Strings_AreRawBytes()
    {
        byte[] bytes = [0x00, 0xFF, 0x28];
        var value = new CosString(bytes);

        Assert.Equal(bytes, value.Bytes.ToArray());
        Assert.Equal(CosStringFormat.Auto, value.Format);
    }

    [Fact]
    [Spec("COS-001/R1")]
    public void Arrays_KeepItemOrder()
    {
        var array = new CosArray { new CosInteger(1), CosNull.Instance };
        array.Add(new CosArray([CosBoolean.True]));

        Assert.Equal(3, array.Count);
        Assert.Same(CosNull.Instance, array[1]);
        Assert.Single((CosArray)array[2]);
    }

    [Fact]
    [Spec("COS-001/R1")]
    [Spec("COS-001/R5")]
    public void Dictionaries_KeepInsertionOrderWhenValuesAreReplaced()
    {
        var dictionary = new CosDictionary { ["B"] = new CosInteger(1), ["A"] = new CosInteger(2) };
        dictionary["B"] = new CosInteger(3);

        Assert.Equal([new CosName("B"), new CosName("A")], dictionary.Select(static entry => entry.Key));
        Assert.Equal(3, ((CosInteger)dictionary["B"]).Value);
        Assert.True(dictionary.ContainsKey("A"));
        Assert.True(dictionary.Remove("A"));
        Assert.False(dictionary.TryGetValue("A", out _));
    }

    [Fact]
    [Spec("COS-001/R1")]
    public void Streams_HoldUnencodedDataAndDictionary()
    {
        var stream = new CosStream("abc"u8.ToArray(), CosStreamCompression.Flate);

        Assert.Equal("abc"u8.ToArray(), stream.Data.ToArray());
        Assert.Equal(CosStreamCompression.Flate, stream.Compression);
        Assert.Empty(stream.Dictionary);
    }

    [Fact]
    [Spec("COS-001/R1")]
    public void IndirectReferences_CompareByNumberAndGeneration()
    {
        Assert.Equal(new CosIndirectReference(7), new CosIndirectReference(7, 0));
        Assert.NotEqual(new CosIndirectReference(7), new CosIndirectReference(7, 1));
    }

    [Theory]
    [Spec("COS-001/R1")]
    [InlineData(0, 0)]
    [InlineData(8_388_608, 0)]
    [InlineData(1, -1)]
    [InlineData(1, 65_536)]
    public void IndirectReferences_RejectOutOfRangeNumbers(int number, int generation) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CosIndirectReference(number, generation));
}
