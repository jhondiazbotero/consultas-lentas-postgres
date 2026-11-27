using QueryLab.Core;
using QueryLab.Runner;

namespace QueryLab.IntegrationTests;

/// <summary>The <c>docs</c> command on a small copy of the repository layout in a temporary folder; it needs no database.</summary>
public sealed class DocsCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "querylab-docs-" + Guid.NewGuid().ToString("N"))).FullName;

    public DocsCommandTests()
    {
        File.WriteAllText(Path.Combine(_root, "QueryLab.slnx"), "<Solution />");
        Write("README.md", "# Lab\n\n## Resultados\n\n<!-- results:start -->\n<!-- results:end -->\n");
        Write("cases/01-missing-fk-index/README.md", "# Caso 01\n\nTexto.\n\n## Medición\n\n<!-- measured:start -->\n<!-- measured:end -->\n");
        Write("cases/02-function-on-column/README.md", "# Caso 02\n\n## Medición\n\n<!-- measured:start -->\n<!-- measured:end -->\n");
        Write("results/latest.json", ReportWriter.ToJson(Report()) + "\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static QueryMeasurement Measurement(double median, long hit)
        => new(median, median, median, [median], 0.1, hit, 0, 20, [new PlanNode("Seq Scan", null, "orders")], "plan");

    private static LabReport Report() => new(
        new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero),
        "18.7",
        new ScaleCounts(10000, 2000, 50000, 125000),
        new MachineInfo("Ubuntu", 8, null, 16L << 30),
        SessionSettings.Descriptions,
        2,
        10,
        [
            new CaseResult("01-missing-fk-index", "Llave foránea sin índice", Measurement(12.5, 903_411), Measurement(0.05, 53), new FixMeasurement(10, [new CreatedIndex("ix_a", 1 << 20)]), new ComparisonResult(true, null), [], []),
            new CaseResult("02-function-on-column", "Función sobre la columna", Measurement(30, 2579), Measurement(0.01, 4), null, new ComparisonResult(true, null), [], []),
        ]);

    private string PathOf(string relative) => Path.Combine(_root, relative);

    private string Read(string relative) => File.ReadAllText(PathOf(relative));

    private void Write(string relative, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(relative))!);
        File.WriteAllText(PathOf(relative), text);
    }

    private async Task<(int Code, string Output, string Error)> RunAsync(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var environment = new CliEnvironment(_ => null, output, error, TimeProvider.System, _root);

        var code = await Cli.RunAsync(args, environment, TestContext.Current.CancellationToken);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public async Task Docs_WritesTheChartAndTheSectionsAndNeedsNoConnection()
    {
        var (code, output, error) = await RunAsync("docs");

        Assert.Equal(0, code);
        Assert.Equal(string.Empty, error);
        Assert.StartsWith("<svg ", Read("results/chart.svg"));
        Assert.Equal(ReportWriter.ToMarkdown(ReportWriter.FromJson(Read("results/latest.json"))), Read("results/latest.md"));
        Assert.Contains("| 01 · Llave foránea sin índice | 12.50 ms | 0.050 ms | 250.0× | 903,411 → 53 |", Read("README.md"));
        Assert.Contains("<!-- results:start -->\nMedido el 2026-11-26 15:30:00 UTC", Read("README.md"));
        Assert.Contains("| Bloques leídos | 903,411 | 53 |", Read("cases/01-missing-fk-index/README.md"));
        Assert.Contains("Arreglo: 10.00 ms, índice `ix_a` de 1.0 MB.", Read("cases/01-missing-fk-index/README.md"));
        Assert.Contains("| Mediana | 30.00 ms | 0.010 ms |", Read("cases/02-function-on-column/README.md"));
        Assert.Contains("Texto.", Read("cases/01-missing-fk-index/README.md"));
        foreach (var file in new[] { "results/chart.svg", "README.md", "cases/01-missing-fk-index/README.md", "cases/02-function-on-column/README.md" })
        {
            Assert.Contains(file.Replace('/', Path.DirectorySeparatorChar), output);
        }
    }

    [Fact]
    public async Task Docs_ACaseFolderThatIsNotInTheReport_ExitsWithOneNamesItAndWritesNothing()
    {
        Write("cases/09-not-measured/README.md", "# Caso 09\n\nSin marcadores y sin medir.\n");

        var (code, _, error) = await RunAsync("docs");

        Assert.Equal(1, code);
        Assert.Contains("09-not-measured", error);
        Assert.False(File.Exists(PathOf("results/chart.svg")), "nothing is written when a case is missing from the report");
        Assert.Equal("# Caso 09\n\nSin marcadores y sin medir.\n", Read("cases/09-not-measured/README.md"));
    }

    [Fact]
    public async Task Check_ACaseFolderThatIsNotInTheReport_ExitsWithOneAndNamesIt()
    {
        await RunAsync("docs");
        Write("cases/09-not-measured/README.md", "# Caso 09\n");

        var (code, _, error) = await RunAsync("docs", "--check");

        Assert.Equal(1, code);
        Assert.Contains("09-not-measured", error);
    }

    [Fact]
    public async Task Docs_SecondRun_ChangesNothing()
    {
        await RunAsync("docs");
        var before = new[] { "results/chart.svg", "README.md", "cases/01-missing-fk-index/README.md" }.Select(Read).ToList();

        var (code, output, _) = await RunAsync("docs");

        Assert.Equal(0, code);
        Assert.Contains("Nothing to change", output);
        Assert.Equal(before, new[] { "results/chart.svg", "README.md", "cases/01-missing-fk-index/README.md" }.Select(Read).ToList());
    }

    [Fact]
    public async Task Check_AfterDocs_ExitsWithZero()
    {
        await RunAsync("docs");

        var (code, output, error) = await RunAsync("docs", "--check");

        Assert.Equal(0, code);
        Assert.Contains("match", output);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public async Task Check_BeforeDocs_ExitsWithOneListsTheFilesAndWritesNothing()
    {
        var readme = Read("README.md");

        var (code, _, error) = await RunAsync("docs", "--check");

        Assert.Equal(1, code);
        foreach (var file in new[] { "results/chart.svg", "README.md", "cases/01-missing-fk-index/README.md", "cases/02-function-on-column/README.md" })
        {
            Assert.Contains(file.Replace('/', Path.DirectorySeparatorChar), error);
        }

        Assert.False(File.Exists(PathOf("results/chart.svg")));
        Assert.Equal(readme, Read("README.md"));
    }

    [Fact]
    public async Task Check_AfterEditingANumberByHand_ExitsWithOneNamesTheFileAndDocsFixesIt()
    {
        await RunAsync("docs");
        Write("cases/02-function-on-column/README.md", Read("cases/02-function-on-column/README.md").Replace("30.00 ms", "3.00 ms", StringComparison.Ordinal));

        var (code, _, error) = await RunAsync("docs", "--check");
        var stale = Read("cases/02-function-on-column/README.md");
        var (fixedCode, _, _) = await RunAsync("docs");
        var (checkCode, _, _) = await RunAsync("docs", "--check");

        Assert.Equal(1, code);
        Assert.Contains("02-function-on-column", error);
        Assert.DoesNotContain("01-missing-fk-index", error);
        Assert.Contains("3.00 ms", stale);
        Assert.Equal(0, fixedCode);
        Assert.Equal(0, checkCode);
    }

    [Fact]
    public async Task Check_AfterDeletingTheChart_ExitsWithOne()
    {
        await RunAsync("docs");
        File.Delete(PathOf("results/chart.svg"));

        var (code, _, error) = await RunAsync("docs", "--check");

        Assert.Equal(1, code);
        Assert.Contains("chart.svg", error);
    }

    [Fact]
    public async Task Docs_ReadsTheFileGivenWithIn_RelativeToTheCurrentFolder()
    {
        Write("other/report.json", ReportWriter.ToJson(Report() with { PostgresVersion = "99.9" }));

        var (code, _, _) = await RunAsync("docs", "--in", Path.Combine("other", "report.json"));

        Assert.Equal(0, code);
        Assert.Contains("PostgreSQL 99.9", Read("README.md"));
    }

    [Fact]
    public async Task Docs_MissingMarkers_ExitsWithThreeNamingTheFileAndTheMarker()
    {
        Write("cases/02-function-on-column/README.md", "# Caso 02\n");

        var (code, _, error) = await RunAsync("docs");

        Assert.Equal(3, code);
        Assert.Contains("02-function-on-column", error);
        Assert.Contains("<!-- measured:start -->", error);
        Assert.False(File.Exists(PathOf("results/chart.svg")), "nothing is written when a file cannot be updated");
    }

    [Fact]
    public async Task Docs_MissingResultsFile_ExitsWithThreeNamingTheFile()
    {
        File.Delete(PathOf("results/latest.json"));

        var (code, _, error) = await RunAsync("docs");

        Assert.Equal(3, code);
        Assert.Contains("latest.json", error);
    }

    [Fact]
    public async Task Docs_ResultsFileThatIsNotAReport_ExitsWithThree()
    {
        Write("results/latest.json", "{ not json");

        var (code, _, error) = await RunAsync("docs");

        Assert.Equal(3, code);
        Assert.Contains("latest.json", error);
        Assert.Contains("not a valid report", error);
    }

    [Fact]
    public async Task Docs_CaseWithoutItsReadme_ExitsWithThree()
    {
        File.Delete(PathOf("cases/01-missing-fk-index/README.md"));

        var (code, _, error) = await RunAsync("docs");

        Assert.Equal(3, code);
        Assert.Contains("01-missing-fk-index", error);
    }
}
