namespace SmartPdf.Core.Cos;

/// <summary>
/// What a reader may do with an encrypted document opened with the user password (ISO 32000-2 Table 22).
/// The owner password lifts all restrictions. Readers enforce these flags; encryption itself does not.
/// The values are the bits of the <c>/P</c> entry.
/// </summary>
[Flags]
public enum PdfPermissions
{
    /// <summary>Nothing beyond viewing and accessibility.</summary>
    None = 0,

    /// <summary>Print, at low resolution unless <see cref="PrintHighResolution"/> is also set.</summary>
    Print = 1 << 2,

    /// <summary>Change the contents in ways not covered by the other flags.</summary>
    Modify = 1 << 3,

    /// <summary>Copy or extract text and graphics.</summary>
    Copy = 1 << 4,

    /// <summary>Add or change annotations. Readers also allow filling in form fields with this flag.</summary>
    Annotate = 1 << 5,

    /// <summary>Fill in existing form fields and sign.</summary>
    FillForms = 1 << 8,

    /// <summary>
    /// Extract content for accessibility. PDF 2.0 requires this bit, so it is always granted, with or
    /// without this flag.
    /// </summary>
    Accessibility = 1 << 9,

    /// <summary>Insert, rotate and delete pages, and create outlines and thumbnails.</summary>
    Assemble = 1 << 10,

    /// <summary>Print at full resolution. Has no effect without <see cref="Print"/>.</summary>
    PrintHighResolution = 1 << 11,

    /// <summary>Every permission.</summary>
    All = Print | Modify | Copy | Annotate | FillForms | Accessibility | Assemble | PrintHighResolution,
}
