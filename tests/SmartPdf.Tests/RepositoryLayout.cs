namespace SmartPdf.Tests;

internal static class RepositoryLayout
{
    internal static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SmartPdf.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"SmartPdf.slnx not found above {AppContext.BaseDirectory}.");
    }
}
