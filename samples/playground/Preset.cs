namespace SmartPdf.Playground;

/// <summary>A sample document that ships inside the app, so that the playground works offline.</summary>
internal sealed record Preset(string Id, string Name)
{
    internal static IReadOnlyList<Preset> All { get; } =
    [
        new("hello-world", "Hello World"),
        new("invoice", "2-Page Invoice"),
        new("executive-report", "Q4 Executive Report"),
        new("acroform", "AcroForm"),
        new("letterhead", "Watermarked Letterhead"),
    ];

    internal string ReadJson()
    {
        using var stream = typeof(Preset).Assembly.GetManifestResourceStream(Id + ".json")
            ?? throw new InvalidOperationException($"The embedded preset {Id} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
