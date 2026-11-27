namespace QueryLab.Core.Tests;

public sealed class CaseLoaderTests : IDisposable
{
    private const string ValidJson = """
        {
          "title": "Llave foránea sin índice",
          "ordered": true,
          "slowPlanMustContain": [{ "nodeType": "Seq Scan", "relation": "orders" }],
          "fastPlanMustContain": [{ "nodeType": "Index Scan", "indexName": "ix_orders_customer_created" }]
        }
        """;

    private readonly string _temp = Directory.CreateTempSubdirectory("querylab-cases-").FullName;

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private string MakeCase(string name, string json = ValidJson, bool withOptional = false, params string[] skip)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_temp, name)).FullName;
        var files = new Dictionary<string, string>
        {
            ["case.json"] = json,
            ["slow.sql"] = "SELECT 1 -- slow",
            ["fast.sql"] = "SELECT 1 -- fast",
            ["cleanup.sql"] = "SELECT 1 -- cleanup",
            ["README.md"] = "# Caso",
        };
        if (withOptional)
        {
            files["prepare.sql"] = "SELECT 1 -- prepare";
            files["params.sql"] = "SELECT 1 AS a -- params";
            files["fix.sql"] = "SELECT 1 -- fix";
        }

        foreach (var (file, content) in files.Where(pair => !skip.Contains(pair.Key)))
        {
            File.WriteAllText(Path.Combine(directory, file), content);
        }

        return directory;
    }

    [Fact]
    public void Load_ValidCaseWithEverything_ReadsAllTheFields()
    {
        var directory = MakeCase("01-missing-fk-index", withOptional: true);

        var lab = CaseLoader.Load(directory);

        Assert.Equal("01-missing-fk-index", lab.Id);
        Assert.Equal("Llave foránea sin índice", lab.Title);
        Assert.True(lab.Ordered);
        Assert.Equal([new PlanExpectation("Seq Scan", null, "orders")], lab.SlowPlanMustContain);
        Assert.Equal([new PlanExpectation("Index Scan", "ix_orders_customer_created", null)], lab.FastPlanMustContain);
        Assert.Equal("SELECT 1 -- slow", lab.SlowSql);
        Assert.Equal("SELECT 1 -- fast", lab.FastSql);
        Assert.Equal("SELECT 1 -- cleanup", lab.CleanupSql);
        Assert.Equal("SELECT 1 -- prepare", lab.PrepareSql);
        Assert.Equal("SELECT 1 AS a -- params", lab.ParamsSql);
        Assert.Equal("SELECT 1 -- fix", lab.FixSql);
    }

    [Fact]
    public void Load_ExpectationWithOnlyAnIndexName_IsValid()
    {
        var directory = MakeCase("01-index-only", """{ "title": "x", "ordered": true, "fastPlanMustContain": [{ "indexName": "ix_a" }] }""");

        var lab = CaseLoader.Load(directory);

        Assert.Equal([new PlanExpectation(IndexName: "ix_a")], lab.FastPlanMustContain);
    }

    [Fact]
    public void Load_WithoutOptionalFiles_LeavesThemNull()
    {
        var lab = CaseLoader.Load(MakeCase("02-basic"));

        Assert.Null(lab.PrepareSql);
        Assert.Null(lab.ParamsSql);
        Assert.Null(lab.FixSql);
    }

    [Fact]
    public void Load_TrailingSeparatorInThePath_StillWorks()
    {
        var directory = MakeCase("03-trailing") + Path.DirectorySeparatorChar;

        Assert.Equal("03-trailing", CaseLoader.Load(directory).Id);
    }

    [Theory]
    [InlineData("case.json")]
    [InlineData("slow.sql")]
    [InlineData("fast.sql")]
    [InlineData("cleanup.sql")]
    [InlineData("README.md")]
    public void Load_MissingRequiredFile_ThrowsWithThePathOfTheFile(string missing)
    {
        var directory = MakeCase("01-incomplete", ValidJson, false, missing);

        var exception = Assert.Throws<InvalidOperationException>(() => CaseLoader.Load(directory));

        Assert.Contains(Path.Combine(directory, missing), exception.Message);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("{ \"ordered\": true }")]
    [InlineData("{ \"title\": \"  \", \"ordered\": true }")]
    [InlineData("{ \"title\": \"x\" }")]
    [InlineData("{ \"title\": \"x\", \"ordered\": \"yes\" }")]
    [InlineData("{ \"title\": \"x\", \"ordered\": true, \"slowPlanMustContain\": [{}] }")]
    [InlineData("{ \"title\": \"x\", \"ordered\": true, \"fastPlanMustContain\": {} }")]
    public void Load_InvalidCaseJson_ThrowsWithThePathOfTheFile(string json)
    {
        var directory = MakeCase("01-bad-json", json);

        var exception = Assert.Throws<InvalidOperationException>(() => CaseLoader.Load(directory));

        Assert.Contains(Path.Combine(directory, "case.json"), exception.Message);
    }

    [Fact]
    public void Load_NameThatIsNotACaseName_Throws()
    {
        var directory = MakeCase("Case-One");

        Assert.Throws<InvalidOperationException>(() => CaseLoader.Load(directory));
    }

    [Fact]
    public void LoadAll_OrdersByNameAndIgnoresPlainFiles()
    {
        MakeCase("10-last");
        MakeCase("02-second");
        MakeCase("01-first");
        File.WriteAllText(Path.Combine(_temp, "05-a-file"), "not a folder");

        var cases = CaseLoader.LoadAll(_temp);

        Assert.Equal(["01-first", "02-second", "10-last"], cases.Select(lab => lab.Id));
    }

    [Theory]
    [InlineData("_template")]
    [InlineData("1-short")]
    [InlineData("03-Upper")]
    public void LoadAll_AFolderThatIsNotACaseName_ThrowsWithItsPath(string name)
    {
        MakeCase("01-first");
        Directory.CreateDirectory(Path.Combine(_temp, name));

        var exception = Assert.Throws<InvalidOperationException>(() => CaseLoader.LoadAll(_temp));

        Assert.Contains(Path.Combine(_temp, name), exception.Message);
    }

    [Fact]
    public void LoadAll_AValidNameWithMissingFiles_Throws()
    {
        Directory.CreateDirectory(Path.Combine(_temp, "04-empty"));

        Assert.Throws<InvalidOperationException>(() => CaseLoader.LoadAll(_temp));
    }

    [Fact]
    public void LoadAll_MissingCasesDirectory_Throws()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => CaseLoader.LoadAll(Path.Combine(_temp, "nope")));

        Assert.Contains("nope", exception.Message);
    }
}
