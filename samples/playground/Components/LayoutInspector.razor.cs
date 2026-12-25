using System.Globalization;
using Microsoft.AspNetCore.Components;
using SmartPdf.Core.Layout;

namespace SmartPdf.Playground.Components;

/// <summary>Draws the boxes of a <see cref="LayoutReport"/> page by page.</summary>
public sealed partial class LayoutInspector
{
    private LayoutReport? shown;
    private int pageIndex;
    private int? selected;

    /// <summary>The layout of the last render.</summary>
    [Parameter, EditorRequired]
    public LayoutReport Report { get; set; } = default!;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(shown, Report))
        {
            return;
        }

        shown = Report;
        pageIndex = Math.Clamp(pageIndex, 0, Math.Max(0, Report.Pages.Count - 1));
        selected = null;
    }

    private void Show(int index)
    {
        pageIndex = index;
        selected = null;
    }

    // SVG attributes need a decimal point whatever the culture.
    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Points(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Bounds(LayoutRect bounds) =>
        $"({Points(bounds.X)}, {Points(bounds.Y)}, {Points(bounds.Width)}, {Points(bounds.Height)})";

    private static string Font(ResolvedFont font) =>
        font.Family is null ? font.PostScriptName : $"{font.PostScriptName} ({font.Family})";

    private static string KindColor(string kind) => kind switch
    {
        "heading" => "#8b5cf6",
        "paragraph" => "#0ea5e9",
        "table" or "tableRow" or "tableCell" => "#10b981",
        "list" or "listItem" or "listBody" => "#14b8a6",
        "row" => "#f59e0b",
        "column" => "#d97706",
        "box" or "stack" => "#ec4899",
        "textField" or "checkBox" or "dropdown" => "#6366f1",
        "image" => "#84cc16",
        "positioned" => "#f97316",
        _ => "#64748b",
    };
}
