namespace SmartPdf.Core.Model;

/// <summary>
/// Alternative text of an image, or the explicit statement that the image is decorative.
/// </summary>
public sealed record AltText
{
    private AltText(string? text) => Text = text;

    /// <summary>Gets the marker for images without meaning. They are tagged as artifacts.</summary>
    public static AltText Decorative { get; } = new((string?)null);

    /// <summary>The description, or <see langword="null"/> for decorative images.</summary>
    public string? Text { get; }

    /// <summary>Whether the image is decorative.</summary>
    public bool IsDecorative => Text is null;

    /// <summary>
    /// Creates alternative text from a description.
    /// </summary>
    /// <param name="text">What the image shows.</param>
    public static implicit operator AltText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new AltText(text);
    }
}
