# COS-002: AES-256 Encryption (PDF 2.0, Revision 6)

- **Status:** verified
- **Milestone:** M5
- **Dependencies:** COS-001
- **Normative References:** ISO 32000-2 §7.6 (standard security handler, algorithms 1.A, 2.B, 8, 9, 10; Table 22); FIPS 197; FIPS 180-4; NIST SP 800-38A

## Summary

Password encryption of PDF 2.0 files with the standard security handler, `V = 5`, `R = 6`, AES-256. All cryptography is managed C#, so it behaves the same on Blazor WebAssembly. `PdfEncryption` holds the settings and `CosEncryptionTransform` applies them through the writer's per-object transform.

## Requirements

- **COS-002/R1** *(unit)*: `Cos` shall implement AES-128/256 encryption (single block, CBC, CBC with PKCS#7 padding), SHA-384 and SHA-512 in managed code, matching the FIPS 197, SP 800-38A and FIPS 180-4 vectors, without referencing platform cryptography.
- **COS-002/R2** *(unit)*: Key handling shall follow revision 6: hardened password hash, `/U`, `/UE`, `/O`, `/OE`, encrypted `/Perms`, and a `StdCF` crypt filter with `/AESV3` for strings and streams. Secrets, salts and IVs shall derive from the caller's seed, so the same seed, settings and content give byte-identical output.
- **COS-002/R3** *(unit)*: The transform shall encrypt every string and stream in indirect objects, except the encryption dictionary and, when `EncryptMetadata` is `false`, `/Metadata` streams. The writer shall add `/Encrypt` to the trailer, require PDF 2.0, and refuse updates that would mix encrypted and unencrypted objects.
- **COS-002/R4** *(unit, validator:qpdf)*: Encrypted files shall pass `qpdf --check` with the user and the owner password without warnings, `qpdf --decrypt` shall recover the exact content, and a wrong password shall fail.
- **COS-002/R5** *(validator:qpdf)*: `qpdf` shall report `R = 6`, `V = 5`, AES-256 and exactly the configured permissions.

## Seed

Core reads no random generator (deterministic output) and references no platform cryptography (WASM). The host therefore passes `PdfEncryption.Seed`: at least 32 random bytes, new for each document and kept secret. A guessable seed lets an attacker test passwords without the slow password hash. A reused seed repeats salts, but different passwords still get different file keys, and different data still gets different IVs.

## Behavior Notes

- Without an owner password, one is derived from the seed and is unknown, so the permissions apply to everyone.
- PDF 2.0 requires the accessibility permission bit, so it is always set.
- Permissions are a request to the reader. Anyone who can open the file can technically ignore them.
- Equal strings within one object give equal ciphertext.
- An incremental update of an encrypted file uses the same transform instance.

## Non-Goals

- Decrypting or reading existing files.
- Passwords are not SASLprep-normalized; pass non-ASCII passwords in NFKC form.
- Constant-time AES. The cipher runs while the document is created, not as a service that answers attackers.
- Public-key security handlers, RC4, AES-128 file encryption, and revisions before 6.
- PDF/A forbids encryption; rejecting that combination belongs to `Conformance`.
