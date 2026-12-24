using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using SmartPdf.Core.Cos;

namespace SmartPdf.Signatures;

/// <summary>Adds PAdES B-B signatures to finished PDF revisions.</summary>
public static class PdfSigner
{
    // Room for "[0 a b c]" with three ten-digit offsets.
    private const int ByteRangeWidth = 40;

    // Print and Locked.
    private const int WidgetFlags = 132;

    /// <summary>
    /// Signs a revision with an invisible signature in one incremental update.
    /// The bytes of <paramref name="revision"/> are kept unchanged.
    /// </summary>
    /// <param name="revision">The revision to sign. It may already be signed, but not encrypted.</param>
    /// <param name="certificate">An RSA or ECDSA certificate with its private key.</param>
    /// <param name="options">The signing time and optional details.</param>
    /// <returns>The signed revision.</returns>
    /// <exception cref="ArgumentException">
    /// The revision is encrypted or has no page, the certificate cannot sign, or the field name is invalid or in use.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">No room is reserved for the signature.</exception>
    /// <exception cref="InvalidOperationException">
    /// The signature is larger than <see cref="SignatureOptions.ReservedSignatureBytes"/>.
    /// </exception>
    public static CosRevision Sign(CosRevision revision, X509Certificate2 certificate, SignatureOptions options)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.ReservedSignatureBytes, 1, nameof(options));
        ThrowIfCannotSign(certificate);

        var reader = new PdfRevisionReader(revision);
        if (reader.Trailer.ContainsKey("Encrypt"))
        {
            throw new ArgumentException("Signing an encrypted PDF is not supported.", nameof(revision));
        }

        var catalogReference = (CosIndirectReference)reader.Trailer["Root"];
        var catalog = (CosDictionary)reader.Resolve(catalogReference);
        var (pageReference, page) = FirstPage(reader, catalog)
            ?? throw new ArgumentException("A document without pages cannot be signed.", nameof(revision));
        var (formReference, form) = AcroForm(reader, catalog);
        var fields = CopyArray(reader, form, "Fields");
        var name = FieldName(reader, fields, options);

        var writer = CosWriter.CreateIncrementalUpdate(revision);
        var signatureReference = writer.Reserve();
        var widgetReference = writer.Reserve();

        var byteRange = new CosPlaceholder(ByteRangeWidth);
        var contents = CosPlaceholder.HexString(options.ReservedSignatureBytes);
        writer.WriteObject(signatureReference, SignatureDictionary(options, byteRange, contents));
        writer.WriteObject(widgetReference, new CosDictionary
        {
            ["Type"] = new CosName("Annot"),
            ["Subtype"] = new CosName("Widget"),
            ["FT"] = new CosName("Sig"),
            ["T"] = name,
            ["V"] = signatureReference,
            ["F"] = new CosInteger(WidgetFlags),
            ["Rect"] = new CosArray { new CosInteger(0), new CosInteger(0), new CosInteger(0), new CosInteger(0) },
            ["P"] = pageReference,
        });

        var annotations = CopyArray(reader, page, "Annots");
        annotations.Add(widgetReference);
        page["Annots"] = annotations;
        writer.WriteObject(pageReference, page);

        fields.Add(widgetReference);
        form["Fields"] = fields;
        form["SigFlags"] = new CosInteger(3); // SignaturesExist and AppendOnly.

        var catalogChanged = DeclareExtension(reader, revision, catalog);
        if (formReference is null)
        {
            catalog["AcroForm"] = form;
            catalogChanged = true;
        }
        else
        {
            writer.WriteObject(formReference, form);
        }

        if (catalogChanged)
        {
            writer.WriteObject(catalogReference, catalog);
        }

        var signed = writer.Finish();
        PatchSignature(writer, signed, byteRange, contents, certificate, options);
        return signed;
    }

    private static void ThrowIfCannotSign(X509Certificate2 certificate)
    {
        using var rsa = certificate.GetRSAPublicKey();
        using var ecdsa = certificate.GetECDsaPublicKey();
        if (!certificate.HasPrivateKey || (rsa is null && ecdsa is null))
        {
            throw new ArgumentException("Signing needs an RSA or ECDSA certificate with its private key.", nameof(certificate));
        }
    }

    private static (CosIndirectReference Reference, CosDictionary Page)? FirstPage(PdfRevisionReader reader, CosDictionary catalog)
    {
        var node = catalog["Pages"];
        while (true)
        {
            var dictionary = (CosDictionary)reader.Resolve(node);
            if (!dictionary.TryGetValue("Kids", out var kids))
            {
                return ((CosIndirectReference)node, dictionary);
            }

            var children = (CosArray)reader.Resolve(kids);
            if (children.Count == 0)
            {
                return null;
            }

            node = children[0];
        }
    }

    // The reference is null when the form is, or will be, part of the catalog.
    private static (CosIndirectReference? Reference, CosDictionary Form) AcroForm(PdfRevisionReader reader, CosDictionary catalog) =>
        catalog.TryGetValue("AcroForm", out var value)
            ? (value as CosIndirectReference, (CosDictionary)reader.Resolve(value))
            : (null, new CosDictionary());

    private static CosArray CopyArray(PdfRevisionReader reader, CosDictionary owner, CosName key) =>
        owner.TryGetValue(key, out var value) ? new CosArray((CosArray)reader.Resolve(value)) : [];

    private static CosString FieldName(PdfRevisionReader reader, CosArray fields, SignatureOptions options)
    {
        var requested = options.FieldName;
        var used = fields
            .Select(field => (CosDictionary)reader.Resolve(field))
            .Select(field => field.TryGetValue("T", out var name) ? Convert.ToHexString(((CosString)name).Bytes.Span) : null)
            .ToHashSet(StringComparer.Ordinal);
        bool IsFree(CosString name) => !used.Contains(Convert.ToHexString(name.Bytes.Span));

        if (requested is null)
        {
            var number = 1;
            CosString candidate;
            do
            {
                candidate = CosString.FromText(string.Create(CultureInfo.InvariantCulture, $"Signature{number++}"));
            }
            while (!IsFree(candidate));

            return candidate;
        }

        if (requested.Length == 0 || requested.Contains('.'))
        {
            throw new ArgumentException("A field name cannot be empty or contain a period.", nameof(options));
        }

        var chosen = CosString.FromText(requested);
        return IsFree(chosen)
            ? chosen
            : throw new ArgumentException($"The document already has a field named '{requested}'.", nameof(options));
    }

    private static CosDictionary SignatureDictionary(SignatureOptions options, CosPlaceholder byteRange, CosPlaceholder contents)
    {
        var time = options.SigningTime.UtcDateTime;
        var signature = new CosDictionary
        {
            ["Type"] = new CosName("Sig"),
            ["Filter"] = new CosName("Adobe.PPKLite"),
            ["SubFilter"] = new CosName("ETSI.CAdES.detached"),
            ["ByteRange"] = byteRange,
            ["Contents"] = contents,
            ["M"] = new CosString(Encoding.ASCII.GetBytes(
                string.Create(CultureInfo.InvariantCulture, $"D:{time:yyyyMMddHHmmss}Z"))),
        };
        AddText("Reason", options.Reason);
        AddText("Location", options.Location);
        AddText("ContactInfo", options.ContactInfo);
        return signature;

        void AddText(CosName key, string? text)
        {
            if (text is not null)
            {
                signature[key] = CosString.FromText(text);
            }
        }
    }

    // PDF 1.7 predates ETSI.CAdES.detached and names it as an extension (ETSI EN 319 142-1 §5.6).
    private static bool DeclareExtension(PdfRevisionReader reader, CosRevision revision, CosDictionary catalog)
    {
        if (!revision.Bytes.Span.StartsWith("%PDF-1."u8))
        {
            return false;
        }

        var extensions = catalog.TryGetValue("Extensions", out var value)
            ? (CosDictionary)reader.Resolve(value)
            : new CosDictionary();
        if (extensions.ContainsKey("ESIC"))
        {
            return false;
        }

        extensions["ESIC"] = new CosDictionary { ["BaseVersion"] = new CosName("1.7"), ["ExtensionLevel"] = new CosInteger(2) };
        catalog["Extensions"] = extensions;
        return true;
    }

    private static void PatchSignature(
        CosWriter writer,
        CosRevision signed,
        CosPlaceholder byteRange,
        CosPlaceholder contents,
        X509Certificate2 certificate,
        SignatureOptions options)
    {
        var (start, length) = writer.GetPlaceholderRange(contents).GetOffsetAndLength(signed.Bytes.Length);
        var end = start + length;
        writer.Patch(byteRange, new CosArray
        {
            new CosInteger(0),
            new CosInteger(start),
            new CosInteger(end),
            new CosInteger(signed.Bytes.Length - end),
        });

        byte[] content = [.. signed.Bytes.Span[..start], .. signed.Bytes.Span[end..]];
        var cms = PadesSignature.Create(content, certificate, options.CertificateChain);
        if (cms.Length > options.ReservedSignatureBytes)
        {
            throw new InvalidOperationException(
                $"The signature needs {cms.Length} bytes. Raise {nameof(SignatureOptions.ReservedSignatureBytes)}.");
        }

        writer.Patch(contents, new CosString(cms));
    }
}
