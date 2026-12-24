using SmartPdf.Core.Imaging;
using Xunit;

namespace SmartPdf.Tests.Imaging;

public sealed class PngImageTests
{
    private const int Width = 13;
    private const int Height = 11;

    [Theory]
    [InlineData(TestPng.Gray, 1)]
    [InlineData(TestPng.Gray, 2)]
    [InlineData(TestPng.Gray, 4)]
    [InlineData(TestPng.Gray, 8)]
    [InlineData(TestPng.Gray, 16)]
    [InlineData(TestPng.Rgb, 8)]
    [InlineData(TestPng.Rgb, 16)]
    [InlineData(TestPng.Indexed, 1)]
    [InlineData(TestPng.Indexed, 2)]
    [InlineData(TestPng.Indexed, 4)]
    [InlineData(TestPng.Indexed, 8)]
    [InlineData(TestPng.GrayAlpha, 8)]
    [InlineData(TestPng.GrayAlpha, 16)]
    [InlineData(TestPng.Rgba, 8)]
    [InlineData(TestPng.Rgba, 16)]
    [Spec("IMG-001/R2")]
    public void EveryColorTypeAndDepth_Decodes(int colorType, int depth)
    {
        var channels = TestPng.Channels(colorType);
        var colors = channels - (colorType is TestPng.GrayAlpha or TestPng.Rgba ? 1 : 0);
        var limit = 1 << depth;
        var palette = colorType == TestPng.Indexed ? Enumerable.Range(0, 3 * Math.Min(limit, 256)).Select(static i => (byte)i).ToArray() : null;
        int[] Pixel(int x, int y) => [.. Enumerable.Range(0, channels).Select(c => ((x * 977) + (y * 331) + (c * 97)) % limit)];
        byte[] Samples(int first, int count) => [.. Enumerable.Range(0, Height).SelectMany(
            y => TestPng.Pack([.. Enumerable.Range(0, Width).SelectMany(x => Pixel(x, y).Skip(first).Take(count))], depth))];

        // Interlaced images are always decoded, which checks the samples themselves.
        var interlaced = Parse(TestPng.Encode(Width, Height, colorType, depth, Pixel, palette, interlaced: true));

        Assert.Equal((Width, Height, depth), (interlaced.Width, interlaced.Height, interlaced.BitsPerComponent));
        Assert.Equal(colorType is TestPng.Gray or TestPng.GrayAlpha ? ImageColorSpace.Gray : ImageColorSpace.Rgb, interlaced.ColorSpace);
        Assert.Equal(palette ?? [], interlaced.Palette.ToArray());
        Assert.False(interlaced.IsPredicted);
        Assert.Equal(Samples(0, colors), interlaced.Data.ToArray());
        Assert.Equal(colors == channels ? [] : Samples(colors, 1), interlaced.Alpha.ToArray());

        var png = TestPng.Encode(Width, Height, colorType, depth, Pixel, palette);
        var image = Parse(png);
        if (colors == channels)
        {
            // Without alpha, PNG's own compressed data is embedded unchanged.
            Assert.True(image.IsPredicted);
            Assert.Equal(ImageData(png), image.Data.ToArray());
        }
        else
        {
            Assert.False(image.IsPredicted);
            Assert.Equal(Samples(0, colors), image.Data.ToArray());
            Assert.Equal(Samples(colors, 1), image.Alpha.ToArray());
            Assert.Equal(depth, image.AlphaBitsPerComponent);
        }
    }

    [Fact]
    [Spec("IMG-001/R2")]
    public void OpaqueAlphaChannel_NeedsNoMask()
    {
        var image = Parse(TestPng.Encode(3, 3, TestPng.Rgba, 8, static (x, y) => [x, y, 0, 255]));

        Assert.True(image.Alpha.IsEmpty);
        Assert.Equal(27, image.Data.Length);
    }

    [Theory]
    [InlineData(TestPng.Gray, 2, new byte[] { 0, 1 })]
    [InlineData(TestPng.Gray, 16, new byte[] { 0, 1 })]
    [InlineData(TestPng.Rgb, 8, new byte[] { 0, 1, 0, 1, 0, 1 })]
    [InlineData(TestPng.Indexed, 4, new byte[] { 255, 0, 128 })]
    [Spec("IMG-001/R2")]
    public void Transparency_BecomesAMask(int colorType, int depth, byte[] transparency)
    {
        var palette = colorType == TestPng.Indexed ? new byte[3 * 4] : null;
        int[] Pixel(int x, int y) => [.. Enumerable.Repeat(x % 4, TestPng.Channels(colorType))];

        var image = Parse(TestPng.Encode(4, 1, colorType, depth, Pixel, palette, transparency));

        // Gray and RGB: the colour (1,1,1) is transparent. Indexed: entries 0–2 have the given alpha.
        byte[] expected = colorType == TestPng.Indexed ? [255, 0, 128, 255] : [255, 0, 255, 255];
        Assert.Equal(expected, image.Alpha.ToArray());
        Assert.Equal(8, image.AlphaBitsPerComponent);
        Assert.True(image.IsPredicted);
    }

    [Fact]
    [Spec("IMG-001/R2")]
    public void TransparencyThatNoPixelUses_NeedsNoMask()
    {
        var image = Parse(TestPng.Encode(2, 2, TestPng.Gray, 8, static (_, _) => [5], transparency: [0, 9]));

        Assert.True(image.Alpha.IsEmpty);
    }

    [Fact]
    [Spec("IMG-001/R2")]
    public void IccProfile_IsReadAndCheckedAgainstTheColorType()
    {
        var rgb = Parse(TestPng.Encode(1, 1, TestPng.Rgb, 8, static (_, _) => [1, 2, 3], iccProfile: TestIcc.Rgb));
        Assert.Equal(TestIcc.Rgb, rgb.IccProfile.ToArray());
        Assert.False(rgb.HasIgnoredIccProfile);

        var gray = Parse(TestPng.Encode(1, 1, TestPng.Gray, 8, static (_, _) => [1], iccProfile: TestIcc.Rgb));
        Assert.True(gray.IccProfile.IsEmpty);
        Assert.True(gray.HasIgnoredIccProfile);

        var chunks = TestPng.Chunks(TestPng.Encode(1, 1, TestPng.Rgb, 8, static (_, _) => [1, 2, 3], iccProfile: TestIcc.Rgb));
        chunks[1] = ("iCCP", "name\0\0not zlib"u8.ToArray());
        Assert.True(Parse(TestPng.Assemble(chunks)).HasIgnoredIccProfile);
    }

    [Fact]
    [Spec("IMG-001/R2")]
    public void SplitImageData_IsJoined()
    {
        var png = TestPng.Encode(Width, Height, TestPng.Rgb, 8, static (x, y) => [x, y, x + y]);
        var chunks = TestPng.Chunks(png);
        var data = chunks[1].Data;
        chunks[1] = ("IDAT", data[..5]);
        chunks.Insert(2, ("IDAT", data[5..]));
        chunks.Insert(1, ("tEXt", "Comment\0ignored"u8.ToArray()));

        Assert.Equal(data, Parse(TestPng.Assemble(chunks)).Data.ToArray());
    }

    [Fact]
    [Spec("IMG-001/R2")]
    public void ImageDataWithExtraOrUncheckedBytes_IsRecompressed()
    {
        var chunks = TestPng.Chunks(TestPng.Encode(2, 2, TestPng.Gray, 8, static (x, y) => [x + y]));
        byte[][] streams =
        [
            TestPng.Compress([0, 0, 1, 1, 1, 1, 99]), // one byte too many; the rows use filters 0 and 1
            chunks[1].Data[..^4], // the Adler-32 check value is missing
        ];

        foreach (var stream in streams)
        {
            chunks[1] = ("IDAT", stream);
            var image = Parse(TestPng.Assemble(chunks));

            Assert.False(image.IsPredicted);
            Assert.Equal([0, 1, 1, 2], image.Data.ToArray());
        }
    }

    [Fact]
    [Spec("IMG-001/R2")]
    public void InvalidPng_ReturnsAnError()
    {
        var png = TestPng.Encode(4, 4, TestPng.Gray, 8, static (x, y) => [x + y]);
        var chunks = TestPng.Chunks(png);

        byte[] With(int index, string type, byte[] data)
        {
            var copy = chunks.ToList();
            copy[index] = (type, data);
            return TestPng.Assemble(copy);
        }

        byte[] Header(int width, int height, byte depth, byte colorType) =>
            [0, 0, (byte)(width >> 8), (byte)width, 0, 0, (byte)(height >> 8), (byte)height, depth, colorType, 0, 0, 0];

        AssertError([], "not a PNG");
        AssertError("GIF89a"u8.ToArray(), "not a PNG");
        AssertError(png[..^12], "IEND");
        byte[] badCrc = [.. png];
        badCrc[^20] ^= 1;
        AssertError(badCrc, "CRC");
        AssertError(TestPng.Assemble(chunks[1..]), "IHDR");
        AssertError(With(0, "IHDR", Header(4, 4, 3, 0)), "bit depth");
        AssertError(With(0, "IHDR", Header(4, 4, 4, 2)), "bit depth");
        AssertError(With(0, "IHDR", Header(0, 4, 8, 0)), "size");
        AssertError(With(0, "IHDR", Header(65535, 65535, 8, 0)), "large");
        AssertError(With(0, "IHDR", Header(4, 4, 8, 3)), "PLTE");
        AssertError(With(1, "IDAT", TestPng.Compress([0, 1, 2])), "short");
        AssertError(With(1, "IDAT", "not zlib"u8.ToArray()), "compressed");
        AssertError(With(1, "IDAT", TestPng.Compress([.. Enumerable.Repeat((byte)7, 20)])), "filter");
        AssertError(With(1, "teXT", []), "IDAT");
        AssertError(TestPng.Assemble([chunks[0], ("ABCD", []), .. chunks[1..]]), "critical");
        AssertError(TestPng.Encode(1, 1, TestPng.Indexed, 8, static (_, _) => [2], palette: new byte[6]), "palette");
    }

    [Fact]
    [Spec("IMG-001/R2")]
    public void DamagedInput_NeverThrows()
    {
        byte[][] images =
        [
            TestPng.Encode(9, 9, TestPng.Indexed, 4, static (x, y) => [(x + y) % 8], new byte[24], [0, 128], interlaced: true),
            TestPng.Encode(6, 5, TestPng.Rgba, 16, static (x, y) => [x, y, x, y * 9000], iccProfile: TestIcc.Rgb),
        ];
        var random = new Random(11);

        foreach (var png in images)
        {
            Assert.True(PngImage.TryParse(png, out _, out _));
            for (var length = 0; length < png.Length; length += 1 + (length / 200))
            {
                Assert.False(PngImage.TryParse(png.AsMemory(0, length), out _, out var error));
                Assert.NotEmpty(error!);
            }

            var chunks = TestPng.Chunks(png);
            for (var round = 0; round < 5_000; round++)
            {
                // Damage one chunk and write fresh CRCs, so that the damage reaches the decoder.
                var copy = chunks.ToList();
                var index = random.Next(copy.Count);
                var data = copy[index].Data.ToArray();
                if (data.Length > 0)
                {
                    data[random.Next(data.Length)] = (byte)random.Next(256);
                    copy[index] = (copy[index].Type, random.Next(5) == 0 ? data[..random.Next(data.Length)] : data);
                }
                else
                {
                    copy.RemoveAt(index);
                }

                if (PngImage.TryParse(TestPng.Assemble(copy), out var image, out var error))
                {
                    Assert.True(image.Width > 0 && image.Height > 0 && !image.Data.IsEmpty);
                }
                else
                {
                    Assert.NotEmpty(error!);
                }
            }
        }
    }

    private static byte[] ImageData(byte[] png) =>
        [.. TestPng.Chunks(png).Where(static c => c.Type == "IDAT").SelectMany(static c => c.Data)];

    private static PngImage Parse(byte[] data) =>
        PngImage.TryParse(data, out var image, out var error) ? image : throw new InvalidOperationException(error);

    private static void AssertError(byte[] data, string expected)
    {
        Assert.False(PngImage.TryParse(data, out var image, out var error));
        Assert.Null(image);
        Assert.Contains(expected, error, StringComparison.OrdinalIgnoreCase);
    }
}
