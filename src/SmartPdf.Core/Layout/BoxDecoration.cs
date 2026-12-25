using SmartPdf.Core.Model;

namespace SmartPdf.Core.Layout;

/// <summary>What is painted behind and around a box.</summary>
internal sealed record BoxDecoration(Color? Background, Color BorderColor, double BorderWidth, double CornerRadius)
{
    /// <summary>Whether the content is painted only inside the border.</summary>
    internal bool Clip { get; init; }

    internal static BoxDecoration None { get; } = new(Background: null, BorderColor: default, BorderWidth: 0, CornerRadius: 0);
}
