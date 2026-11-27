using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QueryLab.Core;

/// <summary>Turns a <see cref="LabReport"/> into the JSON and the Markdown that get saved under <c>results/</c>.</summary>
public static class ReportWriter
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static string ToJson(LabReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, JsonOptions);
    }

    public static string ToMarkdown(LabReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var text = new StringBuilder();
        text.Append("# Informe de consultas lentas\n\n");
        text.Append(Invariant, $"- Fecha (UTC): {report.GeneratedAtUtc.UtcDateTime:yyyy-MM-dd HH:mm:ss}\n");
        text.Append(Invariant, $"- PostgreSQL: {report.PostgresVersion}\n");
        text.Append(Invariant, $"- Escala: {report.Scale.Customers} clientes, {report.Scale.Products} productos, {report.Scale.Orders} pedidos, {report.Scale.OrderItems} líneas de pedido\n");
        text.Append(Invariant, $"- Máquina: {report.Machine.OsDescription}, {report.Machine.ProcessorCount} procesadores, ");
        if (report.Machine.CpuModel is not null)
        {
            text.Append(Invariant, $"CPU: {report.Machine.CpuModel}, ");
        }

        text.Append(Invariant, $"memoria: {FormatSize(report.Machine.TotalMemoryBytes)}\n");
        text.Append(Invariant, $"- Ajustes de sesión: {string.Join(", ", report.Settings.Select(setting => $"`{setting}`"))}\n");
        text.Append(Invariant, $"- Calentamiento: {report.Warmup} ejecuciones; corridas medidas: {report.Runs} (se reporta la mediana)\n\n");

        text.Append("| Caso | Lenta (mediana) | Rápida (mediana) | Veces más rápida | Bloques lenta → rápida | Arreglo (tiempo · tamaño) | Mismo resultado |\n");
        text.Append("|---|---|---|---|---|---|---|\n");
        foreach (var result in report.Cases)
        {
            text.Append(Invariant, $"| {Row(result)} |\n");
        }

        var notes = report.Cases.SelectMany(Notes).ToList();
        if (notes.Count > 0)
        {
            text.Append("\n## Observaciones\n\n");
            foreach (var note in notes)
            {
                text.Append(Invariant, $"- {note}\n");
            }
        }

        return text.ToString();
    }

    private static string Row(CaseResult result)
    {
        var number = result.Id.Split('-')[0];
        var cells = new[]
        {
            $"{number} · {result.Title.Replace("|", "\\|", StringComparison.Ordinal)}",
            FormatMs(result.Slow.MedianMs),
            FormatMs(result.Fast.MedianMs),
            double.IsFinite(result.Speedup) ? FormatSpeedup(result.Speedup) : "—",
            $"{Blocks(result.Slow)} → {Blocks(result.Fast)}",
            result.Fix is null ? "—" : $"{FormatMs(result.Fix.DurationMs)} · {FormatSize(result.Fix.Indexes.Sum(index => index.Bytes))}",
            result.Comparison.Equivalent ? "Sí" : "No",
        };
        return string.Join(" | ", cells);
    }

    private static IEnumerable<string> Notes(CaseResult result)
    {
        if (!result.Comparison.Equivalent)
        {
            yield return $"{result.Id}: la consulta rápida no devuelve lo mismo que la lenta. {result.Comparison.FirstDifference}";
        }

        foreach (var missing in result.SlowMissing)
        {
            yield return $"{result.Id}: el plan de la consulta lenta no tiene el nodo esperado: {Describe(missing)}.";
        }

        foreach (var missing in result.FastMissing)
        {
            yield return $"{result.Id}: el plan de la consulta rápida no tiene el nodo esperado: {Describe(missing)}.";
        }
    }

    private static string Describe(PlanExpectation expectation)
    {
        var text = expectation.NodeType ?? "un nodo";
        if (expectation.Relation is not null)
        {
            text += $" sobre {expectation.Relation}";
        }

        return expectation.IndexName is null ? text : $"{text} con el índice {expectation.IndexName}";
    }

    private static long Blocks(QueryMeasurement measurement) => measurement.SharedHitBlocks + measurement.SharedReadBlocks;

    /// <summary>Milliseconds with two decimals (three under 1 ms), invariant format.</summary>
    public static string FormatMs(double milliseconds) => milliseconds.ToString(milliseconds < 1 ? "F3" : "F2", Invariant) + " ms";

    /// <summary>The "times faster" factor with one decimal and the × sign.</summary>
    public static string FormatSpeedup(double factor) => factor.ToString("F1", Invariant) + "×";

    /// <summary>A size in kB, MB or GB with one decimal.</summary>
    public static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => (bytes / (double)(1L << 30)).ToString("F1", Invariant) + " GB",
        >= 1L << 20 => (bytes / (double)(1L << 20)).ToString("F1", Invariant) + " MB",
        _ => (bytes / 1024.0).ToString("F1", Invariant) + " kB",
    };
}
