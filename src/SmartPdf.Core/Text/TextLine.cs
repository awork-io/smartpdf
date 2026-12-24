namespace SmartPdf.Core.Text;

/// <summary>One wrapped line.</summary>
/// <param name="Start">UTF-16 index of the line in the wrapped text.</param>
/// <param name="Run">The shaped line, without trailing white space or the hard line break.</param>
/// <param name="Width">Width of the run in points.</param>
internal sealed record TextLine(int Start, GlyphRun Run, double Width)
{
    internal string Text => Run.Text;
}
