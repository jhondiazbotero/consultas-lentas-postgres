using System.Text.Json;
using QueryLab.Core;
using QueryLab.Runner;

namespace QueryLab.IntegrationTests;

/// <summary>The <c>seed</c> and <c>run</c> commands end to end against a real PostgreSQL, calling the runner code in this process.</summary>
[Collection(PostgresCollection.Name)]
public sealed class RunCommandTests(PostgresFixture fixture) : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 20, 0, 0, TimeSpan.Zero);

    private readonly string _temp = Directory.CreateTempSubdirectory("querylab-run-").FullName;

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static async Task<(int Code, string Output, string Error)> RunAsync(string[] args, string connection, string startDirectory)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var environment = new CliEnvironment(
            name => name == Cli.ConnectionVariable ? connection : null,
            output,
            error,
            new FixedClock(Now),
            startDirectory);

        var code = await Cli.RunAsync(args, environment, TestContext.Current.CancellationToken);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>A minimal repository (solution marker plus a cases folder) with the given cases: (slow, fast) queries.</summary>
    private string MakeRepository(params (string Name, string Slow, string Fast)[] cases)
    {
        var root = Directory.CreateDirectory(Path.Combine(_temp, "repo")).FullName;
        File.WriteAllText(Path.Combine(root, RepositoryLayout.SolutionFileName), "<Solution />");
        foreach (var (name, slow, fast) in cases)
        {
            var directory = Directory.CreateDirectory(Path.Combine(root, "cases", name)).FullName;
            File.WriteAllText(Path.Combine(directory, "case.json"), "{ \"title\": \"Trivial\", \"ordered\": true }");
            File.WriteAllText(Path.Combine(directory, "slow.sql"), slow);
            File.WriteAllText(Path.Combine(directory, "fast.sql"), fast);
            File.WriteAllText(Path.Combine(directory, "cleanup.sql"), "SELECT 1");
            File.WriteAllText(Path.Combine(directory, "README.md"), "# Trivial");
        }

        return root;
    }

    [Fact]
    public async Task Seed_OnAnEmptyDatabase_BuildsTheSchemaAndLoadsTheCiScale()
    {
        await using var db = await TestDatabase.CreateBareAsync(fixture);

        var (code, output, error) = await RunAsync(["seed", "--scale", "ci"], db.ConnectionString, AppContext.BaseDirectory);

        Assert.Equal(0, code);
        Assert.Equal(string.Empty, error);
        Assert.Contains("WARNING", output);
        Assert.Contains("drops and recreates the schema shop", output);
        Assert.Contains("Seed finished in", output);
        Assert.Contains("10000 customers, 2000 products, 50000 orders", output);
        Assert.Equal(10_000, await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers"));
        Assert.Equal(50_000, await db.ScalarAsync<int>("SELECT count(*) FROM shop.orders"));
        Assert.DoesNotContain(new Npgsql.NpgsqlConnectionStringBuilder(db.ConnectionString).Password!, output);
    }

    [Fact]
    public async Task Seed_OnADatabaseAlreadySeeded_StartsOverAndEndsWithTheSameCounts()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var (code, _, _) = await RunAsync(["seed", "--scale", "ci"], db.ConnectionString, AppContext.BaseDirectory);

        Assert.Equal(0, code);
        Assert.Equal(50_000, await db.ScalarAsync<int>("SELECT count(*) FROM shop.orders"));
        Assert.Equal(1L, await db.ScalarAsync<long>("SELECT min(id) FROM shop.orders"));
    }

    [Fact]
    public async Task Run_PassingCase_WritesTheThreeKindsOfFilesAndExitsWithZero()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var repository = MakeRepository(("90-trivial", "SELECT 1 AS a", "SELECT 1 AS a"));
        var output = Path.Combine(_temp, "out");

        var (code, console, error) = await RunAsync(
            ["run", "--runs", "2", "--warmup", "0", "--out", output], db.ConnectionString, repository);

        Assert.Equal(0, code);
        Assert.Equal(string.Empty, error);
        Assert.Contains("90-trivial", console);
        Assert.Contains("pass", console);
        Assert.True(File.Exists(Path.Combine(output, "latest.json")));
        Assert.True(File.Exists(Path.Combine(output, "latest.md")));
        Assert.Contains("Result", await File.ReadAllTextAsync(Path.Combine(output, "plans", "90-trivial", "slow.txt"), TestContext.Current.CancellationToken));
        Assert.Contains("Execution Time", await File.ReadAllTextAsync(Path.Combine(output, "plans", "90-trivial", "fast.txt"), TestContext.Current.CancellationToken));

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "latest.json"), TestContext.Current.CancellationToken));
        Assert.Equal(Now, json.RootElement.GetProperty("generatedAtUtc").GetDateTimeOffset());
        Assert.Equal(2, json.RootElement.GetProperty("runs").GetInt32());
        Assert.Equal(50_000, json.RootElement.GetProperty("scale").GetProperty("orders").GetInt64());
        Assert.StartsWith("18.7", json.RootElement.GetProperty("postgresVersion").GetString());
        var markdown = await File.ReadAllTextAsync(Path.Combine(output, "latest.md"), TestContext.Current.CancellationToken);
        Assert.Contains("- Fecha (UTC): 2026-11-26 20:00:00", markdown);
        Assert.Contains("| 90 · Trivial |", markdown);
    }

    [Fact]
    public async Task Run_CaseWhoseFastQueryReturnsOtherRows_ExitsWithOneAndSaysWhy()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var repository = MakeRepository(("90-ok", "SELECT 1 AS a", "SELECT 1 AS a"), ("91-different", "SELECT 1 AS a", "SELECT 2 AS a"));
        var output = Path.Combine(_temp, "out");

        var (code, console, error) = await RunAsync(["run", "--runs", "1", "--warmup", "0", "--out", output], db.ConnectionString, repository);

        Assert.Equal(1, code);
        Assert.Contains("FAILED 91-different", error);
        Assert.Contains("same rows", error);
        Assert.DoesNotContain("FAILED 90-ok", error);
        Assert.Contains("FAIL", console);
        Assert.True(File.Exists(Path.Combine(output, "latest.md")), "The report is written even when a case fails.");
    }

    [Fact]
    public async Task Run_WithCaseOption_RunsOnlyTheCasesThatStartWithIt()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var repository = MakeRepository(("90-first", "SELECT 1 AS a", "SELECT 1 AS a"), ("91-second", "SELECT 1 AS a", "SELECT 1 AS a"));
        var output = Path.Combine(_temp, "out");

        var (code, _, _) = await RunAsync(["run", "--case", "91", "--runs", "1", "--warmup", "0", "--out", output], db.ConnectionString, repository);

        Assert.Equal(0, code);
        Assert.False(Directory.Exists(Path.Combine(output, "plans", "90-first")));
        Assert.True(Directory.Exists(Path.Combine(output, "plans", "91-second")));
    }

    [Fact]
    public async Task Run_WithACaseNumberThatDoesNotExist_ExitsWithTwo()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var repository = MakeRepository(("90-first", "SELECT 1 AS a", "SELECT 1 AS a"));

        var (code, _, error) = await RunAsync(["run", "--case", "77", "--out", Path.Combine(_temp, "out")], db.ConnectionString, repository);

        Assert.Equal(2, code);
        Assert.Contains("No case starts with '77'", error);
    }

    [Fact]
    public async Task Run_OnADatabaseWithoutData_ExitsWithTwoAndSuggestsSeeding()
    {
        await using var db = await TestDatabase.CreateAsync(fixture);
        var repository = MakeRepository(("90-first", "SELECT 1 AS a", "SELECT 1 AS a"));

        var (code, _, error) = await RunAsync(["run", "--out", Path.Combine(_temp, "out")], db.ConnectionString, repository);

        Assert.Equal(2, code);
        Assert.Contains("seed", error);
    }

    [Fact]
    public async Task Run_Case01OfTheRepository_WritesTheFilesAndPasses()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var output = Path.Combine(_temp, "out");

        var (code, console, error) = await RunAsync(
            ["run", "--case", "01", "--runs", "1", "--warmup", "0", "--out", output], db.ConnectionString, AppContext.BaseDirectory);

        TestContext.Current.TestOutputHelper?.WriteLine(console + error);
        Assert.True(File.Exists(Path.Combine(output, "latest.json")));
        Assert.True(File.Exists(Path.Combine(output, "latest.md")));
        Assert.True(File.Exists(Path.Combine(output, "plans", "01-missing-fk-index", "slow.txt")));
        Assert.True(File.Exists(Path.Combine(output, "plans", "01-missing-fk-index", "fast.txt")));
        Assert.Equal(0, code);
    }
}
