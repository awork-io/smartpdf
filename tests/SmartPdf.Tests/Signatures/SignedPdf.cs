using System.Formats.Asn1;
using System.Globalization;
using System.Security.Cryptography.Pkcs;
using System.Text.RegularExpressions;
using SmartPdf.Core.Cos;
using SmartPdf.Tests.Cos;

namespace SmartPdf.Tests.Signatures;

/// <summary>Reads one signature back out of the file text, without using the signer's own code.</summary>
internal sealed partial class SignedPdf
{
    private readonly byte[] _bytes;

    private SignedPdf(byte[] bytes, int before, int after, int length)
    {
        _bytes = bytes;
        ContentsStart = before;
        ContentsEnd = after;
        SignedEnd = after + length;
    }

    /// <summary>Gets the offset of the <c>&lt;</c> that opens <c>/Contents</c>.</summary>
    internal int ContentsStart { get; }

    /// <summary>Gets the offset after the <c>&gt;</c> that closes <c>/Contents</c>.</summary>
    internal int ContentsEnd { get; }

    /// <summary>Gets where the signed revision ends.</summary>
    internal int SignedEnd { get; }

    /// <summary>Gets the DER encoded CMS without the zero padding.</summary>
    internal byte[] Cms
    {
        get
        {
            var padded = Convert.FromHexString(CosText.Latin1(_bytes.AsMemory(ContentsStart + 1, ContentsEnd - ContentsStart - 2)));
            AsnDecoder.ReadEncodedValue(padded, AsnEncodingRules.DER, out _, out _, out var length);
            return padded[..length];
        }
    }

    internal static SignedPdf Read(CosRevision revision, int index = 0)
    {
        var bytes = revision.Bytes.ToArray();
        var match = ByteRange().Matches(CosText.Latin1(bytes))[index];
        int Number(int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        return new SignedPdf(bytes, Number(1), Number(2), Number(3));
    }

    /// <summary>Gets the two slices that <c>/ByteRange</c> names.</summary>
    internal byte[] SignedContent(byte[]? file = null)
    {
        file ??= _bytes;
        return [.. file.AsSpan(0, ContentsStart), .. file.AsSpan(ContentsEnd, SignedEnd - ContentsEnd)];
    }

    /// <summary>Decodes the CMS as a detached signature over <paramref name="content"/>.</summary>
    internal SignedCms Decode(byte[]? content = null)
    {
        var cms = new SignedCms(new ContentInfo(content ?? SignedContent()), detached: true);
        cms.Decode(Cms);
        return cms;
    }

    [GeneratedRegex(@"/ByteRange \[0 (\d+) (\d+) (\d+)\]")]
    private static partial Regex ByteRange();
}
