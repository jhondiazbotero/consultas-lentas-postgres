namespace QueryLab.Core;

/// <summary>Knows where the repository files live (schema, seed, cases) starting from its root folder.</summary>
public sealed class RepositoryLayout
{
    public const string SolutionFileName = "QueryLab.slnx";

    public RepositoryLayout(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = root;
    }

    public string Root { get; }

    public string SchemaPath => Path.Combine(Root, "db", "schema.sql");

    public string SeedPath => Path.Combine(Root, "db", "seed.sql");

    public string CasesDirectory => Path.Combine(Root, "cases");

    /// <summary>Walks up from <paramref name="startDirectory"/> until it finds the folder that holds the solution file.</summary>
    public static string FindRoot(string startDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);

        var start = Path.GetFullPath(startDirectory);
        for (var current = new DirectoryInfo(start); current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, SolutionFileName)))
            {
                return current.FullName;
            }
        }

        throw new InvalidOperationException(
            $"Repository root not found: no {SolutionFileName} in '{start}' or any parent folder.");
    }

    public static RepositoryLayout FromDirectory(string startDirectory) => new(FindRoot(startDirectory));
}
