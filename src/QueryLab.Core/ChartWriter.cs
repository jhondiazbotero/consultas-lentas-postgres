using System.Globalization;
using System.Text;

namespace QueryLab.Core;

/// <summary>
/// Draws the median time of every case as a self-contained SVG: a grey bar for the slow query and a green one for the fast query,
/// on a logarithmic scale from 0.01 ms to 1000 ms. The same report always gives the same file.
/// </summary>
public static class ChartWriter
{
    public const string Title = "Mediana de tiempo por consulta (escala logarítmica)";

    public const string SlowColor = "#9aa0a6";
    public const string FastColor = "#1e8e3e";

    private const int Width = 900;
    private const double PlotLeft = 340;
    private const double PlotWidth = 450;
    private const double LabelRight = 328;
    private const double Top = 84;
    private const double RowHeight = 46;
    private const double BarHeight = 15;
    private const double BarGap = 3;
    private const int MaxLabelLength = 47;

    // The axis goes from 10^MinExponent to 10^MaxExponent milliseconds.
    private const int MinExponent = -2;
    private const int MaxExponent = 3;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static readonly (double Value, string Label)[] Ticks =
    [
        (0.01, "0.01 ms"),
        (0.1, "0.1 ms"),
        (1, "1 ms"),
        (10, "10 ms"),
        (100, "100 ms"),
        (1000, "1000 ms"),
    ];

    public static string ToSvg(LabReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var rows = report.Cases.Count;
        var axisBottom = Top + (rows * RowHeight);
        var height = (int)Math.Ceiling(axisBottom + 34);

        var svg = new StringBuilder();
        svg.Append(Invariant, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{height}\" viewBox=\"0 0 {Width} {height}\" ");
        svg.Append("role=\"img\" aria-labelledby=\"chart-title chart-desc\" font-family=\"system-ui, sans-serif\">\n");
        svg.Append($"  <title id=\"chart-title\">{Escape(Title)}</title>\n");
        svg.Append($"  <desc id=\"chart-desc\">{Escape(Description(report))}</desc>\n");
        svg.Append(Invariant, $"  <rect width=\"{Width}\" height=\"{height}\" fill=\"#ffffff\"/>\n");
        svg.Append($"  <text x=\"24\" y=\"30\" font-size=\"18\" font-weight=\"600\" fill=\"#202124\">{Escape(Title)}</text>\n");
        AppendLegend(svg);
        AppendGrid(svg, axisBottom);

        for (var row = 0; row < rows; row++)
        {
            AppendRow(svg, report.Cases[row], Top + (row * RowHeight));
        }

        svg.Append("</svg>\n");
        return svg.ToString();
    }

    private static string Description(LabReport report)
    {
        var count = report.Cases.Count;
        var cases = count == 1 ? "1 caso" : $"{count.ToString(Invariant)} casos";
        return $"Barras horizontales con la mediana de tiempo, en milisegundos y en escala logarítmica, de la consulta lenta (gris) y de la rápida (verde) en {cases}. "
            + $"Medido el {report.GeneratedAtUtc.UtcDateTime.ToString("yyyy-MM-dd", Invariant)} con PostgreSQL {report.PostgresVersion}.";
    }

    private static void AppendLegend(StringBuilder svg)
    {
        svg.Append($"  <rect x=\"24\" y=\"44\" width=\"12\" height=\"12\" rx=\"2\" fill=\"{SlowColor}\"/>\n");
        svg.Append("  <text x=\"42\" y=\"54\" font-size=\"12\" fill=\"#3c4043\">Lenta</text>\n");
        svg.Append($"  <rect x=\"100\" y=\"44\" width=\"12\" height=\"12\" rx=\"2\" fill=\"{FastColor}\"/>\n");
        svg.Append("  <text x=\"118\" y=\"54\" font-size=\"12\" fill=\"#3c4043\">Rápida</text>\n");
    }

    private static void AppendGrid(StringBuilder svg, double axisBottom)
    {
        foreach (var (value, label) in Ticks)
        {
            var x = PlotLeft + Length(value);
            svg.Append(Invariant, $"  <line x1=\"{Num(x)}\" y1=\"{Num(Top - 6)}\" x2=\"{Num(x)}\" y2=\"{Num(axisBottom)}\" stroke=\"#dadce0\" stroke-width=\"1\"/>\n");
            svg.Append(Invariant, $"  <text x=\"{Num(x)}\" y=\"{Num(axisBottom + 18)}\" font-size=\"11\" text-anchor=\"middle\" fill=\"#5f6368\">{label}</text>\n");
        }
    }

    private static void AppendRow(StringBuilder svg, CaseResult result, double rowTop)
    {
        var slowY = rowTop + 6;
        var fastY = slowY + BarHeight + BarGap;
        var labelY = rowTop + 6 + ((BarHeight + BarGap + BarHeight) / 2) + 4;

        svg.Append(Invariant, $"  <text x=\"{Num(LabelRight)}\" y=\"{Num(labelY)}\" font-size=\"12\" text-anchor=\"end\" fill=\"#202124\">{Escape(CaseLabel(result))}</text>\n");
        AppendBar(svg, result.Slow.MedianMs, slowY, SlowColor);
        AppendBar(svg, result.Fast.MedianMs, fastY, FastColor);
    }

    private static void AppendBar(StringBuilder svg, double milliseconds, double y, string color)
    {
        var length = Math.Max(Length(milliseconds), 1);
        svg.Append(Invariant, $"  <rect x=\"{Num(PlotLeft)}\" y=\"{Num(y)}\" width=\"{Num(length)}\" height=\"15\" fill=\"{color}\"/>\n");
        svg.Append(Invariant, $"  <text x=\"{Num(PlotLeft + length + 6)}\" y=\"{Num(y + 12)}\" font-size=\"11\" fill=\"#3c4043\">{Escape(ReportWriter.FormatMs(milliseconds))}</text>\n");
    }

    /// <summary>The short name of a case: its number, a dot and its title, cut when it would not fit in the label column.</summary>
    private static string CaseLabel(CaseResult result)
    {
        var label = $"{result.Id.Split('-')[0]} · {result.Title}";
        return label.Length <= MaxLabelLength ? label : string.Concat(label.AsSpan(0, MaxLabelLength - 1), "…");
    }

    /// <summary>Distance from the left edge of the axis for a time in milliseconds; values outside the axis stay at its ends.</summary>
    private static double Length(double milliseconds)
    {
        if (!(milliseconds > 0))
        {
            return 0;
        }

        var exponent = Math.Clamp(Math.Log10(milliseconds), MinExponent, MaxExponent);
        return (exponent - MinExponent) / (MaxExponent - MinExponent) * PlotWidth;
    }

    private static string Num(double value) => value.ToString("0.#", Invariant);

    private static string Escape(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal);
}
