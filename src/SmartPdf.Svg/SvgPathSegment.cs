namespace SmartPdf.Svg;

/// <summary>One segment of a path, with absolute coordinates.</summary>
public readonly record struct SvgPathSegment
{
    internal SvgPathSegment(SvgPathVerb verb, SvgPoint end, SvgPoint control1 = default, SvgPoint control2 = default)
    {
        Verb = verb;
        End = end;
        Control1 = control1;
        Control2 = control2;
    }

    /// <summary>Gets what the segment does.</summary>
    public SvgPathVerb Verb { get; }

    /// <summary>Gets where the segment ends. For <see cref="SvgPathVerb.Close"/>, the start of the subpath.</summary>
    public SvgPoint End { get; }

    /// <summary>Gets the first control point of a <see cref="SvgPathVerb.CubicTo"/>.</summary>
    public SvgPoint Control1 { get; }

    /// <summary>Gets the second control point of a <see cref="SvgPathVerb.CubicTo"/>.</summary>
    public SvgPoint Control2 { get; }
}
