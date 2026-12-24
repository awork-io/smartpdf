using System.Text.RegularExpressions;
using Xunit;

namespace SmartPdf.Tests;

public sealed partial class SourceLayoutTests
{
    [Fact]
    public void EverySourceFile_HoldsOneTopLevelTypeNamedLikeTheFile()
    {
        var source = Path.Combine(RepositoryLayout.Root, "src");
        var separator = Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{separator}obj{separator}", StringComparison.Ordinal)
                && !file.Contains($"{separator}bin{separator}", StringComparison.Ordinal))
            .ToArray();

        var violations = new List<string>();
        foreach (var file in files)
        {
            // With file-scoped namespaces, top-level declarations are the ones without indentation.
            var types = TopLevelType().Matches(File.ReadAllText(file))
                .Select(static m => m.Groups["name"].Value + (m.Groups["generic"].Success ? "{T}" : string.Empty))
                .ToArray();

            if (types.Length != 1 || types[0] != Path.GetFileNameWithoutExtension(file))
            {
                violations.Add($"{Path.GetRelativePath(source, file)}: {string.Join(", ", types)}");
            }
        }

        Assert.NotEmpty(files);
        Assert.Empty(violations);
    }

    [GeneratedRegex(
        @"^(?:(?:public|internal|file|sealed|abstract|static|readonly|partial|ref|unsafe)\s+)*(?:record\s+(?:class|struct)|record|class|struct|interface|enum|delegate\s+[\w<>\[\]?]+)\s+(?<name>\w+)(?<generic><)?",
        RegexOptions.Multiline)]
    private static partial Regex TopLevelType();
}
