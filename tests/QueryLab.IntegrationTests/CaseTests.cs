using QueryLab.Core;

namespace QueryLab.IntegrationTests;

/// <summary>Every folder of <c>cases/</c> runs here: the fast query must return the same rows as the slow one and the plans must show what the case claims.</summary>
[Collection(PostgresCollection.Name)]
public sealed class CaseTests(PostgresFixture fixture)
{
    private static readonly RunOptions Quick = new(Warmup: 0, Runs: 1);

    public static TheoryData<string> CaseIds() => [.. AllIds()];

    private static IEnumerable<string> AllIds()
        => CaseLoader.LoadAll(RepositoryLayout.FromDirectory(AppContext.BaseDirectory).CasesDirectory).Select(lab => lab.Id);

    private static LabCase LoadCase(string id)
        => CaseLoader.Load(Path.Combine(RepositoryLayout.FromDirectory(AppContext.BaseDirectory).CasesDirectory, id));

    private static LabCase Inline(
        string slowSql = "SELECT 1 AS a",
        string fastSql = "SELECT 1 AS a",
        string? paramsSql = null,
        string? prepareSql = null,
        string cleanupSql = "SELECT 1",
        IReadOnlyList<PlanExpectation>? slowExpected = null)
        => new("99-inline", "Inline", true, slowExpected ?? [], [], prepareSql, paramsSql, slowSql, null, fastSql, cleanupSql);

    [Fact]
    public void CaseIds_FindsTheCasesOfTheRepository()
    {
        Assert.Contains("01-missing-fk-index", AllIds());
    }

    [Theory]
    [MemberData(nameof(CaseIds))]
    public async Task Case_RunsOnItsOwnCiDatabase_FastEqualsSlowAndPlansAreAsClaimed(string id)
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var indexesBefore = await db.IndexNamesAsync();

        var result = await CaseRunner.RunAsync(LoadCase(id), db.DataSource, Quick, TestContext.Current.CancellationToken);

        Assert.True(result.Comparison.Equivalent, result.Comparison.FirstDifference);
        Assert.Empty(result.SlowMissing);
        Assert.Empty(result.FastMissing);
        Assert.True(result.Slow.RowCount > 0, "The slow query returned no rows: the case would prove nothing.");
        Assert.True(result.Fast.RowCount > 0, "The fast query returned no rows: the case would prove nothing.");
        AssertSlowReadsMoreBlocks(result);
        Assert.True(result.Passed);
        Assert.Equal(indexesBefore, await db.IndexNamesAsync());
    }

    [Fact]
    public async Task AssertSlowReadsMoreBlocks_WhenTheSlowQueryReadsFewerBlocks_Fails()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var result = await CaseRunner.RunAsync(
            Inline(slowSql: "SELECT 1 AS a", fastSql: "SELECT 1 AS a FROM shop.customers LIMIT 1"), db.DataSource, Quick, TestContext.Current.CancellationToken);

        var failure = Assert.ThrowsAny<Exception>(() => AssertSlowReadsMoreBlocks(result));

        Assert.Contains("blocks", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AssertSlowReadsMoreBlocks_WhenBothReadTheSameBlocks_Fails()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var result = await CaseRunner.RunAsync(Inline(), db.DataSource, Quick, TestContext.Current.CancellationToken);

        Assert.ThrowsAny<Exception>(() => AssertSlowReadsMoreBlocks(result));
    }

    /// <summary>The honest proof of a case: the slow query touches more buffers than the fast one, whatever the plan looks like at this scale.</summary>
    private static void AssertSlowReadsMoreBlocks(CaseResult result)
    {
        var slowBlocks = result.Slow.SharedHitBlocks + result.Slow.SharedReadBlocks;
        var fastBlocks = result.Fast.SharedHitBlocks + result.Fast.SharedReadBlocks;
        Assert.True(slowBlocks > fastBlocks, $"The slow query read {slowBlocks} blocks and the fast one {fastBlocks}: the slow one must read more blocks.");
    }

    [Fact]
    public async Task Case01_BothQueriesReturnExactlyTenRowsSoTheLimitIsExercised()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var result = await CaseRunner.RunAsync(LoadCase("01-missing-fk-index"), db.DataSource, Quick, TestContext.Current.CancellationToken);

        Assert.Equal(10, result.Slow.RowCount);
        Assert.Equal(10, result.Fast.RowCount);
    }

    [Fact]
    public async Task Case01_ReportsTheNewIndexWithItsSize()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var result = await CaseRunner.RunAsync(LoadCase("01-missing-fk-index"), db.DataSource, Quick, TestContext.Current.CancellationToken);

        Assert.NotNull(result.Fix);
        var index = Assert.Single(result.Fix.Indexes);
        Assert.Equal("ix_orders_customer_created", index.Name);
        Assert.True(index.Bytes > 0);
        Assert.True(result.Fix.DurationMs > 0);
    }

    [Fact]
    public async Task Case01_MeasuresEveryRunAndKeepsTheTextPlan()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var result = await CaseRunner.RunAsync(
            LoadCase("01-missing-fk-index"), db.DataSource, new RunOptions(Warmup: 1, Runs: 3), TestContext.Current.CancellationToken);

        Assert.Equal(3, result.Slow.ExecutionMs.Count);
        Assert.Equal(3, result.Fast.ExecutionMs.Count);
        Assert.True(result.Slow.MinMs <= result.Slow.MedianMs && result.Slow.MedianMs <= result.Slow.MaxMs);
        Assert.Contains("Seq Scan on orders", result.Slow.PlanText);
        Assert.Contains("Execution Time", result.Fast.PlanText);
        Assert.True(result.Slow.SharedHitBlocks + result.Slow.SharedReadBlocks > 0);
    }

    [Theory]
    [InlineData("SELECT id AS customer_id FROM shop.customers LIMIT 2", "returned 2")]
    [InlineData("SELECT id AS customer_id FROM shop.customers WHERE false", "returned 0")]
    public async Task RunAsync_ParamsThatDoNotReturnExactlyOneRow_FailWithAClearMessage(string paramsSql, string expected)
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CaseRunner.RunAsync(Inline(paramsSql: paramsSql), db.DataSource, Quick, TestContext.Current.CancellationToken));

        Assert.Contains("exactly one row", exception.Message);
        Assert.Contains(expected, exception.Message);
        Assert.Contains("99-inline", exception.Message);
    }

    [Theory]
    [InlineData("SELECT id AS customer_id FROM shop.customers LIMIT 2", "SELECT 1 AS a")]
    [InlineData("SELECT 1 AS customer_id", "SELECT this is not sql")]
    public async Task RunAsync_WhenSomethingFails_StillRunsTheCleanup(string paramsSql, string slowSql)
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var before = await db.IndexNamesAsync();
        var lab = Inline(
            slowSql: slowSql,
            paramsSql: paramsSql,
            prepareSql: "CREATE INDEX zz_probe ON shop.customers (country_code)",
            cleanupSql: "DROP INDEX IF EXISTS shop.zz_probe");

        await Assert.ThrowsAnyAsync<Exception>(() => CaseRunner.RunAsync(lab, db.DataSource, Quick, TestContext.Current.CancellationToken));

        Assert.Equal(before, await db.IndexNamesAsync());
    }

    [Fact]
    public async Task RunAsync_WhenTheFastQueryReturnsOtherRows_DoesNotPassAndSaysWhere()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var result = await CaseRunner.RunAsync(
            Inline(slowSql: "SELECT 1 AS a", fastSql: "SELECT 2 AS a"), db.DataSource, Quick, TestContext.Current.CancellationToken);

        Assert.False(result.Comparison.Equivalent);
        Assert.Contains("Row 1", result.Comparison.FirstDifference);
        Assert.False(result.Passed);
    }

    [Fact]
    public async Task RunAsync_WhenAnExpectedNodeIsMissing_ListsItAndDoesNotPass()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var expected = new PlanExpectation("Index Scan", Relation: "orders");

        var result = await CaseRunner.RunAsync(Inline(slowExpected: [expected]), db.DataSource, Quick, TestContext.Current.CancellationToken);

        Assert.Equal([expected], result.SlowMissing);
        Assert.Empty(result.FastMissing);
        Assert.False(result.Passed);
    }

    [Fact]
    public async Task RunAsync_UsesTheFixedSessionSettings()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);
        var lab = Inline(
            slowSql: "SELECT current_setting('TimeZone') AS tz, current_setting('jit') AS jit, current_setting('max_parallel_workers_per_gather') AS workers, current_setting('statement_timeout') AS timeout",
            fastSql: "SELECT 'UTC' AS tz, 'off' AS jit, '0' AS workers, '2min' AS timeout");

        var result = await CaseRunner.RunAsync(lab, db.DataSource, Quick, TestContext.Current.CancellationToken);

        Assert.True(result.Comparison.Equivalent, result.Comparison.FirstDifference);
    }
}
