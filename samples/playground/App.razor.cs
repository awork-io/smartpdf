using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using SmartPdf.Core.Diagnostics;

namespace SmartPdf.Playground;

public sealed partial class App : IAsyncDisposable
{
    private const int DebounceMilliseconds = 250;

    private enum OutputTab
    {
        Preview,
        Layout,
        Diagnostics,
    }

    private static readonly OutputTab[] Tabs = Enum.GetValues<OutputTab>();

    private IJSObjectReference? module;
    private Rendering? rendering;
    private OutputTab activeTab;
    private string presetId = "invoice";
    private string json = string.Empty;
    private string? pdfUrl;
    private string? formatError;
    private string? engineError;
    private bool busy;

    // Counts edits and render requests; a waiting render gives up when a newer one has arrived.
    private int version;

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    private int ProblemCount => rendering?.Result.Diagnostics.Count ?? 0;

    private bool CanDownload => pdfUrl is not null && rendering is { Result.Pdf.IsEmpty: false };

    private string FileName
    {
        get
        {
            var name = new string([.. (rendering?.Title ?? string.Empty).Select(static c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-')]);
            name = string.Join('-', name.Split('-', StringSplitOptions.RemoveEmptyEntries));
            return (name.Length == 0 ? "document" : name) + ".pdf";
        }
    }

    private string StatusClass
    {
        get
        {
            if (busy)
            {
                return "busy";
            }

            if (engineError is not null || rendering is { Result.Succeeded: false })
            {
                return "error";
            }

            return rendering?.Result.Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Warning) == true ? "warning" : "ok";
        }
    }

    private string Stats
    {
        get
        {
            const string prefix = "100% in-browser WASM";
            if (busy || rendering is null)
            {
                return prefix + " · rendering…";
            }

            if (rendering.Result.Pdf.IsEmpty)
            {
                return prefix + " · no PDF";
            }

            var pages = rendering.Result.Layout.Pages.Count;
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{prefix} · {pages} {(pages == 1 ? "page" : "pages")} · {rendering.Result.Pdf.Length / 1024.0:0} KB · {rendering.Duration.TotalMilliseconds:0} ms");
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        module = await Js.InvokeAsync<IJSObjectReference>("import", "./playground.js");
        await LoadPresetAsync(presetId);
    }

    public async ValueTask DisposeAsync()
    {
        if (module is not null)
        {
            await module.InvokeVoidAsync("revokePdfUrl");
            await module.DisposeAsync();
        }
    }

    private static string TabName(OutputTab tab) => tab switch
    {
        OutputTab.Preview => "PDF Preview",
        OutputTab.Layout => "Layout Inspector",
        _ => "Diagnostics",
    };

    private Task OnPresetChangedAsync(ChangeEventArgs change) => LoadPresetAsync((string)change.Value!);

    private Task LoadPresetAsync(string id)
    {
        presetId = id;
        json = Preset.All.Single(p => p.Id == id).ReadJson();
        formatError = null;
        return RenderAsync();
    }

    private async Task OnJsonChangedAsync(string value)
    {
        json = value;
        formatError = null;
        var mine = ++version;
        await Task.Delay(DebounceMilliseconds);
        if (mine == version)
        {
            await RenderAsync();
        }
    }

    private Task FormatJson()
    {
        try
        {
            json = JsonFormatter.Indent(json);
            formatError = null;
        }
        catch (JsonException exception)
        {
            formatError = string.Create(
                CultureInfo.InvariantCulture,
                $"Not valid JSON at line {exception.LineNumber + 1}, position {exception.BytePositionInLine + 1}.");
            return Task.CompletedTask;
        }

        return RenderAsync();
    }

    private async Task RenderAsync()
    {
        if (module is null)
        {
            return;
        }

        var mine = ++version;
        busy = true;
        StateHasChanged();

        // WebAssembly has one thread: give the browser a frame to paint before the render blocks it.
        await Task.Delay(16);
        if (mine != version)
        {
            return;
        }

        try
        {
            rendering = Rendering.Create(json);
            engineError = null;
        }
        catch (Exception exception)
        {
            // Shown in the output pane, so that a bug in the engine can be reported instead of ending the app.
            engineError = exception.ToString();
        }

        if (engineError is null && rendering is { Result.Pdf.IsEmpty: false })
        {
            pdfUrl = await module.InvokeAsync<string>("createPdfUrl", rendering.Result.Pdf.ToArray());
        }

        busy = false;
        StateHasChanged();
    }
}
