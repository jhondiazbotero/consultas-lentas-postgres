namespace QueryLab.Core.Tests;

public sealed class DocsWriterTests
{
    [Fact]
    public void ResultsTable_FixedReport_MatchesTheGoldenText()
    {
        var expected = """
            Medido el 2026-11-26 15:30:00 UTC con PostgreSQL 18.7 (Debian 18.7-1.pgdg12+1), sobre 10,000 clientes, 2,000 productos, 50,000 pedidos, 125,000 líneas de pedido, en Ubuntu 26.04 LTS, 8 procesadores, CPU: Test CPU @ 3.00GHz, memoria: 15.5 GB.

            | Caso | Lenta (mediana) | Rápida (mediana) | Veces más rápida | Bloques lenta → rápida | Arreglo (tiempo · tamaño) | Mismo resultado |
            |---|---|---|---|---|---|---|
            | 01 · Llave foránea sin índice | 12.50 ms | 0.050 ms | 250.0× | 461 → 11 | 123.46 ms · 1.5 MB | Sí |
            | 05 · Paginación profunda con OFFSET | 393.34 ms | 0.030 ms | 13,111.3× | 903,411 → 53 | — | No |

            """.ReplaceLineEndings("\n");

        var table = DocsWriter.ResultsTable(TestReports.Report(TestReports.Good(), TestReports.NoFix()));

        Assert.Equal(expected, table);
    }

    [Fact]
    public void ResultsTable_ReusesTheTableOfTheMarkdownReport()
    {
        var report = TestReports.Report(TestReports.Good(), TestReports.NoFix(), TestReports.TwoIndexes());

        Assert.Contains(ReportWriter.ToTable(report), DocsWriter.ResultsTable(report), StringComparison.Ordinal);
        Assert.Contains(ReportWriter.ToTable(report), ReportWriter.ToMarkdown(report), StringComparison.Ordinal);
    }

    [Fact]
    public void CaseTable_CaseWithFix_MatchesTheGoldenText()
    {
        var expected = """
            | Medida | Lenta | Rápida |
            |---|---|---|
            | Mediana | 12.50 ms | 0.050 ms |
            | Mínimo – máximo | 12.10 – 13.75 ms | 0.040 – 0.061 ms |
            | Bloques leídos | 461 | 11 |
            | Filas devueltas | 20 | 20 |

            Arreglo: 123.46 ms, índice `ix_orders_customer_created` de 1.5 MB.

            Mismo resultado: sí

            """.ReplaceLineEndings("\n");

        var table = DocsWriter.CaseTable(TestReports.Report(TestReports.Good(), TestReports.NoFix()), "01-missing-fk-index");

        Assert.Equal(expected, table);
    }

    [Fact]
    public void CaseTable_CaseWithoutFix_HasNoFixLineAndSaysWhenTheResultDiffers()
    {
        var table = DocsWriter.CaseTable(TestReports.Report(TestReports.Good(), TestReports.NoFix()), "05-deep-offset");

        Assert.DoesNotContain("Arreglo", table);
        Assert.Contains("| Bloques leídos | 903,411 | 53 |", table);
        Assert.EndsWith("Mismo resultado: no\n", table);
    }

    [Fact]
    public void CaseTable_FixWithTwoIndexes_HasOneLineForEach()
    {
        var table = DocsWriter.CaseTable(TestReports.Report(TestReports.TwoIndexes()), "07-covering-index");

        Assert.Contains("Arreglo: 1,462.49 ms, índice `ix_a` de 141.8 MB.\n", table);
        Assert.Contains("Arreglo: 1,462.49 ms, índice `ix_b` de 2.0 kB.\n", table);
        Assert.Contains("| Mediana | 1,462.49 ms | 0.015 ms |", table);
    }

    [Fact]
    public void CaseTable_UnknownCase_ThrowsAndNamesTheCaseAndTheOnesThatExist()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DocsWriter.CaseTable(TestReports.Report(TestReports.Good()), "99-nope"));

        Assert.Contains("99-nope", exception.Message);
        Assert.Contains("01-missing-fk-index", exception.Message);
    }
}
