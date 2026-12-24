using System.Diagnostics;

namespace SmartPdf.Conformance;

/// <summary>
/// Locates and invokes external CLI validators (test-only, never runtime dependencies).
/// </summary>
internal static class ValidatorToolchain
{
    internal static bool RequireValidators =>
        string.Equals(Environment.GetEnvironmentVariable("SMARTPDF_REQUIRE_VALIDATORS"), "true", StringComparison.OrdinalIgnoreCase);

    internal static string? FindTool(string executableName)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
        {
            return null;
        }

        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir, executableName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    internal static (int ExitCode, string StdOut, string StdErr) Run(string executable, string arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };

        process.Start();
        var stdOut = process.StandardOutput.ReadToEnd();
        var stdErr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, stdOut, stdErr);
    }
}
