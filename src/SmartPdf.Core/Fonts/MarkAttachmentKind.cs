namespace SmartPdf.Core.Fonts;

/// <summary>What a mark attaches to. The values are the <c>GPOS</c> lookup types.</summary>
internal enum MarkAttachmentKind
{
    /// <summary>A base glyph.</summary>
    Base = 4,

    /// <summary>A component of a ligature.</summary>
    Ligature = 5,

    /// <summary>A preceding mark.</summary>
    Mark = 6,
}
