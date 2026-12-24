using SmartPdf.Core.Imaging;
using Xunit;

namespace SmartPdf.Tests.Imaging;

public sealed class JpegImageTests
{
    [Fact]
    [Spec("IMG-001/R1")]
    public void RgbJpeg_ReportsSizeAndColorSpace()
    {
        var data = TestJpeg.Encode(3, 2, 3, static (_, _) => [120, 128, 128]);

        var image = Parse(data);

        Assert.Equal((24, 16), (image.Width, image.Height));
        Assert.Equal((24, 16), (image.DisplayWidth, image.DisplayHeight));
        Assert.Equal(ImageColorSpace.Rgb, image.ColorSpace);
        Assert.Equal(ImageOrientation.Normal, image.Orientation);
        Assert.Null(image.AdobeTransform);
        Assert.True(image.IccProfile.IsEmpty);
        Assert.False(image.HasIgnoredIccProfile);
        Assert.Equal(data, image.Data.ToArray());
    }

    [Theory]
    [InlineData(1, null, ImageColorSpace.Gray, false)]
    [InlineData(4, null, ImageColorSpace.Cmyk, false)]
    [InlineData(4, 0, ImageColorSpace.Cmyk, true)]
    [InlineData(4, 2, ImageColorSpace.Cmyk, true)] // YCCK
    [InlineData(3, 1, ImageColorSpace.Rgb, false)]
    [Spec("IMG-001/R1")]
    public void ComponentsAndAdobeMarker_DecideTheColorSpace(int components, int? transform, ImageColorSpace expected, bool inverted)
    {
        var image = Parse(TestJpeg.Encode(1, 1, components, (_, _) => [.. Enumerable.Repeat(100, components)], transform));

        Assert.Equal(expected, image.ColorSpace);
        Assert.Equal(transform, image.AdobeTransform);
        Assert.Equal(inverted, image.IsInvertedCmyk);
    }

    [Fact]
    [Spec("IMG-001/R1")]
    public void ProgressiveJpeg_IsAccepted()
    {
        var image = Parse(TestJpeg.Encode(2, 2, 3, static (_, _) => [100, 128, 128], frameMarker: 0xC2));

        Assert.Equal((16, 16), (image.Width, image.Height));
    }

    [Fact]
    [Spec("IMG-001/R1")]
    public void IccProfile_IsJoinedFromItsSegments()
    {
        var image = Parse(TestJpeg.Encode(1, 1, 3, static (_, _) => [1, 2, 3], iccProfile: TestIcc.Rgb, iccChunkSize: 100));

        Assert.Equal(TestIcc.Rgb, image.IccProfile.ToArray());
        Assert.False(image.HasIgnoredIccProfile);
    }

    [Fact]
    [Spec("IMG-001/R1")]
    public void UnusableIccProfile_IsIgnoredAndFlagged()
    {
        var tooNew = TestIcc.Rgb.ToArray();
        tooNew[8] = 5;
        byte[][] profiles = [TestIcc.Gray, TestIcc.Rgb[..100], tooNew];

        foreach (var profile in profiles)
        {
            var image = Parse(TestJpeg.Encode(1, 1, 3, static (_, _) => [1, 2, 3], iccProfile: profile));

            Assert.True(image.IccProfile.IsEmpty);
            Assert.True(image.HasIgnoredIccProfile);
        }

        // A lost segment: the last of the parts gets a number past the count.
        var data = TestJpeg.Encode(1, 1, 3, static (_, _) => [1, 2, 3], iccProfile: TestIcc.Rgb, iccChunkSize: 300);
        var last = data.AsSpan().LastIndexOf("ICC_PROFILE"u8);
        data[last + 12] = 9;
        Assert.True(Parse(data).HasIgnoredIccProfile);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [Spec("IMG-001/R1")]
    public void ExifOrientation_IsReadInBothByteOrders(int orientation)
    {
        foreach (var bigEndian in new[] { false, true })
        {
            var image = Parse(TestJpeg.Encode(3, 1, 3, static (_, _) => [1, 2, 3], orientation: orientation, bigEndianExif: bigEndian));

            Assert.Equal((ImageOrientation)orientation, image.Orientation);
            Assert.Equal(orientation >= 5 ? (8, 24) : (24, 8), (image.DisplayWidth, image.DisplayHeight));
        }
    }

    [Fact]
    [Spec("IMG-001/R1")]
    public void BrokenExif_MeansNormalOrientation()
    {
        var data = TestJpeg.Encode(1, 1, 3, static (_, _) => [1, 2, 3], orientation: 6);
        var tiff = data.AsSpan().IndexOf("Exif\0\0"u8) + 6;
        data[tiff + 4] = 0xF0; // IFD0 offset points outside the segment.

        Assert.Equal(ImageOrientation.Normal, Parse(data).Orientation);
        Assert.Equal(ImageOrientation.Normal, Parse(TestJpeg.Encode(1, 1, 3, static (_, _) => [1, 2, 3], orientation: 9)).Orientation);
    }

    [Fact]
    [Spec("IMG-001/R1")]
    public void BytesAfterTheEndMarker_AreNotEmbedded()
    {
        var data = TestJpeg.Encode(1, 1, 3, static (_, _) => [1, 2, 3]);

        Assert.Equal(data, Parse([.. data, .. "trailer"u8]).Data.ToArray());
    }

    [Theory]
    [InlineData(0xC3, 8, 3, "coding")] // lossless
    [InlineData(0xC9, 8, 3, "coding")] // arithmetic
    [InlineData(0xC1, 12, 3, "8-bit")]
    [InlineData(0xC0, 8, 2, "components")]
    [Spec("IMG-001/R1")]
    public void UnsupportedJpeg_ReturnsAnError(byte frameMarker, int precision, int components, string expected)
    {
        var data = TestJpeg.Encode(1, 1, components, (_, _) => [.. Enumerable.Repeat(9, components)], frameMarker: frameMarker, precision: precision);

        AssertError(data, expected);
    }

    [Fact]
    [Spec("IMG-001/R1")]
    public void NotAWholeJpeg_ReturnsAnError()
    {
        var data = TestJpeg.Encode(1, 1, 3, static (_, _) => [1, 2, 3]);

        AssertError([], "not a JPEG");
        AssertError("GIF89a"u8.ToArray(), "not a JPEG");
        AssertError(data[..^2], "end");
        AssertError([0xFF, 0xD8, 0xFF, 0xD9], "no image");
    }

    [Fact]
    [Spec("IMG-001/R1")]
    public void DamagedInput_NeverThrows()
    {
        var data = TestJpeg.Encode(
            2,
            2,
            4,
            static (x, _) => [x * 90, 20, 30, 40],
            adobeTransform: 0,
            orientation: 6,
            iccProfile: TestIcc.Cmyk,
            iccChunkSize: 200);
        Assert.True(JpegImage.TryParse(data, out _, out _));

        for (var length = 0; length < data.Length; length++)
        {
            Assert.False(JpegImage.TryParse(data.AsMemory(0, length), out _, out var error));
            Assert.NotEmpty(error!);
        }

        var random = new Random(7);
        for (var round = 0; round < 20_000; round++)
        {
            var copy = data.ToArray();
            for (var change = random.Next(1, 6); change > 0; change--)
            {
                copy[random.Next(copy.Length)] = random.Next(3) == 0 ? (byte)0xFF : (byte)random.Next(256);
            }

            if (JpegImage.TryParse(copy, out var image, out var error))
            {
                Assert.True(image.Width > 0 && image.Height > 0 && image.Data.Length <= copy.Length);
            }
            else
            {
                Assert.NotEmpty(error!);
            }
        }
    }

    private static JpegImage Parse(byte[] data) =>
        JpegImage.TryParse(data, out var image, out var error) ? image : throw new InvalidOperationException(error);

    private static void AssertError(byte[] data, string expected)
    {
        Assert.False(JpegImage.TryParse(data, out var image, out var error));
        Assert.Null(image);
        Assert.Contains(expected, error, StringComparison.OrdinalIgnoreCase);
    }
}
