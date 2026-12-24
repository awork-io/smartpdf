using System.Security.Cryptography;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class Sha512Tests
{
    // FIPS 180-4 example message "abc".
    [Fact]
    [Spec("COS-002/R1")]
    public void Hashes_MatchPublishedVectors()
    {
        Assert.Equal(
            "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a"
            + "2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f",
            Convert.ToHexStringLower(Sha512.Hash("abc"u8)));
        Assert.Equal(
            "cb00753f45a35e8bb5a03d699ac65007272c32ab0eded1631a8b605a43ff5bed"
            + "8086072ba1e7cc2358baeca134c825a7",
            Convert.ToHexStringLower(Sha512.Hash384("abc"u8)));
    }

    [Fact]
    [Spec("COS-002/R1")]
    public void Hashes_MatchTheBclAcrossBlockBoundaries()
    {
        var data = Enumerable.Range(0, 600).Select(static i => (byte)((i * 37) + 11)).ToArray();

        for (var length = 0; length <= data.Length; length++)
        {
            var message = data.AsSpan(0, length);
            Assert.Equal(SHA512.HashData(message), Sha512.Hash(message));
            Assert.Equal(SHA384.HashData(message), Sha512.Hash384(message));
        }
    }
}
