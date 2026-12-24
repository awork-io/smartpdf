using SmartPdf.Core.Cos;

namespace SmartPdf.Core.Document;

/// <summary>
/// The sRGB output intent PDF/A needs for device colours (ISO 19005-2 §6.2.3). The bundled ICC v2
/// profile is CC0 (see <c>NOTICE</c>).
/// </summary>
internal static class OutputIntent
{
    private const string ProfileResource = "SmartPdf.Core.Document.sRGB.icc";

    internal static CosIndirectReference Write(CosWriter writer)
    {
        var profile = new CosStream(Profile(), CosStreamCompression.Flate);
        profile.Dictionary["N"] = new CosInteger(3);

        return writer.WriteObject(new CosDictionary
        {
            ["Type"] = new CosName("OutputIntent"),
            ["S"] = new CosName("GTS_PDFA1"),
            ["OutputConditionIdentifier"] = CosString.FromText("sRGB IEC61966-2.1"),
            ["Info"] = CosString.FromText("sRGB IEC61966-2.1"),
            ["DestOutputProfile"] = writer.WriteObject(profile),
        });
    }

    private static byte[] Profile()
    {
        using var resource = typeof(OutputIntent).Assembly.GetManifestResourceStream(ProfileResource)
            ?? throw new InvalidOperationException($"The embedded resource {ProfileResource} is missing.");
        var profile = new byte[resource.Length];
        resource.ReadExactly(profile);
        return profile;
    }
}
