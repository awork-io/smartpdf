namespace SmartPdf.Core.Layout;

/// <summary>Space around the four sides of a box, in points.</summary>
internal readonly record struct Spacing(double Top, double Right, double Bottom, double Left)
{
    internal double Horizontal => Left + Right;

    internal double Vertical => Top + Bottom;
}
