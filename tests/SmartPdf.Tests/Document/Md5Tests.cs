using System.Text;
using SmartPdf.Core.Document;
using Xunit;

namespace SmartPdf.Tests.Document;

public sealed class Md5Tests
{
    // The test suite of RFC 1321 appendix A.5, plus lengths around the 64 byte block and padding boundaries.
    [Theory]
    [Spec("CNF-002/R1")]
    [InlineData("", "d41d8cd98f00b204e9800998ecf8427e")]
    [InlineData("a", "0cc175b9c0f1b6a831c399e269772661")]
    [InlineData("abc", "900150983cd24fb0d6963f7d28e17f72")]
    [InlineData("message digest", "f96b697d7cb7938d525a2f31aaf161d0")]
    [InlineData("abcdefghijklmnopqrstuvwxyz", "c3fcd3d76192e4007dfb496cca67e13b")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789", "d174ab98d277d9f5a5611c2c9f419d9f")]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345678901234567890", "57edf4a22be3c955ac49da2e2107b67a")]
    public void Hash_MatchesTheRfcTestSuite(string input, string expected) =>
        Assert.Equal(expected, Convert.ToHexStringLower(Md5.Hash(Encoding.ASCII.GetBytes(input))));

    [Theory]
    [Spec("CNF-002/R1")]
    [InlineData(55)]
    [InlineData(56)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(100_000)]
    public void Hash_MatchesThePlatformImplementationAtBlockBoundaries(int length)
    {
        var data = new byte[length];
        for (var i = 0; i < length; i++)
        {
            data[i] = (byte)(i * 31);
        }

#pragma warning disable CA5351 // The test compares the checksum of PDF with the platform; it protects nothing.
        Assert.Equal(System.Security.Cryptography.MD5.HashData(data), Md5.Hash(data));
#pragma warning restore CA5351
    }
}
