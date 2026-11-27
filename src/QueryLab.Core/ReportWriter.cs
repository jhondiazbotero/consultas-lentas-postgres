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
        RespectRequiredConstructorParameters = true,
    };

    public static string ToJson(LabReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, JsonOptions);
    }

    /// <summary>Reads the JSON that <see cref="ToJson"/> wrote.</summary>
    /// <exception cref="InvalidOperationException">The text is not a valid results file.</exception>
    public static LabReport FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            return JsonSerializer.Deserialize<LabReport>(json, JsonOptions)
                ?? throw new InvalidOperationException("The results file is empty (the JSON is null).");
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The results file is not a valid report: {exception.Message}", exception);
        }
    }

    public static string ToMarkdown(LabReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var text = new StringBuilder();
        text.Append("# Informe de consultas lentas\n\n");
        text.Append(Invariant, $"- Fecha (UTC): {report.GeneratedAtUtc.UtcDateTime:yyyy-MM-dd HH:mm:ss}\n");
        text.Append(Invariant, $"- PostgreSQL: {report.PostgresVersion}\n");
        text.Append(Invariant, $"- Escala: {ScaleDescription(report.Scale)}\n");
        text.Append(Invariant, $"- Máquina: {MachineDescription(report.Machine)}\n");
        text.Append(Invariant, $"- Ajustes de sesión: {string.Join(", ", report.Settings.Select(setting => $"`{setting}`"))}\n");
        text.Append(Invariant, $"- Calentamiento: {report.Warmup} ejecuciones; corridas medidas: {report.Runs} (se reporta la mediana)\n\n");

        text.Append(ToTable(report));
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

    /// <summary>The Markdown table with one row per case (header, separator and rows, each line ending in a line feed).</summary>
    public static string ToTable(LabReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var table = new StringBuilder();
        table.Append("| Caso | Lenta (mediana) | Rápida (mediana) | Veces más rápida | Bloques lenta → rápida | Arreglo (tiempo · tamaño) | Mismo resultado |\n");
        table.Append("|---|---|---|---|---|---|---|\n");
        foreach (var result in report.Cases)
        {
            table.Append(Invariant, $"| {Row(result)} |\n");
        }

        return table.ToString();
    }

    /// <summary>The row counts as text, for example <c>10,000 clientes, 2,000 productos, 50,000 pedidos, 125,000 líneas de pedido</c>.</summary>
    public static string ScaleDescription(ScaleCounts scale)
    {
        ArgumentNullException.ThrowIfNull(scale);
        return $"{FormatCount(scale.Customers)} clientes, {FormatCount(scale.Products)} productos, {FormatCount(scale.Orders)} pedidos, {FormatCount(scale.OrderItems)} líneas de pedido";
    }

    /// <summary>The machine as text: system, processors, CPU model (when known) and memory.</summary>
    public static string MachineDescription(MachineInfo machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        var cpu = machine.CpuModel is null ? string.Empty : $"CPU: {machine.CpuModel}, ";
        return $"{machine.OsDescription}, {machine.ProcessorCount.ToString(Invariant)} procesadores, {cpu}memoria: {FormatSize(machine.TotalMemoryBytes)}";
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
            $"{FormatCount(Blocks(result.Slow))} → {FormatCount(Blocks(result.Fast))}",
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

    /// <summary>Milliseconds with two decimals (three under 1 ms), comma for thousands from 1000 ms, invariant format.</summary>
    public static string FormatMs(double milliseconds) => FormatMsNumber(milliseconds, precise: milliseconds < 1) + " ms";

    /// <summary>The number of <see cref="FormatMs"/> without the unit; <paramref name="precise"/> asks for three decimals instead of two.</summary>
    public static string FormatMsNumber(double milliseconds, bool precise)
        => milliseconds.ToString(milliseconds >= 1000 ? "N2" : precise ? "F3" : "F2", Invariant);

    /// <summary>A whole number with a comma as thousands separator.</summary>
    public static string FormatCount(long count) => count.ToString("N0", Invariant);

    /// <summary>The "times faster" factor with one decimal and the × sign.</summary>
    public static string FormatSpeedup(double factor) => factor.ToString(factor >= 1000 ? "N1" : "F1", Invariant) + "×";

    /// <summary>A size in kB, MB or GB with one decimal.</summary>
    public static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => (bytes / (double)(1L << 30)).ToString("F1", Invariant) + " GB",
        >= 1L << 20 => (bytes / (double)(1L << 20)).ToString("F1", Invariant) + " MB",
        _ => (bytes / 1024.0).ToString("F1", Invariant) + " kB",
    };
}
