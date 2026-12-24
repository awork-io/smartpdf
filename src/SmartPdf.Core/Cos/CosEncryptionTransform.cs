using System.Buffers.Binary;

namespace SmartPdf.Core.Cos;

/// <summary>
/// Encrypts strings and streams with AES-256 (PDF 2.0 standard security handler, revision 6) while a
/// <see cref="CosWriter"/> writes them. The instance is immutable.
/// </summary>
public sealed class CosEncryptionTransform : ICosObjectTransform
{
    private const int MinSeedLength = 32;

    // Bits 7-8 and 13-32 are reserved and set. Bit 10 (accessibility) must be set in PDF 2.0.
    private const int FixedPermissionBits = unchecked((int)0xFFFFF0C0) | (int)PdfPermissions.Accessibility;

    private readonly AesCipher _cipher;
    private readonly byte[] _ivKey;
    private readonly bool _encryptMetadata;
    private readonly int _permissions;
    private readonly byte[] _u;
    private readonly byte[] _ue;
    private readonly byte[] _o;
    private readonly byte[] _oe;
    private readonly byte[] _perms;

    /// <summary>Derives the file key and the password entries.</summary>
    /// <param name="encryption">Passwords, permissions and seed.</param>
    /// <exception cref="ArgumentException">The seed is shorter than 32 bytes.</exception>
    public CosEncryptionTransform(PdfEncryption encryption)
    {
        ArgumentNullException.ThrowIfNull(encryption);
        ArgumentNullException.ThrowIfNull(encryption.UserPassword);
        if (encryption.Seed.Length < MinSeedLength)
        {
            throw new ArgumentException($"The seed needs at least {MinSeedLength} bytes.", nameof(encryption));
        }

        var user = Revision6.EncodePassword(encryption.UserPassword);
        var owner = Revision6.EncodePassword(encryption.OwnerPassword ?? string.Empty);

        // The passwords are part of the secret, so a reused seed does not share a key between passwords.
        var secret = Sha512.Hash(
            (byte[])[.. Length(encryption.Seed.Length), .. encryption.Seed.Span,
                .. Length(user.Length), .. user, .. Length(owner.Length), .. owner]);
        if (owner.Length == 0)
        {
            owner = Derive(secret, "owner"u8);
        }

        var fileKey = Derive(secret, "file key"u8);
        var salts = Derive(secret, "salts"u8);
        _cipher = new AesCipher(fileKey);
        _ivKey = Derive(secret, "iv"u8);
        _encryptMetadata = encryption.EncryptMetadata;
        _permissions = FixedPermissionBits | (int)(encryption.Permissions & PdfPermissions.All);
        (_u, _ue) = Revision6.CreatePasswordEntry(user, salts.AsSpan(0, 8), salts.AsSpan(8, 8), [], fileKey);
        (_o, _oe) = Revision6.CreatePasswordEntry(owner, salts.AsSpan(16, 8), salts.AsSpan(24, 8), _u, fileKey);
        _perms = Revision6.CreatePerms(_permissions, _encryptMetadata, Derive(secret, "perms"u8), fileKey);
    }

    /// <inheritdoc/>
    public CosDictionary EncryptDictionary => new()
    {
        ["Filter"] = new CosName("Standard"),
        ["V"] = new CosInteger(5),
        ["R"] = new CosInteger(6),
        ["Length"] = new CosInteger(256),
        ["CF"] = new CosDictionary
        {
            ["StdCF"] = new CosDictionary
            {
                ["CFM"] = new CosName("AESV3"),
                ["AuthEvent"] = new CosName("DocOpen"),
                ["Length"] = new CosInteger(32),
            },
        },
        ["StmF"] = new CosName("StdCF"),
        ["StrF"] = new CosName("StdCF"),
        ["U"] = new CosString(_u, CosStringFormat.Hex),
        ["UE"] = new CosString(_ue, CosStringFormat.Hex),
        ["O"] = new CosString(_o, CosStringFormat.Hex),
        ["OE"] = new CosString(_oe, CosStringFormat.Hex),
        ["P"] = new CosInteger(_permissions),
        ["Perms"] = new CosString(_perms, CosStringFormat.Hex),
        ["EncryptMetadata"] = _encryptMetadata ? CosBoolean.True : CosBoolean.False,
    };

    /// <inheritdoc/>
    public ReadOnlyMemory<byte> TransformString(CosIndirectReference owner, ReadOnlyMemory<byte> value) =>
        Encrypt(owner, value.Span);

    /// <inheritdoc/>
    public ReadOnlyMemory<byte> TransformStreamData(
        CosIndirectReference owner,
        CosDictionary dictionary,
        ReadOnlyMemory<byte> encodedData)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        var isClearMetadata = !_encryptMetadata
            && dictionary.TryGetValue("Type", out var type)
            && type is CosName name
            && name.Equals("Metadata");
        return isClearMetadata ? encodedData : Encrypt(owner, encodedData.Span);
    }

    private static byte[] Length(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }

    private static byte[] Derive(ReadOnlySpan<byte> secret, ReadOnlySpan<byte> label) =>
        Sha256.Hash((byte[])[.. label, 0, .. secret]);

    // The IV depends on the object and on the plaintext. It needs no random source and never repeats for
    // different data, even when a seed is reused. Equal strings in one object give equal ciphertext.
    private byte[] Encrypt(CosIndirectReference owner, ReadOnlySpan<byte> data)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var iv = Sha256.Hash(
            (byte[])[.. _ivKey, .. Length(owner.ObjectNumber), .. Length(owner.Generation), .. Sha256.Hash(data)]);
        return _cipher.EncryptCbcPkcs7(iv.AsSpan(0, AesCipher.BlockSize), data);
    }
}
