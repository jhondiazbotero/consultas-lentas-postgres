using System.Globalization;
using System.Text;

namespace QueryLab.Core;

/// <summary>Builds the Markdown blocks the READMEs get from the results, so no figure is typed by hand.</summary>
public static class DocsWriter
{
    /// <summary>The block for the main README: one line about when and where it was measured, then the table of all the cases.</summary>
    public static string ResultsTable(LabReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Medido el {report.GeneratedAtUtc.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC con PostgreSQL {report.PostgresVersion}, ");
        text.Append($"sobre {ReportWriter.ScaleDescription(report.Scale)}, en {ReportWriter.MachineDescription(report.Machine)}.\n\n");
        text.Append(ReportWriter.ToTable(report));
        return text.ToString();
    }

    /// <summary>The block for the README of one case: the measures of both queries, the fix and whether they return the same rows.</summary>
    /// <exception cref="InvalidOperationException">The report has no case with that id.</exception>
    public static string CaseTable(LabReport report, string caseId)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        var result = report.Cases.FirstOrDefault(candidate => candidate.Id == caseId)
            ?? throw new InvalidOperationException(
                $"The report has no case '{caseId}'. Cases in the report: {string.Join(", ", report.Cases.Select(candidate => candidate.Id))}.");

        var text = new StringBuilder();
        text.Append("| Medida | Lenta | Rápida |\n");
        text.Append("|---|---|---|\n");
        text.Append($"| Mediana | {ReportWriter.FormatMs(result.Slow.MedianMs)} | {ReportWriter.FormatMs(result.Fast.MedianMs)} |\n");
        text.Append($"| Mínimo – máximo | {Range(result.Slow)} | {Range(result.Fast)} |\n");
        text.Append($"| Bloques leídos | {ReportWriter.FormatCount(Blocks(result.Slow))} | {ReportWriter.FormatCount(Blocks(result.Fast))} |\n");
        text.Append($"| Filas devueltas | {ReportWriter.FormatCount(result.Slow.RowCount)} | {ReportWriter.FormatCount(result.Fast.RowCount)} |\n");

        if (result.Fix is { } fix)
        {
            var duration = ReportWriter.FormatMs(fix.DurationMs);
            if (fix.Indexes.Count == 0)
            {
                text.Append($"\nArreglo: {duration}.\n");
            }

            foreach (var index in fix.Indexes)
            {
                text.Append($"\nArreglo: {duration}, índice `{index.Name}` de {ReportWriter.FormatSize(index.Bytes)}.\n");
            }
        }

        text.Append($"\nMismo resultado: {(result.Comparison.Equivalent ? "sí" : "no")}\n");
        return text.ToString();
    }

    private static long Blocks(QueryMeasurement measurement) => measurement.SharedHitBlocks + measurement.SharedReadBlocks;

    private static string Range(QueryMeasurement measurement)
    {
        var precise = measurement.MinMs < 1;
        return $"{ReportWriter.FormatMsNumber(measurement.MinMs, precise)} – {ReportWriter.FormatMsNumber(measurement.MaxMs, precise)} ms";
    }
}
