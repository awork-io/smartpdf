using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>The XMP values of the conformance levels.</summary>
internal static class FacturXLevels
{
    /// <summary>The value of <c>fx:ConformanceLevel</c>, or <c>null</c> for an unknown level.</summary>
    internal static string? Name(FacturXConformanceLevel level) => level switch
    {
        FacturXConformanceLevel.Minimum => "MINIMUM",
        FacturXConformanceLevel.BasicWL => "BASIC WL",
        FacturXConformanceLevel.Basic => "BASIC",
        FacturXConformanceLevel.EN16931 => "EN 16931",
        FacturXConformanceLevel.Extended => "EXTENDED",
        FacturXConformanceLevel.XRechnung => "XRECHNUNG",
        _ => null,
    };

    /// <summary>The level of an XMP value; spaces and case do not matter.</summary>
    internal static FacturXConformanceLevel? Parse(string? name)
    {
        var compact = name?.Replace(" ", string.Empty, StringComparison.Ordinal);
        foreach (var level in Enum.GetValues<FacturXConformanceLevel>())
        {
            if (string.Equals(compact, level.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return level;
            }
        }

        return null;
    }
}
