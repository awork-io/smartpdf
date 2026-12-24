namespace SmartPdf.Tests;

/// <summary>
/// Links a test method to a numbered specification requirement ID in <c>docs/specs/</c>.
/// Compiled into each test assembly that tags tests (see <c>SmartPdf.Conformance.csproj</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
internal sealed class SpecAttribute(string requirementId) : Attribute
{
    /// <summary>
    /// Gets the specification requirement identifier (for example, <c>COS-001/R1</c>).
    /// </summary>
    public string RequirementId { get; } = requirementId;
}
