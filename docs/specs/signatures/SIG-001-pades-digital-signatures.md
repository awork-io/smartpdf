# SIG-001: PAdES Digital Signatures

- **Status:** verified
- **Milestone:** M6
- **Dependencies:** COS-001
- **Normative References:** ISO 32000-1 §7.5.6 (incremental updates), §12.7 (interactive forms), §12.8 (digital signatures); ETSI EN 319 142-1 V1.2.1 §5.6, §6.3 (PAdES baseline); ETSI EN 319 122-1 §5.2.2.3 (signing-certificate-v2); RFC 5035, RFC 5652

## Summary

`PdfSigner` in the `SmartPdf.Signatures` package adds an invisible PAdES B-B signature to a finished `CosRevision`. It appends an incremental update, so the signed revision stays byte for byte unchanged. It is a separate package because `System.Security.Cryptography.Pkcs` does not run on `browser-wasm`.

## Requirements

- **SIG-001/R1** *(unit)*: `PdfSigner.Sign` shall sign a `CosRevision` with an RSA or ECDSA certificate that has its private key, in one incremental update. `/ByteRange [0 a b c]` shall cover the whole file except the `/Contents` hex string, including its `<` and `>`. `/Contents` shall hold a detached CMS `SignedData` with `/SubFilter /ETSI.CAdES.detached`, SHA-256, the signing certificate, the `content-type`, `message-digest` and `signing-certificate-v2` attributes, and no `signing-time` attribute.
- **SIG-001/R2** *(unit, validator:verapdf)*: `SignatureOptions` shall set the field name, `/M` (UTC), `/Reason`, `/Location`, `/ContactInfo`, the reserved signature size and extra chain certificates. The signature shall have one invisible widget (`/FT /Sig`, `/F 132`, empty `/Rect`) on the first page, listed in `/AcroForm /Fields` with `/SigFlags 3`. Existing fields, annotations and form entries shall be kept. A PDF 1.7 file shall declare the `/ESIC` extension (`ExtensionLevel 2`). A signed PDF/A-2b document shall still pass veraPDF `2b`.
- **SIG-001/R3** *(unit)*: `SignedCms.CheckSignature(verifySignatureOnly: true)` shall succeed over the two `/ByteRange` slices and fail when any single byte in them changes.
- **SIG-001/R4** *(validator:qpdf, validator:pdfsig)*: A signed PDF shall pass `qpdf --check` without warnings, and Poppler's `pdfsig -nocert` shall report `Signature is Valid.` for the whole document.

## Behaviour

| Option | Default | Result |
|---|---|---|
| `SigningTime` | required | `/M`, converted to UTC. The library never reads the clock. |
| `FieldName` | first free `Signature1`, `Signature2`, … | `/T`. A name in use or with a `.` is rejected. |
| `Reason`, `Location`, `ContactInfo` | absent | Text strings in the signature dictionary. |
| `ReservedSignatureBytes` | 8192 | Room for the CMS. Signing fails if the CMS is larger. |
| `CertificateChain` | empty | Added to `SignedData.certificates` next to the signing certificate. |

- PDF 2.0 defines the subfilter itself, so it gets no extension entry.
- A signed revision can be signed again. Earlier signatures stay valid for their revision.
- RSA signatures (PKCS#1 v1.5) are deterministic for identical inputs. ECDSA signatures are random by design.
- Misuse throws: a certificate without a usable private key, an encrypted revision, a bad field name, or too little reserved space.

## Non-Goals

- Signing encrypted files.
- Visible signature appearances.
- PAdES B-T, B-LT and B-LTA: timestamps, DSS and revocation data.
- Certification signatures (`DocMDP`) and field locking.
- Keeping PDF/UA conformance: the widget is not added to the structure tree.
- Signing PDF files that SmartPdf did not write.
