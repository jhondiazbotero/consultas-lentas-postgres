using System.Text.Json;

namespace QueryLab.Core.Tests;

public sealed class ReportWriterTests
{
    private static QueryMeasurement Measurement(double median, long hit, long read, int rows = 20)
        => new(median, median, median, [median], 0.1, hit, read, rows, [new PlanNode("Seq Scan", null, "orders")], "plan text");

    private static LabReport Report(params CaseResult[] cases) => new(
        new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero),
        "18.7 (Debian 18.7-1.pgdg12+1)",
        new ScaleCounts(10000, 2000, 50000, 125000),
        new MachineInfo("Ubuntu 26.04 LTS", 8, "Test CPU @ 3.00GHz", 16_642_998_272),
        SessionSettings.Descriptions,
        2,
        10,
        cases);

    private static CaseResult Good() => new(
        "01-missing-fk-index",
        "Llave foránea sin índice",
        Measurement(12.5, 461, 0),
        Measurement(0.05, 8, 3),
        new FixMeasurement(123.456, [new CreatedIndex("ix_orders_customer_created", 1_572_864)]),
        new ComparisonResult(true, null),
        [],
        []);

    private static CaseResult Bad() => new(
        "02-other-case",
        "Con | barra",
        Measurement(3.2, 100, 0),
        Measurement(3.0, 90, 0),
        null,
        new ComparisonResult(false, "Row 1 differs: [1] vs [2]."),
        [new PlanExpectation("Seq Scan", null, "orders")],
        [new PlanExpectation("Index Scan", "ix_a", null)]);

    [Fact]
    public void ToMarkdown_FixedReport_MatchesTheGoldenText()
    {
        var expected = """
            # Informe de consultas lentas

            - Fecha (UTC): 2026-11-26 15:30:00
            - PostgreSQL: 18.7 (Debian 18.7-1.pgdg12+1)
            - Escala: 10,000 clientes, 2,000 productos, 50,000 pedidos, 125,000 líneas de pedido
            - Máquina: Ubuntu 26.04 LTS, 8 procesadores, CPU: Test CPU @ 3.00GHz, memoria: 15.5 GB
            - Ajustes de sesión: `TimeZone = 'UTC'`, `jit = off`, `max_parallel_workers_per_gather = 0`
            - Calentamiento: 2 ejecuciones; corridas medidas: 10 (se reporta la mediana)

            | Caso | Lenta (mediana) | Rápida (mediana) | Veces más rápida | Bloques lenta → rápida | Arreglo (tiempo · tamaño) | Mismo resultado |
            |---|---|---|---|---|---|---|
            | 01 · Llave foránea sin índice | 12.50 ms | 0.050 ms | 250.0× | 461 → 11 | 123.46 ms · 1.5 MB | Sí |
            | 02 · Con \| barra | 3.20 ms | 3.00 ms | 1.1× | 100 → 90 | — | No |

            ## Observaciones

            - 02-other-case: la consulta rápida no devuelve lo mismo que la lenta. Row 1 differs: [1] vs [2].
            - 02-other-case: el plan de la consulta lenta no tiene el nodo esperado: Seq Scan sobre orders.
            - 02-other-case: el plan de la consulta rápida no tiene el nodo esperado: Index Scan con el índice ix_a.

            """.ReplaceLineEndings("\n");

        var markdown = ReportWriter.ToMarkdown(Report(Good(), Bad()));

        Assert.Equal(expected, markdown);
    }

    [Fact]
    public void ToMarkdown_BigNumbers_UseACommaAsThousandsSeparator()
    {
        var big = Good() with
        {
            Slow = Measurement(1462.49, 903_411, 0),
            Fast = Measurement(0.11, 50, 3),
            Fix = new FixMeasurement(1462.49, [new CreatedIndex("ix_big", 1_572_864)]),
        };

        var markdown = ReportWriter.ToMarkdown(Report(big));

        Assert.Contains("| 01 · Llave foránea sin índice | 1,462.49 ms | 0.110 ms | 13,295.4× | 903,411 → 53 | 1,462.49 ms · 1.5 MB | Sí |\n", markdown);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(1000, "1,000")]
    [InlineData(903_411, "903,411")]
    [InlineData(2_998_563, "2,998,563")]
    public void FormatCount_GroupsThousandsWithAComma(long count, string expected)
    {
        Assert.Equal(expected, ReportWriter.FormatCount(count));
    }

    [Theory]
    [InlineData(0.0149, "0.015 ms")]
    [InlineData(999.994, "999.99 ms")]
    [InlineData(1000.0, "1,000.00 ms")]
    [InlineData(1462.494, "1,462.49 ms")]
    public void FormatMs_GroupsThousandsFromOneThousandMilliseconds(double milliseconds, string expected)
    {
        Assert.Equal(expected, ReportWriter.FormatMs(milliseconds));
    }

    [Theory]
    [InlineData(1.84, "1.8×")]
    [InlineData(999.94, "999.9×")]
    [InlineData(13111.3, "13,111.3×")]
    public void FormatSpeedup_GroupsThousandsFromOneThousand(double factor, string expected)
    {
        Assert.Equal(expected, ReportWriter.FormatSpeedup(factor));
    }

    [Fact]
    public void FromJson_RoundTrip_GivesTheSameJson()
    {
        var json = ReportWriter.ToJson(Report(Good(), Bad()));

        var again = ReportWriter.ToJson(ReportWriter.FromJson(json));

        Assert.Equal(json, again);
    }

    [Fact]
    public void FromJson_ReadsTheValuesBack()
    {
        var report = ReportWriter.FromJson(ReportWriter.ToJson(Report(Good(), Bad())));

        Assert.Equal(new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero), report.GeneratedAtUtc);
        Assert.Equal(125000, report.Scale.OrderItems);
        Assert.Equal(2, report.Cases.Count);
        Assert.Equal("ix_orders_customer_created", report.Cases[0].Fix!.Indexes[0].Name);
        Assert.Null(report.Cases[1].Fix);
        Assert.False(report.Cases[1].Comparison.Equivalent);
        Assert.Equal("Seq Scan", report.Cases[1].SlowMissing[0].NodeType);
    }

    [Fact]
    public void FromJson_InfiniteSpeedup_StillRoundTrips()
    {
        var json = ReportWriter.ToJson(Report(Good() with { Fast = Measurement(0, 1, 0) }));

        Assert.Equal(json, ReportWriter.ToJson(ReportWriter.FromJson(json)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"postgresVersion\": \"18.7\"}")]
    public void FromJson_InvalidJson_ThrowsInvalidOperationWithAClearMessage(string json)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ReportWriter.FromJson(json));

        Assert.Contains("results", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToMarkdown_AllCasesPass_HasNoObservationsSection()
    {
        var markdown = ReportWriter.ToMarkdown(Report(Good()));

        Assert.DoesNotContain("Observaciones", markdown);
        Assert.EndsWith("| Sí |\n", markdown);
    }

    [Fact]
    public void ToMarkdown_WithoutCpuModel_LeavesTheCpuOut()
    {
        var report = Report(Good()) with { Machine = new MachineInfo("Linux", 4, null, 8L << 30) };

        var markdown = ReportWriter.ToMarkdown(report);

        Assert.Contains("- Máquina: Linux, 4 procesadores, memoria: 8.0 GB\n", markdown);
    }

    [Fact]
    public void ToMarkdown_SpeedupThatCannotBeComputed_ShowsADash()
    {
        var instant = Good() with { Fast = Measurement(0, 1, 0) };

        var markdown = ReportWriter.ToMarkdown(Report(instant));

        Assert.Contains("| 0.000 ms | — |", markdown);
    }

    [Fact]
    public void ToJson_UsesCamelCaseAndIncludesDerivedValues()
    {
        using var document = JsonDocument.Parse(ReportWriter.ToJson(Report(Good(), Bad())));
        var root = document.RootElement;

        Assert.Equal("18.7 (Debian 18.7-1.pgdg12+1)", root.GetProperty("postgresVersion").GetString());
        Assert.Equal(125000, root.GetProperty("scale").GetProperty("orderItems").GetInt64());
        Assert.Equal(2, root.GetProperty("warmup").GetInt32());
        Assert.Equal(3, root.GetProperty("settings").GetArrayLength());
        var cases = root.GetProperty("cases");
        Assert.Equal(2, cases.GetArrayLength());
        Assert.Equal(250.0, cases[0].GetProperty("speedup").GetDouble());
        Assert.True(cases[0].GetProperty("passed").GetBoolean());
        Assert.False(cases[1].GetProperty("passed").GetBoolean());
        Assert.Equal("ix_orders_customer_created", cases[0].GetProperty("fix").GetProperty("indexes")[0].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, cases[1].GetProperty("fix").ValueKind);
        Assert.Equal("Seq Scan", cases[0].GetProperty("slow").GetProperty("nodes")[0].GetProperty("nodeType").GetString());
        Assert.Contains("2026-11-26T15:30:00", root.GetProperty("generatedAtUtc").GetString());
    }

    [Fact]
    public void ToJson_InfiniteSpeedup_DoesNotThrow()
    {
        var instant = Good() with { Fast = Measurement(0, 1, 0) };

        var json = ReportWriter.ToJson(Report(instant));

        Assert.Contains("\"speedup\": \"Infinity\"", json);
    }

    [Fact]
    public void ParseCpuModel_ReadsTheFirstModelNameLine()
    {
        const string cpuInfo = "processor\t: 0\nvendor_id\t: GenuineIntel\nmodel name\t: Intel(R) Core(TM) i7 @ 2.60GHz\ncpu MHz\t\t: 2600\nprocessor\t: 1\nmodel name\t: Other\n";

        Assert.Equal("Intel(R) Core(TM) i7 @ 2.60GHz", MachineInfo.ParseCpuModel(cpuInfo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("processor\t: 0\nflags\t: fpu\n")]
    [InlineData("model name\t:\n")]
    public void ParseCpuModel_WithoutAModelName_ReturnsNull(string cpuInfo)
    {
        Assert.Null(MachineInfo.ParseCpuModel(cpuInfo));
    }
}
