using Xunit;

namespace SmartPdf.Conformance;

/// <summary>
/// Skips the test when an external validator is missing, unless <c>SMARTPDF_REQUIRE_VALIDATORS=true</c>,
/// in which case the test runs and fails.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ValidatorFactAttribute : FactAttribute
{
    public ValidatorFactAttribute(string tool)
    {
        if (!ValidatorToolchain.RequireValidators && ValidatorToolchain.FindTool(tool) is null)
        {
            Skip = $"'{tool}' is not on PATH. Run the suite in the validator image (tools/validators/Dockerfile).";
        }
    }
}
