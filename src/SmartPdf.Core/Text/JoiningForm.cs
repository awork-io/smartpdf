namespace SmartPdf.Core.Text;

/// <summary>The positional form of a letter in a cursive script; it selects the GSUB feature of the same name.</summary>
internal enum JoiningForm
{
    /// <summary>The character has no form.</summary>
    None,

    /// <summary>Joined to neither neighbour (<c>isol</c>).</summary>
    Isolated,

    /// <summary>Joined to the next letter (<c>init</c>).</summary>
    Initial,

    /// <summary>Joined to both neighbours (<c>medi</c>).</summary>
    Medial,

    /// <summary>Joined to the previous letter (<c>fina</c>).</summary>
    Final,
}
