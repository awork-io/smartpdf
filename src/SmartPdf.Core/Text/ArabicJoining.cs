namespace SmartPdf.Core.Text;

/// <summary>Cursive joining of Arabic and related scripts, from the Unicode Joining_Type property.</summary>
/// <remarks>The extra forms of the Syriac letter Alaph are not handled.</remarks>
internal static class ArabicJoining
{
    /// <summary>Gets the form of every character of a run in logical order.</summary>
    internal static JoiningForm[] Forms(ReadOnlySpan<int> codePoints)
    {
        var forms = new JoiningForm[codePoints.Length];
        var previous = -1;
        var previousType = ArabicJoiningType.NonJoining;
        for (var i = 0; i < codePoints.Length; i++)
        {
            var type = TypeOf(codePoints[i]);

            // Transparent characters, such as vowel marks, do not interrupt joining.
            if (type == ArabicJoiningType.Transparent)
            {
                continue;
            }

            var joinsForward = previousType is ArabicJoiningType.DualJoining or ArabicJoiningType.LeftJoining or ArabicJoiningType.JoinCausing;
            var joinsBackward = type is ArabicJoiningType.DualJoining or ArabicJoiningType.RightJoining or ArabicJoiningType.JoinCausing;
            if (joinsForward && joinsBackward)
            {
                forms[previous] = forms[previous] == JoiningForm.Final ? JoiningForm.Medial : JoiningForm.Initial;
                forms[i] = JoiningForm.Final;
            }
            else
            {
                forms[i] = type == ArabicJoiningType.NonJoining ? JoiningForm.None : JoiningForm.Isolated;
            }

            previous = i;
            previousType = type;
        }

        // Tatweel and the zero width joiner make their neighbours join but have no forms of their own.
        for (var i = 0; i < codePoints.Length; i++)
        {
            if (TypeOf(codePoints[i]) == ArabicJoiningType.JoinCausing)
            {
                forms[i] = JoiningForm.None;
            }
        }

        return forms;
    }

    private static ArabicJoiningType TypeOf(int codePoint) => (ArabicJoiningType)ArabicJoiningTable.Lookup(codePoint);
}
