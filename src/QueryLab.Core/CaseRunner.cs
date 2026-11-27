using System.Diagnostics;
using Npgsql;

namespace QueryLab.Core;

/// <summary>Runs one case end to end on a single connection: prepare, measure slow, fix, measure fast, compare, clean up.</summary>
public static class CaseRunner
{
    private const string AnalyzeSql = "ANALYZE shop.customers, shop.products, shop.orders, shop.order_items";
    private const string ExplainJson = "EXPLAIN (ANALYZE, BUFFERS, TIMING OFF, FORMAT JSON) ";
    private const string ExplainText = "EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) ";

    private const string IndexesSql =
        """
        SELECT c.relname, pg_relation_size(c.oid)
        FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE n.nspname = 'shop' AND c.relkind = 'i'
        ORDER BY c.relname
        """;

    public static async Task<CaseResult> RunAsync(
        LabCase lab,
        NpgsqlDataSource dataSource,
        RunOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lab);
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(options);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await SessionSettings.ApplyAsync(connection, cancellationToken);
        await SessionSettings.SetAsync(connection, "statement_timeout", ((long)options.StatementTimeout.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture), cancellationToken);
        var session = new Session(connection, options);

        CaseResult result;
        try
        {
            result = await RunStepsAsync(lab, session, options, cancellationToken);
        }
        catch
        {
            // The case may have left an index behind: clean up, but never hide the real error.
            try
            {
                await session.ExecuteAsync(lab.CleanupSql, null, CancellationToken.None);
            }
            catch (Exception cleanupError) when (cleanupError is NpgsqlException or InvalidOperationException)
            {
                // The original exception is the one that matters.
            }

            throw;
        }

        await session.ExecuteAsync(lab.CleanupSql, null, cancellationToken);
        return result;
    }

    private static async Task<CaseResult> RunStepsAsync(LabCase lab, Session session, RunOptions options, CancellationToken cancellationToken)
    {
        await session.ExecuteAsync(lab.CleanupSql, null, cancellationToken);
        if (lab.PrepareSql is not null)
        {
            await session.ExecuteAsync(lab.PrepareSql, null, cancellationToken);
        }

        await session.ExecuteAsync(AnalyzeSql, null, cancellationToken);

        var parameters = await ReadParametersAsync(lab, session, cancellationToken);

        var slow = await MeasureAsync(lab.SlowSql, parameters, session, options, cancellationToken);

        FixMeasurement? fix = null;
        if (lab.FixSql is not null)
        {
            var before = await session.ReadIndexesAsync(cancellationToken);
            var clock = Stopwatch.StartNew();
            await session.ExecuteAsync(lab.FixSql, null, cancellationToken);
            clock.Stop();
            var after = await session.ReadIndexesAsync(cancellationToken);
            fix = new FixMeasurement(
                clock.Elapsed.TotalMilliseconds,
                [.. after.Where(index => !before.ContainsKey(index.Key)).Select(index => new CreatedIndex(index.Key, index.Value))]);
            await session.ExecuteAsync(AnalyzeSql, null, cancellationToken);
        }

        var fast = await MeasureAsync(lab.FastSql, parameters, session, options, cancellationToken);

        var comparison = ResultComparer.Compare(slow.Rows, fast.Rows, lab.Ordered);
        return new CaseResult(
            lab.Id,
            lab.Title,
            slow.Measurement,
            fast.Measurement,
            fix,
            comparison,
            [.. lab.SlowPlanMustContain.Where(expectation => !slow.LastPlan.Satisfies(expectation))],
            [.. lab.FastPlanMustContain.Where(expectation => !fast.LastPlan.Satisfies(expectation))]);
    }

    private static async Task<IReadOnlyList<ParameterValue>> ReadParametersAsync(LabCase lab, Session session, CancellationToken cancellationToken)
    {
        if (lab.ParamsSql is null)
        {
            return [];
        }

        await using var command = session.CreateCommand(lab.ParamsSql, null);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var parameters = new List<ParameterValue>();
        var rows = 0;
        while (await reader.ReadAsync(cancellationToken))
        {
            rows++;
            if (rows == 1)
            {
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    parameters.Add(new ParameterValue(
                        reader.GetName(i),
                        await reader.IsDBNullAsync(i, cancellationToken) ? DBNull.Value : reader.GetValue(i),
                        reader.GetDataTypeName(i)));
                }
            }
        }

        if (rows != 1)
        {
            throw new InvalidOperationException(
                $"The params.sql of case {lab.Id} must return exactly one row, but returned {rows}.");
        }

        return parameters;
    }

    private static async Task<Measured> MeasureAsync(
        string sql,
        IReadOnlyList<ParameterValue> parameters,
        Session session,
        RunOptions options,
        CancellationToken cancellationToken)
    {
        for (var i = 0; i < options.Warmup; i++)
        {
            await session.DrainAsync(sql, parameters, cancellationToken);
        }

        var rows = await session.ReadRowsAsync(sql, parameters, cancellationToken);

        var executionMs = new List<double>(options.Runs);
        var planningMs = new List<double>(options.Runs);
        ExplainPlan? last = null;
        for (var i = 0; i < options.Runs; i++)
        {
            last = ExplainPlan.Parse(await session.ScalarTextAsync(ExplainJson + sql, parameters, cancellationToken));
            executionMs.Add(last.ExecutionMs);
            planningMs.Add(last.PlanningMs);
        }

        var planText = await session.PlanTextAsync(ExplainText + sql, parameters, cancellationToken);

        var measurement = new QueryMeasurement(
            Stats.Median(executionMs),
            Stats.Min(executionMs),
            Stats.Max(executionMs),
            executionMs,
            Stats.Median(planningMs),
            last!.SharedHitBlocks,
            last.SharedReadBlocks,
            rows.Count,
            last.Nodes,
            planText);
        return new Measured(measurement, last, rows);
    }

    private sealed record ParameterValue(string Name, object Value, string DataTypeName);

    private sealed record Measured(QueryMeasurement Measurement, ExplainPlan LastPlan, List<object?[]> Rows);

    /// <summary>The open connection plus the command timeout, with the small operations the runner needs.</summary>
    private sealed class Session(NpgsqlConnection connection, RunOptions options)
    {
        // Npgsql's own command timeout is 30 s: give it a margin over the server-side statement_timeout, which is the real limit.
        private readonly int _commandTimeoutSeconds = (int)options.StatementTimeout.TotalSeconds + 30;

        public NpgsqlCommand CreateCommand(string sql, IReadOnlyList<ParameterValue>? parameters)
        {
            var command = new NpgsqlCommand(sql, connection) { CommandTimeout = _commandTimeoutSeconds };
            foreach (var parameter in parameters ?? [])
            {
                command.Parameters.Add(new NpgsqlParameter { ParameterName = parameter.Name, Value = parameter.Value, DataTypeName = parameter.DataTypeName });
            }

            return command;
        }

        public async Task ExecuteAsync(string sql, IReadOnlyList<ParameterValue>? parameters, CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(sql, parameters);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task DrainAsync(string sql, IReadOnlyList<ParameterValue> parameters, CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(sql, parameters);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                // Reading every row is the point; the values are not needed.
            }
        }

        public async Task<List<object?[]>> ReadRowsAsync(string sql, IReadOnlyList<ParameterValue> parameters, CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(sql, parameters);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var rows = new List<object?[]>();
            while (await reader.ReadAsync(cancellationToken))
            {
                var values = new object[reader.FieldCount];
                reader.GetValues(values);
                rows.Add(values);
            }

            return rows;
        }

        public async Task<string> ScalarTextAsync(string sql, IReadOnlyList<ParameterValue> parameters, CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(sql, parameters);
            return (string)(await command.ExecuteScalarAsync(cancellationToken))!;
        }

        public async Task<string> PlanTextAsync(string sql, IReadOnlyList<ParameterValue> parameters, CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(sql, parameters);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var lines = new List<string>();
            while (await reader.ReadAsync(cancellationToken))
            {
                lines.Add(reader.GetString(0));
            }

            return string.Join('\n', lines);
        }

        public async Task<Dictionary<string, long>> ReadIndexesAsync(CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(IndexesSql, null);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var indexes = new Dictionary<string, long>(StringComparer.Ordinal);
            while (await reader.ReadAsync(cancellationToken))
            {
                indexes[reader.GetString(0)] = reader.GetInt64(1);
            }

            return indexes;
        }
    }
}
