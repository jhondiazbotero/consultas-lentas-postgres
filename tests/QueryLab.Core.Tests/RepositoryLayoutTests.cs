namespace QueryLab.Core.Tests;

public sealed class RepositoryLayoutTests : IDisposable
{
    private readonly string _temp = Directory.CreateTempSubdirectory("querylab-layout-").FullName;

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    [Fact]
    public void FindRoot_FromSubfolder_ReturnsFolderWithSolutionFile()
    {
        File.WriteAllText(Path.Combine(_temp, RepositoryLayout.SolutionFileName), "<Solution />");
        var deep = Directory.CreateDirectory(Path.Combine(_temp, "src", "a", "b")).FullName;

        var root = RepositoryLayout.FindRoot(deep);

        Assert.Equal(_temp, root);
    }

    [Fact]
    public void FindRoot_FromRootItself_ReturnsThatFolder()
    {
        File.WriteAllText(Path.Combine(_temp, RepositoryLayout.SolutionFileName), "<Solution />");

        var root = RepositoryLayout.FindRoot(_temp);

        Assert.Equal(_temp, root);
    }

    [Fact]
    public void FindRoot_WithoutSolutionFile_ThrowsWithClearMessage()
    {
        var deep = Directory.CreateDirectory(Path.Combine(_temp, "x", "y")).FullName;

        var error = Assert.Throws<InvalidOperationException>(() => RepositoryLayout.FindRoot(deep));

        Assert.Contains(RepositoryLayout.SolutionFileName, error.Message, StringComparison.Ordinal);
        Assert.Contains(deep, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FindRoot_RelativeStart_ResolvesAgainstCurrentDirectory()
    {
        File.WriteAllText(Path.Combine(_temp, RepositoryLayout.SolutionFileName), "<Solution />");
        var original = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(Directory.CreateDirectory(Path.Combine(_temp, "sub")).FullName);
        try
        {
            var root = RepositoryLayout.FindRoot(".");

            Assert.Equal(Path.GetFullPath(_temp), Path.GetFullPath(root));
        }
        finally
        {
            Directory.SetCurrentDirectory(original);
        }
    }

    [Fact]
    public void FromDirectory_FromSubfolder_BuildsPathsUnderRoot()
    {
        File.WriteAllText(Path.Combine(_temp, RepositoryLayout.SolutionFileName), "<Solution />");
        var deep = Directory.CreateDirectory(Path.Combine(_temp, "tests", "t")).FullName;

        var layout = RepositoryLayout.FromDirectory(deep);

        Assert.Equal(_temp, layout.Root);
        Assert.Equal(Path.Combine(_temp, "db", "schema.sql"), layout.SchemaPath);
        Assert.Equal(Path.Combine(_temp, "db", "seed.sql"), layout.SeedPath);
        Assert.Equal(Path.Combine(_temp, "cases"), layout.CasesDirectory);
    }

    [Fact]
    public void Constructor_EmptyRoot_Throws()
    {
        Assert.Throws<ArgumentException>(() => new RepositoryLayout(" "));
    }
}
