using System.Diagnostics;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Json;
using SmartPdf.Core.Layout;

namespace SmartPdf.Playground;

/// <summary>One render of the editor's JSON: the result and what the header needs to show about it.</summary>
internal sealed record Rendering(RenderResult Result, string? Title, IReadOnlyList<ConformanceProfile> Profiles, TimeSpan Duration)
{
    internal static Rendering Create(string json)
    {
        var watch = Stopwatch.StartNew();

        // Reading separately gives the title and the requested profiles. Invalid JSON has neither; RenderJson then
        // only reports the problem.
        if (SmartPdfJson.TryFromJson(json, out var document, out _))
        {
            var result = Pdf.Render(document);
            return new Rendering(result, document.Title, [.. document.Conformance], watch.Elapsed);
        }

        return new Rendering(Pdf.RenderJson(json), null, [], watch.Elapsed);
    }
}
