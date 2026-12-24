namespace SmartPdf.Core.Layout;

/// <summary>Why a box starts a new page.</summary>
public enum BreakReason
{
    /// <summary>The box does not start a page because of a break.</summary>
    None,

    /// <summary>The box is the first one of a later section.</summary>
    Section,

    /// <summary>The box did not fit the rest of the previous page.</summary>
    Overflow,

    /// <summary>The box started on an earlier page and continues here.</summary>
    Continued,

    /// <summary>The box asks for a new page.</summary>
    BreakBefore,

    /// <summary>The box must not be split and did not fit.</summary>
    KeepTogether,

    /// <summary>The box must stay with the one after it.</summary>
    KeepWithNext,
}
