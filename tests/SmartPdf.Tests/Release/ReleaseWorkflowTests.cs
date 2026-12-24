using System.Diagnostics;
using Xunit;

namespace SmartPdf.Tests.Release;

/// <summary>Runs the shell steps of <c>release.yml</c> the way GitHub does, with inputs passed as environment variables.</summary>
public sealed class ReleaseWorkflowTests
{
    private const string ResolveStep = "Resolve version";
    private const string BindStep = "Bind the release tag to this commit";

    private static readonly IReadOnlyDictionary<string, string> Steps =
        RunBlocks(File.ReadAllLines(Path.Combine(RepositoryLayout.Root, ".github", "workflows", "release.yml")));

    [Fact]
    public void Scripts_ContainNoExpressions()
    {
        Assert.NotEmpty(Steps);
        Assert.All(Steps.Values, static script => Assert.DoesNotContain("${{", script, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("workflow_dispatch", "0.1.0", "main", "0.1.0")]
    [InlineData("workflow_dispatch", "1.2.3-preview.1", "main", "1.2.3-preview.1")]
    [InlineData("push", "", "v2.0.0", "2.0.0")]
    public void Version_IsTakenFromTheInputOrTheTag(string eventName, string input, string refName, string expected)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var (exit, output) = Resolve(eventName, input, refName);

        Assert.Equal(0, exit);
        Assert.Equal($"version={expected}\n", output);
    }

    [Theory]
    [InlineData("workflow_dispatch", "1.2", "main")]
    [InlineData("workflow_dispatch", "v1.2.3", "main")]
    [InlineData("workflow_dispatch", "1.2.3; exit 0", "main")]
    [InlineData("workflow_dispatch", "1.2.3\nversion=9.9.9", "main")]
    [InlineData("workflow_dispatch", "$(echo 1.2.3)", "main")]
    [InlineData("push", "", "v1.2.3$(id)")]
    public void Version_ThatIsNotSemantic_IsRefused(string eventName, string input, string refName)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var (exit, output) = Resolve(eventName, input, refName);

        Assert.NotEqual(0, exit);
        Assert.Empty(output);
    }

    [Theory]
    [InlineData("push", "built", true)]
    [InlineData("push", "other", false)]
    [InlineData("push", "none", false)]
    [InlineData("workflow_dispatch", "built", true)]
    [InlineData("workflow_dispatch", "other", false)]
    [InlineData("workflow_dispatch", "none", true)]
    public void Tag_MustPointAtTheBuiltCommit(string eventName, string existingTag, bool passes)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var directory = Directory.CreateTempSubdirectory("smartpdf-release-");
        try
        {
            var origin = Path.Combine(directory.FullName, "origin.git");
            var work = Path.Combine(directory.FullName, "work");
            Git(directory.FullName, "init", "--quiet", "--bare", origin);
            Git(directory.FullName, "clone", "--quiet", origin, work);
            Git(work, "commit", "--quiet", "--allow-empty", "-m", "other");
            var other = Git(work, "rev-parse", "HEAD");
            Git(work, "commit", "--quiet", "--allow-empty", "-m", "built");
            var built = Git(work, "rev-parse", "HEAD");
            Git(work, "push", "--quiet", "origin", "HEAD:refs/heads/main");
            if (existingTag != "none")
            {
                Git(work, "tag", "-a", "v1.2.3", "-m", "release", existingTag == "built" ? built : other);
                Git(work, "push", "--quiet", "origin", "refs/tags/v1.2.3");
                Git(work, "tag", "--delete", "v1.2.3");
            }

            var (exit, _) = Bash(work, Steps[BindStep], new() { ["VERSION"] = "1.2.3", ["EVENT_NAME"] = eventName, ["GITHUB_SHA"] = built });

            Assert.Equal(passes, exit == 0);
            if (passes)
            {
                Assert.Equal(built, Git(origin, "rev-parse", "refs/tags/v1.2.3^{commit}"));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static (int Exit, string Output) Resolve(string eventName, string input, string refName)
    {
        var output = Path.GetTempFileName();
        try
        {
            var (exit, _) = Bash(
                RepositoryLayout.Root,
                Steps[ResolveStep],
                new() { ["EVENT_NAME"] = eventName, ["INPUT_VERSION"] = input, ["REF_NAME"] = refName, ["GITHUB_OUTPUT"] = output });
            return (exit, File.ReadAllText(output));
        }
        finally
        {
            File.Delete(output);
        }
    }

    private static string Git(string directory, params string[] arguments)
    {
        var (exit, output) = Run("git", directory, arguments, []);
        Assert.True(exit == 0, $"git {string.Join(' ', arguments)}: {output}");
        return output.Trim();
    }

    private static (int Exit, string Output) Bash(string directory, string script, Dictionary<string, string> environment) =>
        Run("bash", directory, ["--noprofile", "--norc", "-eo", "pipefail", "-c", script], environment);

    private static (int Exit, string Output) Run(string file, string directory, string[] arguments, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo(file, arguments)
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // Independent of the machine's git setup.
        start.Environment["GIT_CONFIG_GLOBAL"] = "/dev/null";
        start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        foreach (var role in new[] { "AUTHOR", "COMMITTER" })
        {
            start.Environment[$"GIT_{role}_NAME"] = "Test";
            start.Environment[$"GIT_{role}_EMAIL"] = "test@example.invalid";
        }

        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, process.ExitCode == 0 ? output : output + error.GetAwaiter().GetResult());
    }

    // The "run: |" block of every named step.
    private static Dictionary<string, string> RunBlocks(string[] lines)
    {
        var blocks = new Dictionary<string, string>(StringComparer.Ordinal);
        var name = string.Empty;
        for (var i = 0; i < lines.Length; i++)
        {
            var text = lines[i].TrimStart();
            if (text.StartsWith("- name: ", StringComparison.Ordinal))
            {
                name = text["- name: ".Length..];
            }
            else if (text == "run: |")
            {
                var indent = lines[i].Length - text.Length;
                var body = lines.Skip(i + 1)
                    .TakeWhile(line => line.Length == 0 || line.Length - line.TrimStart().Length > indent)
                    .Select(line => line.Length > indent + 2 ? line[(indent + 2)..] : string.Empty);
                blocks[name] = string.Join('\n', body) + "\n";
            }
        }

        return blocks;
    }
}
