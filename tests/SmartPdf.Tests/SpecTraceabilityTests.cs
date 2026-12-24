using System.Reflection;
using System.Text.RegularExpressions;
using SmartPdf.Conformance;
using Xunit;

namespace SmartPdf.Tests;

public sealed partial class SpecTraceabilityTests
{
    private static readonly IReadOnlyList<Requirement> Requirements = LoadRequirements();

    private static readonly IReadOnlyList<Coverage> TestsCoverage = LoadCoverage(typeof(SpecTraceabilityTests).Assembly);

    private static readonly IReadOnlyList<Coverage> ConformanceCoverage = LoadCoverage(typeof(ConformanceHarnessTests).Assembly);

    [Fact]
    public void SpecTags_ReferenceDefinedRequirements()
    {
        var defined = Requirements.Select(static r => r.Id).ToHashSet(StringComparer.Ordinal);

        var unknown = TestsCoverage.Concat(ConformanceCoverage)
            .Where(c => !defined.Contains(c.RequirementId))
            .Select(static c => $"{c.Test} references unknown requirement {c.RequirementId}");

        Assert.Empty(unknown);
    }

    [Fact]
    public void ImplementedAndVerifiedRequirements_HaveCoveringTests()
    {
        var covered = TestsCoverage.Concat(ConformanceCoverage)
            .Select(static c => c.RequirementId)
            .ToHashSet(StringComparer.Ordinal);

        var uncovered = Requirements
            .Where(r => r.Status is "implemented" or "verified" && !covered.Contains(r.Id))
            .Select(static r => $"{r.Id} is {r.Status} but has no [Spec] test");

        Assert.Empty(uncovered);
    }

    [Fact]
    public void VerifiedValidatorRequirements_HaveConformanceTests()
    {
        var covered = ConformanceCoverage.Select(static c => c.RequirementId).ToHashSet(StringComparer.Ordinal);

        var uncovered = Requirements
            .Where(r => r.Status == "verified" && r.NeedsValidator && !covered.Contains(r.Id))
            .Select(static r => $"{r.Id} declares a validator but has no [Spec] test in SmartPdf.Conformance");

        Assert.Empty(uncovered);
    }

    private static List<Requirement> LoadRequirements()
    {
        var specs = Path.Combine(RepositoryLayout.Root, "docs", "specs");
        var requirements = new List<Requirement>();

        foreach (var file in Directory.EnumerateFiles(specs, "*.md", SearchOption.AllDirectories))
        {
            if (!SpecFileName().IsMatch(Path.GetFileName(file)))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            var status = StatusLine().Match(text);
            var matches = RequirementLine().Matches(text);

            // A spec the parser cannot read would silently drop out of the gate.
            Assert.True(status.Success, $"{file}: no '- **Status:** draft|accepted|implemented|verified' line.");
            Assert.True(matches.Count > 0, $"{file}: no requirement lines.");

            requirements.AddRange(matches.Select(m => new Requirement(
                m.Groups["id"].Value,
                status.Groups["status"].Value,
                m.Groups["methods"].Value.Contains("validator:", StringComparison.Ordinal))));
        }

        Assert.NotEmpty(requirements);
        return requirements;
    }

    private static List<Coverage> LoadCoverage(Assembly assembly)
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // Matched by name because each test assembly compiles its own copy of SpecAttribute.
        return
        [
            .. from type in assembly.GetTypes()
               from method in type.GetMethods(Flags)
               where method.IsDefined(typeof(FactAttribute), inherit: true)
               from attribute in method.GetCustomAttributesData()
               where attribute.AttributeType.Name == nameof(SpecAttribute)
               select new Coverage((string)attribute.ConstructorArguments[0].Value!, $"{type.FullName}.{method.Name}"),
        ];
    }

    [GeneratedRegex(@"^[A-Z]+-\d{3}-.+\.md$")]
    private static partial Regex SpecFileName();

    [GeneratedRegex(@"^- \*\*Status:\*\* (?<status>draft|accepted|implemented|verified)\s*$", RegexOptions.Multiline)]
    private static partial Regex StatusLine();

    [GeneratedRegex(@"^- \*\*(?<id>[A-Z]+-\d{3}/R\d+)\*\*(?: \*\((?<methods>[^)]*)\)\*)?:", RegexOptions.Multiline)]
    private static partial Regex RequirementLine();

    private sealed record Requirement(string Id, string Status, bool NeedsValidator);

    private sealed record Coverage(string RequirementId, string Test);
}
