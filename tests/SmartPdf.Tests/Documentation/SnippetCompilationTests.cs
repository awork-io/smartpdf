using System.Diagnostics;
using System.Text.RegularExpressions;
using Xunit;

namespace SmartPdf.Tests.Documentation;

/// <summary>
/// Compiles every C# block of the README and the agent skill against the built libraries. Each block gets only the
/// <c>using</c> directives it shows itself.
/// </summary>
public sealed partial class SnippetCompilationTests
{
    private static readonly string[] Documents =
        ["README.md", "skills/smartpdf/SKILL.md", "skills/smartpdf/references/recipes.md"];

    // What a block may use without declaring it: the input of the reader's own program.
    private static readonly (string Name, string Type)[] Inputs =
        [("doc", "SmartPdf.Core.Model.PdfDocument"), ("svgXml", "string")];

    [Fact]
    [Spec("DOC-004/R5")]
    public void CSharpBlocks_Compile()
    {
        var directory = Directory.CreateTempSubdirectory("smartpdf-snippets-");
        try
        {
            var count = 0;
            foreach (var document in Documents)
            {
                var markdown = File.ReadAllText(Path.Combine(RepositoryLayout.Root, document));
                var blocks = CSharpBlock().Matches(markdown);
                Assert.NotEmpty(blocks);
                for (var i = 0; i < blocks.Count; i++, count++)
                {
                    var name = $"{Path.GetFileNameWithoutExtension(document)}_{i + 1}";
                    File.WriteAllText(Path.Combine(directory.FullName, name + ".cs"), Source(name, blocks[i].Groups[1].Value));
                }
            }

            var project = Path.Combine(directory.FullName, "Snippets.csproj");
            File.WriteAllText(project, Project());
            var (exit, output) = Build(project);

            Assert.True(exit == 0, $"{count} snippets did not compile:\n{output}");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static string Source(string name, string block)
    {
        var lines = block.Split('\n').Select(static line => line.TrimEnd('\r')).ToList();
        var usings = string.Join('\n', lines.Where(static line => UsingDirective().IsMatch(line)));
        var body = string.Join('\n', lines.Where(static line => !UsingDirective().IsMatch(line)));
        var parameters = string.Join(", ", Inputs
            .Where(input => !body.Contains($"var {input.Name} =", StringComparison.Ordinal))
            .Select(static input => $"{input.Type} {input.Name}"));
        return $"{usings}\n\ninternal static class {name}\n{{\n    internal static void Run({parameters})\n    {{\n{body}\n    }}\n}}\n";
    }

    private static string Project()
    {
        // The libraries, and the package that the signature recipes need.
        var references = string.Concat(Directory.GetFiles(AppContext.BaseDirectory, "SmartPdf*.dll")
            .Where(static path => !Path.GetFileName(path).Contains("Tests", StringComparison.Ordinal)
                && !Path.GetFileName(path).Contains("Conformance", StringComparison.Ordinal))
            .Append(Path.Combine(AppContext.BaseDirectory, "System.Security.Cryptography.Pkcs.dll"))
            .Select(static path => $"<Reference Include=\"{Path.GetFileNameWithoutExtension(path)}\" HintPath=\"{path}\" />"));

        return $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
              <ItemGroup>{references}</ItemGroup>
            </Project>
            """;
    }

    private static (int Exit, string Output) Build(string project)
    {
        var start = new ProcessStartInfo(
            Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            ["build", project, "--nologo", "--disable-build-servers"])
        {
            WorkingDirectory = Path.GetDirectoryName(project)!,
            RedirectStandardOutput = true,
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, string.Join('\n', output.Split('\n').Where(static line => line.Contains("error", StringComparison.Ordinal)).Distinct()));
    }

    [GeneratedRegex(@"^```csharp\r?\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex CSharpBlock();

    [GeneratedRegex(@"^using [A-Za-z0-9_.]+;$")]
    private static partial Regex UsingDirective();
}
