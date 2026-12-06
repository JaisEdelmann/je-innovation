namespace JeInnovation.Tests;

/// <summary>
///     Resolves a path relative to the repository root, so tests can read the repo's own files
///     (appsettings, views, stylesheets, the uSync snapshot) no matter where the test host runs from.
/// </summary>
public static class RepoPath
{
    private static readonly Lazy<string> RootPath = new(FindRoot);

    public static string Root => RootPath.Value;

    public static string Combine(string relative) => Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    private static string FindRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "JeInnovation.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName
               ?? throw new InvalidOperationException(
                   $"Could not find JeInnovation.sln above '{AppContext.BaseDirectory}'.");
    }
}
