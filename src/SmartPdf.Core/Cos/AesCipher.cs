using System.Buffers.Binary;
using System.Numerics;

namespace SmartPdf.Core.Cos;

/// <summary>
/// Managed AES-128/256 encryption (FIPS 197) in CBC mode, so core generation needs no platform crypto.
/// Only encryption is implemented. Table lookups are not constant-time.
/// </summary>
internal sealed class AesCipher
{
    internal const int BlockSize = 16;

    private static ReadOnlySpan<byte> SBox =>
    [
        0x63, 0x7c, 0x77, 0x7b, 0xf2, 0x6b, 0x6f, 0xc5, 0x30, 0x01, 0x67, 0x2b, 0xfe, 0xd7, 0xab, 0x76,
        0xca, 0x82, 0xc9, 0x7d, 0xfa, 0x59, 0x47, 0xf0, 0xad, 0xd4, 0xa2, 0xaf, 0x9c, 0xa4, 0x72, 0xc0,
        0xb7, 0xfd, 0x93, 0x26, 0x36, 0x3f, 0xf7, 0xcc, 0x34, 0xa5, 0xe5, 0xf1, 0x71, 0xd8, 0x31, 0x15,
        0x04, 0xc7, 0x23, 0xc3, 0x18, 0x96, 0x05, 0x9a, 0x07, 0x12, 0x80, 0xe2, 0xeb, 0x27, 0xb2, 0x75,
        0x09, 0x83, 0x2c, 0x1a, 0x1b, 0x6e, 0x5a, 0xa0, 0x52, 0x3b, 0xd6, 0xb3, 0x29, 0xe3, 0x2f, 0x84,
        0x53, 0xd1, 0x00, 0xed, 0x20, 0xfc, 0xb1, 0x5b, 0x6a, 0xcb, 0xbe, 0x39, 0x4a, 0x4c, 0x58, 0xcf,
        0xd0, 0xef, 0xaa, 0xfb, 0x43, 0x4d, 0x33, 0x85, 0x45, 0xf9, 0x02, 0x7f, 0x50, 0x3c, 0x9f, 0xa8,
        0x51, 0xa3, 0x40, 0x8f, 0x92, 0x9d, 0x38, 0xf5, 0xbc, 0xb6, 0xda, 0x21, 0x10, 0xff, 0xf3, 0xd2,
        0xcd, 0x0c, 0x13, 0xec, 0x5f, 0x97, 0x44, 0x17, 0xc4, 0xa7, 0x7e, 0x3d, 0x64, 0x5d, 0x19, 0x73,
        0x60, 0x81, 0x4f, 0xdc, 0x22, 0x2a, 0x90, 0x88, 0x46, 0xee, 0xb8, 0x14, 0xde, 0x5e, 0x0b, 0xdb,
        0xe0, 0x32, 0x3a, 0x0a, 0x49, 0x06, 0x24, 0x5c, 0xc2, 0xd3, 0xac, 0x62, 0x91, 0x95, 0xe4, 0x79,
        0xe7, 0xc8, 0x37, 0x6d, 0x8d, 0xd5, 0x4e, 0xa9, 0x6c, 0x56, 0xf4, 0xea, 0x65, 0x7a, 0xae, 0x08,
        0xba, 0x78, 0x25, 0x2e, 0x1c, 0xa6, 0xb4, 0xc6, 0xe8, 0xdd, 0x74, 0x1f, 0x4b, 0xbd, 0x8b, 0x8a,
        0x70, 0x3e, 0xb5, 0x66, 0x48, 0x03, 0xf6, 0x0e, 0x61, 0x35, 0x57, 0xb9, 0x86, 0xc1, 0x1d, 0x9e,
        0xe1, 0xf8, 0x98, 0x11, 0x69, 0xd9, 0x8e, 0x94, 0x9b, 0x1e, 0x87, 0xe9, 0xce, 0x55, 0x28, 0xdf,
        0x8c, 0xa1, 0x89, 0x0d, 0xbf, 0xe6, 0x42, 0x68, 0x41, 0x99, 0x2d, 0x0f, 0xb0, 0x54, 0xbb, 0x16,
    ];

    // SubBytes and MixColumns combined for the first row; the other rows are rotations of it.
    private static readonly uint[] MixTable = CreateMixTable();

    private readonly uint[] _roundKeys;

    /// <summary>Expands a 128-bit or 256-bit key.</summary>
    /// <param name="key">16 or 32 bytes.</param>
    internal AesCipher(ReadOnlySpan<byte> key)
    {
        if (key.Length is not (16 or 32))
        {
            throw new ArgumentException("An AES key has 16 or 32 bytes here.", nameof(key));
        }

        var keyWords = key.Length / 4;
        _roundKeys = new uint[4 * (keyWords + 7)];
        for (var i = 0; i < keyWords; i++)
        {
            _roundKeys[i] = BinaryPrimitives.ReadUInt32BigEndian(key[(i * 4)..]);
        }

        uint roundConstant = 1;
        for (var i = keyWords; i < _roundKeys.Length; i++)
        {
            var word = _roundKeys[i - 1];
            if (i % keyWords == 0)
            {
                word = SubWord(BitOperations.RotateLeft(word, 8)) ^ (roundConstant << 24);
                roundConstant = (byte)Double((byte)roundConstant);
            }
            else if (keyWords > 6 && i % keyWords == 4)
            {
                word = SubWord(word);
            }

            _roundKeys[i] = _roundKeys[i - keyWords] ^ word;
        }
    }

    /// <summary>Encrypts one block. This is also AES-ECB for a single block.</summary>
    /// <param name="input">16 bytes.</param>
    /// <param name="output">16 bytes. May be the same memory as <paramref name="input"/>.</param>
    internal void EncryptBlock(ReadOnlySpan<byte> input, Span<byte> output)
    {
        var keys = _roundKeys;
        var table = MixTable;
        var s0 = BinaryPrimitives.ReadUInt32BigEndian(input) ^ keys[0];
        var s1 = BinaryPrimitives.ReadUInt32BigEndian(input[4..]) ^ keys[1];
        var s2 = BinaryPrimitives.ReadUInt32BigEndian(input[8..]) ^ keys[2];
        var s3 = BinaryPrimitives.ReadUInt32BigEndian(input[12..]) ^ keys[3];

        var last = keys.Length - 4;
        for (var k = 4; k < last; k += 4)
        {
            var t0 = Mix(table, s0, s1, s2, s3) ^ keys[k];
            var t1 = Mix(table, s1, s2, s3, s0) ^ keys[k + 1];
            var t2 = Mix(table, s2, s3, s0, s1) ^ keys[k + 2];
            var t3 = Mix(table, s3, s0, s1, s2) ^ keys[k + 3];
            (s0, s1, s2, s3) = (t0, t1, t2, t3);
        }

        // The final round has no MixColumns.
        BinaryPrimitives.WriteUInt32BigEndian(output, Substitute(s0, s1, s2, s3) ^ keys[last]);
        BinaryPrimitives.WriteUInt32BigEndian(output[4..], Substitute(s1, s2, s3, s0) ^ keys[last + 1]);
        BinaryPrimitives.WriteUInt32BigEndian(output[8..], Substitute(s2, s3, s0, s1) ^ keys[last + 2]);
        BinaryPrimitives.WriteUInt32BigEndian(output[12..], Substitute(s3, s0, s1, s2) ^ keys[last + 3]);
    }

    /// <summary>Encrypts whole blocks in CBC mode without padding.</summary>
    /// <param name="iv">16 bytes.</param>
    /// <param name="plaintext">A multiple of 16 bytes.</param>
    /// <param name="output">At least as long as <paramref name="plaintext"/>.</param>
    internal void EncryptCbc(ReadOnlySpan<byte> iv, ReadOnlySpan<byte> plaintext, Span<byte> output)
    {
        if (iv.Length != BlockSize || plaintext.Length % BlockSize != 0)
        {
            throw new ArgumentException("CBC needs a 16-byte IV and whole blocks.");
        }

        Span<byte> block = stackalloc byte[BlockSize];
        var previous = iv;
        for (var offset = 0; offset < plaintext.Length; offset += BlockSize)
        {
            for (var i = 0; i < BlockSize; i++)
            {
                block[i] = (byte)(plaintext[offset + i] ^ previous[i]);
            }

            var encrypted = output.Slice(offset, BlockSize);
            EncryptBlock(block, encrypted);
            previous = encrypted;
        }
    }

    /// <summary>Returns the IV followed by the CBC ciphertext with PKCS#7 padding (ISO 32000-2 §7.6.3).</summary>
    /// <param name="iv">16 bytes.</param>
    /// <param name="plaintext">Data of any length.</param>
    internal byte[] EncryptCbcPkcs7(ReadOnlySpan<byte> iv, ReadOnlySpan<byte> plaintext)
    {
        var whole = plaintext.Length - (plaintext.Length % BlockSize);
        var result = new byte[BlockSize + whole + BlockSize];
        iv.CopyTo(result);
        var ciphertext = result.AsSpan(BlockSize);
        EncryptCbc(iv, plaintext[..whole], ciphertext);

        var rest = plaintext[whole..];
        Span<byte> padded = stackalloc byte[BlockSize];
        padded.Fill((byte)(BlockSize - rest.Length));
        rest.CopyTo(padded);
        EncryptCbc(whole == 0 ? iv : ciphertext.Slice(whole - BlockSize, BlockSize), padded, ciphertext[whole..]);
        return result;
    }

    private static uint[] CreateMixTable()
    {
        var table = new uint[256];
        for (var i = 0; i < table.Length; i++)
        {
            uint value = SBox[i];
            var doubled = Double((byte)value);
            table[i] = (doubled << 24) | (value << 16) | (value << 8) | (doubled ^ value);
        }

        return table;
    }

    // Multiplication by x in GF(2^8).
    private static uint Double(byte value) => (byte)((value << 1) ^ ((value >> 7) * 0x1B));

    private static uint Mix(uint[] table, uint a, uint b, uint c, uint d) =>
        table[a >> 24]
        ^ BitOperations.RotateRight(table[(byte)(b >> 16)], 8)
        ^ BitOperations.RotateRight(table[(byte)(c >> 8)], 16)
        ^ BitOperations.RotateRight(table[(byte)d], 24);

    private static uint Substitute(uint a, uint b, uint c, uint d)
    {
        var box = SBox;
        return ((uint)box[(int)(a >> 24)] << 24)
            | ((uint)box[(byte)(b >> 16)] << 16)
            | ((uint)box[(byte)(c >> 8)] << 8)
            | box[(byte)d];
    }

    private static uint SubWord(uint word) => Substitute(word, word, word, word);
}
