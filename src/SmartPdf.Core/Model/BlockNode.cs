using System.Text.Json.Serialization;

namespace SmartPdf.Core.Model;

/// <summary>
/// A node that is stacked vertically in a section or container.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Heading), "heading")]
[JsonDerivedType(typeof(Paragraph), "paragraph")]
[JsonDerivedType(typeof(Row), "row")]
[JsonDerivedType(typeof(Column), "column")]
[JsonDerivedType(typeof(Box), "box")]
[JsonDerivedType(typeof(Spacer), "spacer")]
[JsonDerivedType(typeof(Divider), "divider")]
[JsonDerivedType(typeof(Image), "image")]
[JsonDerivedType(typeof(Table), "table")]
[JsonDerivedType(typeof(List), "list")]
[JsonDerivedType(typeof(TextField), "textField")]
[JsonDerivedType(typeof(CheckBox), "checkBox")]
[JsonDerivedType(typeof(Dropdown), "dropdown")]
[JsonDerivedType(typeof(PageBreak), "pageBreak")]
[JsonDerivedType(typeof(Positioned), "positioned")]
[JsonDerivedType(typeof(LayerStack), "stack")]
public abstract record BlockNode
{
    private protected BlockNode()
    {
    }

    /// <summary>A name that links in the document can lead to with <see cref="Link.TargetId"/>. It is unique.</summary>
    public string? Id { get; init; }

    /// <summary>Do not split this block across pages.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeepTogether { get; init; }

    /// <summary>Keep this block on the same page as the next one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool KeepWithNext { get; init; }

    /// <summary>Start a new page before this block.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool BreakBefore { get; init; }
}
