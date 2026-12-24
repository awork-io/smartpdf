using System.Buffers.Binary;
using System.Text;

namespace SmartPdf.Core.Cos;

/// <summary>Password algorithms of the standard security handler, revision 6 (ISO 32000-2 §7.6.4).</summary>
internal static class Revision6
{
    private const int MaxPasswordLength = 127;

    /// <summary>Encodes a password as UTF-8, cut to 127 bytes.</summary>
    /// <param name="password">The password text.</param>
    internal static byte[] EncodePassword(string password)
    {
        var bytes = Encoding.UTF8.GetBytes(password);
        return bytes.Length <= MaxPasswordLength ? bytes : bytes[..MaxPasswordLength];
    }

    /// <summary>
    /// Creates <c>/U</c> and <c>/UE</c> (algorithm 8), or <c>/O</c> and <c>/OE</c> (algorithm 9).
    /// </summary>
    /// <param name="password">The encoded user or owner password.</param>
    /// <param name="validationSalt">8 bytes.</param>
    /// <param name="keySalt">8 bytes.</param>
    /// <param name="userEntry">The 48-byte <c>/U</c> value for the owner entries, otherwise empty.</param>
    /// <param name="fileKey">The 32-byte file encryption key.</param>
    internal static (byte[] Verifier, byte[] WrappedKey) CreatePasswordEntry(
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> validationSalt,
        ReadOnlySpan<byte> keySalt,
        ReadOnlySpan<byte> userEntry,
        ReadOnlySpan<byte> fileKey)
    {
        byte[] verifier = [.. Hash(password, validationSalt, userEntry), .. validationSalt, .. keySalt];
        var wrappedKey = new byte[fileKey.Length];
        ReadOnlySpan<byte> zeroIv = stackalloc byte[AesCipher.BlockSize];
        new AesCipher(Hash(password, keySalt, userEntry)).EncryptCbc(zeroIv, fileKey, wrappedKey);
        return (verifier, wrappedKey);
    }

    /// <summary>Creates <c>/Perms</c> (algorithm 10).</summary>
    /// <param name="permissions">The <c>/P</c> value.</param>
    /// <param name="encryptMetadata">The <c>/EncryptMetadata</c> value.</param>
    /// <param name="filler">4 arbitrary bytes.</param>
    /// <param name="fileKey">The 32-byte file encryption key.</param>
    internal static byte[] CreatePerms(int permissions, bool encryptMetadata, ReadOnlySpan<byte> filler, ReadOnlySpan<byte> fileKey)
    {
        var block = new byte[AesCipher.BlockSize];
        BinaryPrimitives.WriteInt32LittleEndian(block, permissions);
        block.AsSpan(4, 4).Fill(0xFF);
        block[8] = (byte)(encryptMetadata ? 'T' : 'F');
        "adb"u8.CopyTo(block.AsSpan(9));
        filler[..4].CopyTo(block.AsSpan(12));
        new AesCipher(fileKey).EncryptBlock(block, block);
        return block;
    }

    /// <summary>The hardened password hash (algorithm 2.B).</summary>
    /// <param name="password">The encoded password.</param>
    /// <param name="salt">8 bytes.</param>
    /// <param name="userEntry">The 48-byte <c>/U</c> value for owner hashes, otherwise empty.</param>
    internal static byte[] Hash(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, ReadOnlySpan<byte> userEntry)
    {
        const int Repetitions = 64;
        var k = Sha256.Hash((byte[])[.. password, .. salt, .. userEntry]);

        for (var round = 1; ; round++)
        {
            byte[] sequence = [.. password, .. k, .. userEntry];
            var input = new byte[sequence.Length * Repetitions];
            for (var i = 0; i < Repetitions; i++)
            {
                sequence.CopyTo(input, i * sequence.Length);
            }

            var encrypted = new byte[input.Length];
            new AesCipher(k.AsSpan(0, 16)).EncryptCbc(k.AsSpan(16, 16), input, encrypted);

            // The first 16 bytes as a big-endian number, modulo 3. 256 is 1 modulo 3, so the byte sum is enough.
            var sum = 0;
            foreach (var b in encrypted.AsSpan(0, 16))
            {
                sum += b;
            }

            k = (sum % 3) switch
            {
                0 => Sha256.Hash(encrypted),
                1 => Sha512.Hash384(encrypted),
                _ => Sha512.Hash(encrypted),
            };

            // At least 64 rounds, then until the last byte allows to stop.
            if (round >= 64 && encrypted[^1] <= round - 32)
            {
                return k[..32];
            }
        }
    }
}
