using System.Globalization;
using Npgsql;
using QueryLab.Core;

namespace QueryLab.Runner;

/// <summary>The commands of the runner: <c>seed</c> and <c>run</c> (they need the database) and <c>docs</c> (it does not).</summary>
public static class Cli
{
    public const string ConnectionVariable = "QUERYLAB_CONNECTION";

    public const int Ok = 0;
    public const int CaseFailed = 1;
    public const int BadUsage = 2;
    public const int RunFailed = 3;

    public static async Task<int> RunAsync(string[] args, CliEnvironment environment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(environment);

        CliArguments arguments;
        try
        {
            arguments = CliArguments.Parse(args);
        }
        catch (CliUsageException exception)
        {
            await environment.Error.WriteLineAsync(exception.Message);
            return BadUsage;
        }

        if (arguments.Command == CliCommand.Help)
        {
            await environment.Output.WriteLineAsync(CliArguments.Usage);
            return Ok;
        }

        if (arguments.Command == CliCommand.Docs)
        {
            return await DocsCommand.RunAsync(arguments, environment, cancellationToken);
        }

        var connectionString = environment.GetVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await environment.Error.WriteLineAsync(
                $"The environment variable {ConnectionVariable} is not set. Example: Host=localhost;Port=5433;Database=querylab;Username=querylab;Password=<password>");
            return BadUsage;
        }

        string target;
        try
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString);
            target = $"{builder.Host}:{builder.Port}/{builder.Database}";
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            // The exception text could quote part of the string, and the string has the password: say nothing about it.
            await environment.Error.WriteLineAsync($"{ConnectionVariable} is not a valid connection string.");
            return BadUsage;
        }

        try
        {
            await using var dataSource = NpgsqlDataSource.Create(connectionString);
            return arguments.Command == CliCommand.Seed
                ? await SeedAsync(arguments, dataSource, target, environment, cancellationToken)
                : await RunCasesAsync(arguments, dataSource, target, environment, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await environment.Error.WriteLineAsync("Cancelled.");
            return RunFailed;
        }
        catch (Exception exception) when (exception is NpgsqlException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            await environment.Error.WriteLineAsync($"The command failed against {target}: {exception.Message}");
            return RunFailed;
        }
    }

    private static async Task<int> SeedAsync(
        CliArguments arguments,
        NpgsqlDataSource dataSource,
        string target,
        CliEnvironment environment,
        CancellationToken cancellationToken)
    {
        var layout = FindLayout(environment);
        var (customers, products, orders) = CliArguments.CountsFor(arguments.Scale);
        var scaleName = arguments.Scale.ToString().ToLowerInvariant();

        await environment.Output.WriteLineAsync(
            $"WARNING: this drops and recreates the schema shop in {target}. Scale {scaleName}: {customers} customers, {products} products, {orders} orders.");

        var started = environment.Clock.GetTimestamp();
        await ExecuteScriptAsync(dataSource, await File.ReadAllTextAsync(layout.SchemaPath, cancellationToken), cancellationToken);
        await ExecuteScriptAsync(dataSource, await File.ReadAllTextAsync(layout.SeedPath, cancellationToken), cancellationToken);
        await ExecuteScriptAsync(
            dataSource,
            string.Create(CultureInfo.InvariantCulture, $"SELECT shop.seed({customers}, {products}, {orders})"),
            cancellationToken);
        await ExecuteScriptAsync(dataSource, "VACUUM ANALYZE", cancellationToken);
        var elapsed = environment.Clock.GetElapsedTime(started);

        var scale = await DatabaseInfo.ReadScaleAsync(dataSource, cancellationToken);
        await environment.Output.WriteLineAsync(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Seed finished in {elapsed.TotalSeconds:F1} s: {scale.Customers} customers, {scale.Products} products, {scale.Orders} orders, {scale.OrderItems} order lines."));
        return Ok;
    }

    private static async Task<int> RunCasesAsync(
        CliArguments arguments,
        NpgsqlDataSource dataSource,
        string target,
        CliEnvironment environment,
        CancellationToken cancellationToken)
    {
        var layout = FindLayout(environment);
        var cases = CaseLoader.LoadAll(layout.CasesDirectory)
            .Where(lab => arguments.CasePrefix is null || lab.Id.StartsWith(arguments.CasePrefix, StringComparison.Ordinal))
            .ToList();
        if (cases.Count == 0)
        {
            await environment.Error.WriteLineAsync(
                arguments.CasePrefix is null
                    ? $"No cases found in {layout.CasesDirectory}."
                    : $"No case starts with '{arguments.CasePrefix}' in {layout.CasesDirectory}.");
            return BadUsage;
        }

        var scale = await DatabaseInfo.ReadScaleAsync(dataSource, cancellationToken);
        if (scale.Orders == 0)
        {
            await environment.Error.WriteLineAsync($"The database {target} has no data: run 'seed --scale ci' (or full) first.");
            return BadUsage;
        }

        var version = await DatabaseInfo.ReadPostgresVersionAsync(dataSource, cancellationToken);
        await environment.Output.WriteLineAsync(
            string.Create(CultureInfo.InvariantCulture, $"Running {cases.Count} case(s) against {target} (PostgreSQL {version}): {arguments.Warmup} warm-up, {arguments.Runs} measured runs."));

        var options = new RunOptions(arguments.Warmup, arguments.Runs);
        var results = new List<CaseResult>();
        foreach (var lab in cases)
        {
            await environment.Output.WriteLineAsync($"  {lab.Id} ...");
            results.Add(await CaseRunner.RunAsync(lab, dataSource, options, cancellationToken));
        }

        var report = new LabReport(
            environment.Clock.GetUtcNow(),
            version,
            scale,
            MachineInfo.Capture(),
            SessionSettings.Descriptions,
            arguments.Warmup,
            arguments.Runs,
            results);
        await WriteReportAsync(report, arguments.OutputDirectory, cancellationToken);

        await PrintSummaryAsync(results, environment);
        await environment.Output.WriteLineAsync($"Report written to {Path.GetFullPath(arguments.OutputDirectory)}");

        var failed = results.Where(result => !result.Passed).ToList();
        foreach (var result in failed)
        {
            foreach (var problem in Problems(result))
            {
                await environment.Error.WriteLineAsync($"FAILED {result.Id}: {problem}");
            }
        }

        return failed.Count == 0 ? Ok : CaseFailed;
    }

    private static async Task WriteReportAsync(LabReport report, string outputDirectory, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(outputDirectory);
        await File.WriteAllTextAsync(Path.Combine(outputDirectory, "latest.json"), ReportWriter.ToJson(report) + "\n", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(outputDirectory, "latest.md"), ReportWriter.ToMarkdown(report), cancellationToken);

        foreach (var result in report.Cases)
        {
            var plans = Directory.CreateDirectory(Path.Combine(outputDirectory, "plans", result.Id)).FullName;
            await File.WriteAllTextAsync(Path.Combine(plans, "slow.txt"), result.Slow.PlanText + "\n", cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(plans, "fast.txt"), result.Fast.PlanText + "\n", cancellationToken);
        }
    }

    private static async Task PrintSummaryAsync(IReadOnlyList<CaseResult> results, CliEnvironment environment)
    {
        var rows = results
            .Select(result => new[]
            {
                result.Id,
                ReportWriter.FormatMs(result.Slow.MedianMs),
                ReportWriter.FormatMs(result.Fast.MedianMs),
                double.IsFinite(result.Speedup) ? ReportWriter.FormatSpeedup(result.Speedup) : "-",
                result.Comparison.Equivalent ? "yes" : "NO",
                result.Passed ? "pass" : "FAIL",
            })
            .Prepend(["case", "slow", "fast", "speedup", "same rows", "result"])
            .ToList();

        var widths = Enumerable.Range(0, 6).Select(column => rows.Max(row => row[column].Length)).ToArray();
        await environment.Output.WriteLineAsync();
        foreach (var row in rows)
        {
            await environment.Output.WriteLineAsync(string.Join("  ", row.Select((cell, column) => cell.PadRight(widths[column]))).TrimEnd());
        }

        await environment.Output.WriteLineAsync();
    }

    private static IEnumerable<string> Problems(CaseResult result)
    {
        if (!result.Comparison.Equivalent)
        {
            yield return $"the fast query does not return the same rows as the slow one. {result.Comparison.FirstDifference}";
        }

        foreach (var missing in result.SlowMissing)
        {
            yield return $"the slow plan lacks the expected node {Describe(missing)}";
        }

        foreach (var missing in result.FastMissing)
        {
            yield return $"the fast plan lacks the expected node {Describe(missing)}";
        }
    }

    private static string Describe(PlanExpectation expectation)
        => $"{expectation.NodeType ?? "a node"}{(expectation.Relation is null ? string.Empty : $" on {expectation.Relation}")}{(expectation.IndexName is null ? string.Empty : $" using {expectation.IndexName}")}";

    internal static RepositoryLayout FindLayout(CliEnvironment environment)
    {
        try
        {
            return RepositoryLayout.FromDirectory(environment.StartDirectory);
        }
        catch (InvalidOperationException)
        {
            // Not started from inside the repository: the build output lives inside it.
            return RepositoryLayout.FromDirectory(AppContext.BaseDirectory);
        }
    }

    /// <summary>Runs a script with no command time limit: the seed and the VACUUM can take minutes at the full scale.</summary>
    private static async Task ExecuteScriptAsync(NpgsqlDataSource dataSource, string sql, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(sql);
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
