using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SmartPdf.Tests.Cos;

/// <summary>
/// Reader side of ISO 32000-2 §7.6.4 built on the BCL only, as an oracle that shares no code with the writer.
/// </summary>
internal static class R6Reader
{
    /// <summary>Returns the hex value of a string entry in the encryption dictionary.</summary>
    internal static byte[] Entry(string pdf, string key) =>
        Convert.FromHexString(Regex.Match(pdf, $"/{key} <([0-9A-F]*)>").Groups[1].Value);

    /// <summary>Returns the file key, or <c>null</c> when the password is neither the user nor the owner password.</summary>
    internal static byte[]? FileKey(string pdf, string password)
    {
        var bytes = Encoding.UTF8.GetBytes(password);
        bytes = bytes[..Math.Min(bytes.Length, 127)];
        var u = Entry(pdf, "U");
        var o = Entry(pdf, "O");

        if (Hash(bytes, u[32..40], []).AsSpan().SequenceEqual(u.AsSpan(0, 32)))
        {
            return Decrypt(Hash(bytes, u[40..48], []), new byte[16], Entry(pdf, "UE"), PaddingMode.None);
        }

        return Hash(bytes, o[32..40], u).AsSpan().SequenceEqual(o.AsSpan(0, 32))
            ? Decrypt(Hash(bytes, o[40..48], u), new byte[16], Entry(pdf, "OE"), PaddingMode.None)
            : null;
    }

    /// <summary>Decrypts a string or stream: a 16-byte IV followed by AES-CBC with PKCS#7 padding.</summary>
    internal static byte[] Decrypt(byte[] fileKey, ReadOnlySpan<byte> data) =>
        Decrypt(fileKey, data[..16].ToArray(), data[16..].ToArray(), PaddingMode.PKCS7);

    internal static byte[] DecryptPerms(byte[] fileKey, string pdf)
    {
        using var aes = Aes.Create();
        aes.Key = fileKey;
        return aes.DecryptEcb(Entry(pdf, "Perms"), PaddingMode.None);
    }

    private static byte[] Decrypt(byte[] key, byte[] iv, byte[] data, PaddingMode padding)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        return aes.DecryptCbc(data, iv, padding);
    }

    // Algorithm 2.B.
    private static byte[] Hash(byte[] password, byte[] salt, byte[] userEntry)
    {
        var k = SHA256.HashData([.. password, .. salt, .. userEntry]);
        for (var round = 1; ; round++)
        {
            byte[] block = [.. password, .. k, .. userEntry];
            var repeated = new byte[block.Length * 64];
            for (var i = 0; i < 64; i++)
            {
                block.CopyTo(repeated, i * block.Length);
            }

            using var aes = Aes.Create();
            aes.Key = k[..16];
            var e = aes.EncryptCbc(repeated, k[16..32], PaddingMode.None);
            k = (e.Take(16).Sum(static b => b) % 3) switch
            {
                0 => SHA256.HashData(e),
                1 => SHA384.HashData(e),
                _ => SHA512.HashData(e),
            };

            if (round >= 64 && e[^1] <= round - 32)
            {
                return k[..32];
            }
        }
    }
}
