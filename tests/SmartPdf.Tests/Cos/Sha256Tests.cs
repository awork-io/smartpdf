using System.Security.Cryptography;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class Sha256Tests
{
    // FIPS 180-4 example messages.
    [Theory]
    [Spec("COS-001/R5")]
    [InlineData("", "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")]
    [InlineData("abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    [InlineData("abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq", "248d6a61d20638b8e5c026930c3e6039a33ce45964ff2167f6ecedd419db06c1")]
    public void Hash_MatchesPublishedVectors(string message, string expected) =>
        Assert.Equal(expected, Convert.ToHexStringLower(Sha256.Hash(CosText.Bytes(message))));

    [Fact]
    [Spec("COS-001/R5")]
    public void Hash_MatchesTheBclAcrossBlockBoundaries()
    {
        var data = Enumerable.Range(0, 300).Select(static i => (byte)((i * 37) + 11)).ToArray();

        for (var length = 0; length <= data.Length; length++)
        {
            Assert.Equal(SHA256.HashData(data.AsSpan(0, length)), Sha256.Hash(data.AsSpan(0, length)));
        }
    }
}
