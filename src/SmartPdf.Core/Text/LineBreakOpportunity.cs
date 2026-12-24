namespace SmartPdf.Core.Text;

/// <summary>A place where a line may or must end.</summary>
/// <param name="Index">UTF-16 index of the first character of the next line.</param>
/// <param name="IsMandatory">Whether the line must end here: a hard line break or the end of the text.</param>
internal readonly record struct LineBreakOpportunity(int Index, bool IsMandatory);
