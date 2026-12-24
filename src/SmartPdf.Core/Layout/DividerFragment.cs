using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>A horizontal rule.</summary>
internal sealed record DividerFragment : Fragment
{
    internal required Color Color { get; init; }
}
