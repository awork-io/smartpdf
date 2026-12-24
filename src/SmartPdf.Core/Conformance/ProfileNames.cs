namespace SmartPdf.Core.Conformance;

/// <summary>Names of profiles for messages.</summary>
internal static class ProfileNames
{
    /// <summary>Returns the names of the profiles, for example <c>PDF/A-3b and PDF/UA-1</c>.</summary>
    internal static string Of(ConformanceProfile profile) => string.Join(" and ", Enum.GetValues<ConformanceProfile>()
        .Where(value => value != ConformanceProfile.None && profile.HasFlag(value))
        .Select(static value => value switch
        {
            ConformanceProfile.PdfA2b => "PDF/A-2b",
            ConformanceProfile.PdfA3b => "PDF/A-3b",
            ConformanceProfile.PdfA4 => "PDF/A-4",
            ConformanceProfile.PdfUA1 => "PDF/UA-1",
            _ => "PDF/UA-2",
        }));
}
