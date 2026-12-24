namespace SmartPdf.Core.Content;

/// <summary>
/// A color in one of the device color spaces. Components are between 0 and 1. The default value is black.
/// </summary>
internal readonly record struct ContentColor
{
    private ContentColor(ContentColorSpace space, double first, double second = 0, double third = 0, double fourth = 0)
    {
        Space = space;
        First = first;
        Second = second;
        Third = third;
        Fourth = fourth;
    }

    /// <summary>Gets the color space, which decides how many components are used.</summary>
    internal ContentColorSpace Space { get; }

    /// <summary>Gets gray, red or cyan.</summary>
    internal double First { get; }

    /// <summary>Gets green or magenta.</summary>
    internal double Second { get; }

    /// <summary>Gets blue or yellow.</summary>
    internal double Third { get; }

    /// <summary>Gets black (CMYK only).</summary>
    internal double Fourth { get; }

    /// <summary>A gray level.</summary>
    /// <param name="level">0 is black, 1 is white.</param>
    internal static ContentColor Gray(double level) => new(ContentColorSpace.Gray, Component(level, nameof(level)));

    /// <summary>An sRGB color.</summary>
    /// <param name="red">Red.</param>
    /// <param name="green">Green.</param>
    /// <param name="blue">Blue.</param>
    internal static ContentColor Rgb(double red, double green, double blue) => new(
        ContentColorSpace.Rgb, Component(red, nameof(red)), Component(green, nameof(green)), Component(blue, nameof(blue)));

    /// <summary>A CMYK color.</summary>
    /// <param name="cyan">Cyan.</param>
    /// <param name="magenta">Magenta.</param>
    /// <param name="yellow">Yellow.</param>
    /// <param name="black">Black.</param>
    internal static ContentColor Cmyk(double cyan, double magenta, double yellow, double black) => new(
        ContentColorSpace.Cmyk,
        Component(cyan, nameof(cyan)),
        Component(magenta, nameof(magenta)),
        Component(yellow, nameof(yellow)),
        Component(black, nameof(black)));

    // Written so that NaN is rejected too.
    private static double Component(double value, string name) => value is >= 0 and <= 1
        ? value
        : throw new ArgumentOutOfRangeException(name, value, "A color component is between 0 and 1.");
}
