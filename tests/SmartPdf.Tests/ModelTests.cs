using SmartPdf.Core.Model;
using Xunit;

namespace SmartPdf.Tests;

public sealed class ModelTests
{
    [Fact]
    public void NodeList_UsesStructuralEquality()
    {
        NodeList<string> a = ["alpha", "beta"];
        NodeList<string> b = ["alpha", "beta"];
        NodeList<string> c = ["alpha", "gamma"];

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, c);
        Assert.True(a == b);
        Assert.True(a != c);
    }

    [Fact]
    public void Length_ConvertsPhysicalUnitsToPoints()
    {
        Assert.Equal(72.0, Length.In(1).Points, precision: 6);
        Assert.Equal(72.0, Length.Mm(25.4).Points, precision: 6);
        Assert.Equal(72.0, Length.Cm(2.54).Points, precision: 6);
        Assert.Equal(12.0, Length.Pt(12).Points, precision: 6);
    }
}
