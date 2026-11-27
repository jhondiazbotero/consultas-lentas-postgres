namespace QueryLab.Core.Tests;

/// <summary>A fixed report for the tests that turn results into documentation.</summary>
internal static class TestReports
{
    public static QueryMeasurement Measurement(double median, long hit, long read, int rows = 20, double? min = null, double? max = null)
        => new(median, min ?? median, max ?? median, [median], 0.1, hit, read, rows, [new PlanNode("Seq Scan", null, "orders")], "plan text");

    public static LabReport Report(params CaseResult[] cases) => new(
        new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero),
        "18.7 (Debian 18.7-1.pgdg12+1)",
        new ScaleCounts(10000, 2000, 50000, 125000),
        new MachineInfo("Ubuntu 26.04 LTS", 8, "Test CPU @ 3.00GHz", 16_642_998_272),
        SessionSettings.Descriptions,
        2,
        10,
        cases);

    public static CaseResult Good() => new(
        "01-missing-fk-index",
        "Llave foránea sin índice",
        Measurement(12.5, 461, 0, min: 12.1, max: 13.75),
        Measurement(0.05, 8, 3, min: 0.04, max: 0.061),
        new FixMeasurement(123.456, [new CreatedIndex("ix_orders_customer_created", 1_572_864)]),
        new ComparisonResult(true, null),
        [],
        []);

    public static CaseResult NoFix() => new(
        "05-deep-offset",
        "Paginación profunda con OFFSET",
        Measurement(393.34, 903_411, 0, rows: 20),
        Measurement(0.03, 50, 3, rows: 20),
        null,
        new ComparisonResult(false, "Row 1 differs"),
        [],
        []);

    public static CaseResult TwoIndexes() => new(
        "07-covering-index",
        "Índice | que cubre",
        Measurement(1462.49, 142, 0),
        Measurement(0.015, 5, 0),
        new FixMeasurement(1462.49, [new CreatedIndex("ix_a", 148_700_000), new CreatedIndex("ix_b", 2048)]),
        new ComparisonResult(true, null),
        [],
        []);
}
