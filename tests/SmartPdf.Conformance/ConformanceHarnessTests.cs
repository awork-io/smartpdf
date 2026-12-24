using Xunit;

namespace SmartPdf.Conformance;

public sealed class ConformanceHarnessTests
{
    [Fact]
    public void RequiredValidators_ArePresentWhenEnforced()
    {
        if (!ValidatorToolchain.RequireValidators)
        {
            return;
        }

        Assert.NotNull(ValidatorToolchain.FindTool("qpdf"));
        Assert.NotNull(ValidatorToolchain.FindTool("verapdf"));
        Assert.NotNull(ValidatorToolchain.FindTool("pdftotext"));
        Assert.NotNull(ValidatorToolchain.FindTool("mutool"));
    }
}
