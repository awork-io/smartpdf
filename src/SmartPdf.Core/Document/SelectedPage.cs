namespace SmartPdf.Core.Document;

/// <summary>A page of a source, by its 0-based index.</summary>
internal readonly record struct SelectedPage(SourceDocument Source, int Index);
