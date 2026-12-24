using System.Security.Cryptography;
using SmartPdf.Core.Cos;
using Xunit;

namespace SmartPdf.Tests.Cos;

public sealed class Aes256Tests
{
    // NIST SP 800-38A appendix F.
    private const string Sp800Key = "603deb1015ca71be2b73aef0857d77811f352c073b6108d72d9810a30914dff4";

    private const string Sp800Plaintext =
        "6bc1bee22e409f96e93d7e117393172aae2d8a571e03ac9c9eb76fac45af8e51"
        + "30c81c46a35ce411e5fbc1191a0a52eff69f2445df4f9b17ad2b417be66c3710";

    // FIPS 197 appendix C. AES-128 is needed by the revision 6 password hash.
    [Theory]
    [Spec("COS-002/R1")]
    [InlineData("000102030405060708090a0b0c0d0e0f", "69c4e0d86a7b0430d8cdb78070b4c55a")]
    [InlineData("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f", "8ea2b7ca516745bfeafc49904b496089")]
    public void EncryptBlock_MatchesFips197(string key, string expected)
    {
        var output = new byte[16];

        new AesCipher(Convert.FromHexString(key)).EncryptBlock(Convert.FromHexString("00112233445566778899aabbccddeeff"), output);

        Assert.Equal(expected, Convert.ToHexStringLower(output));
    }

    [Fact]
    [Spec("COS-002/R1")]
    public void Ecb_MatchesSp80038A()
    {
        var cipher = new AesCipher(Convert.FromHexString(Sp800Key));
        var plaintext = Convert.FromHexString(Sp800Plaintext);
        var output = new byte[plaintext.Length];
        for (var offset = 0; offset < plaintext.Length; offset += 16)
        {
            cipher.EncryptBlock(plaintext.AsSpan(offset, 16), output.AsSpan(offset, 16));
        }

        Assert.Equal(
            "f3eed1bdb5d2a03c064b5a7e3db181f8591ccb10d410ed26dc5ba74a31362870"
            + "b6ed21b99ca6f4f9f153e7b1beafed1d23304b7a39f9f3ff067d8d8f9e24ecc7",
            Convert.ToHexStringLower(output));
    }

    [Fact]
    [Spec("COS-002/R1")]
    public void Cbc_MatchesSp80038A()
    {
        var plaintext = Convert.FromHexString(Sp800Plaintext);
        var output = new byte[plaintext.Length];

        new AesCipher(Convert.FromHexString(Sp800Key))
            .EncryptCbc(Convert.FromHexString("000102030405060708090a0b0c0d0e0f"), plaintext, output);

        Assert.Equal(
            "f58c4c04d6e5f1ba779eabfb5f7bfbd69cfc4e967edb808d679f777bc6702c7d"
            + "39f23369a9d9bacfa530e26304231461b2eb05e2c39be9fcda6c19078c6a9d1b",
            Convert.ToHexStringLower(output));
    }

    [Theory]
    [Spec("COS-002/R1")]
    [InlineData(16)]
    [InlineData(32)]
    public void PaddedCbc_PrependsTheIvAndMatchesTheBcl(int keyLength)
    {
        var key = Pattern(keyLength, 7);
        var iv = Pattern(16, 3);
        var cipher = new AesCipher(key);
        using var reference = Aes.Create();
        reference.Key = key;

        for (var length = 0; length <= 600; length++)
        {
            var plaintext = Pattern(length, length);
            byte[] expected = [.. iv, .. reference.EncryptCbc(plaintext, iv, PaddingMode.PKCS7)];

            Assert.Equal(expected, cipher.EncryptCbcPkcs7(iv, plaintext));
        }
    }

    [Fact]
    [Spec("COS-002/R1")]
    public void InvalidLengths_AreRejected()
    {
        var cipher = new AesCipher(new byte[32]);

        Assert.Throws<ArgumentException>(() => new AesCipher(new byte[24]));
        Assert.Throws<ArgumentException>(() => cipher.EncryptCbc(new byte[16], new byte[15], new byte[15]));
        Assert.Throws<ArgumentException>(() => cipher.EncryptCbc(new byte[8], new byte[16], new byte[16]));
    }

    private static byte[] Pattern(int length, int seed) =>
        [.. Enumerable.Range(0, length).Select(i => (byte)((i * 151) + (seed * 29)))];
}
