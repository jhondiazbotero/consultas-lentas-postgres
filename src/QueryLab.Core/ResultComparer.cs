using System.Collections;
using System.Globalization;

namespace QueryLab.Core;

/// <summary>Outcome of comparing two result sets: equal or not, and where they first differ.</summary>
public sealed record ComparisonResult(bool Equivalent, string? FirstDifference);

/// <summary>Compares the rows of the slow query against the rows of the fast one.</summary>
public static class ResultComparer
{
    // Never produced by a PostgreSQL text value (NUL is not allowed there), so NULL cannot be confused with a string.
    private const string NullMarker = "\0";

    private const string InstantFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

    public static ComparisonResult Compare(IReadOnlyList<object?[]> rowsA, IReadOnlyList<object?[]> rowsB, bool ordered)
    {
        ArgumentNullException.ThrowIfNull(rowsA);
        ArgumentNullException.ThrowIfNull(rowsB);

        if (rowsA.Count != rowsB.Count)
        {
            return Different($"Row count differs: {rowsA.Count} vs {rowsB.Count}.");
        }

        var a = rowsA.Select(Normalize).ToList();
        var b = rowsB.Select(Normalize).ToList();
        return ordered ? CompareOrdered(a, b) : CompareAsMultiset(a, b);
    }

    private static ComparisonResult CompareOrdered(List<string[]> a, List<string[]> b)
    {
        for (var i = 0; i < a.Count; i++)
        {
            if (!a[i].SequenceEqual(b[i], StringComparer.Ordinal))
            {
                return Different($"Row {i + 1} differs: [{Display(a[i])}] vs [{Display(b[i])}].");
            }
        }

        return new ComparisonResult(true, null);
    }

    private static ComparisonResult CompareAsMultiset(List<string[]> a, List<string[]> b)
    {
        var countsA = Count(a);
        var countsB = Count(b);

        foreach (var key in countsA.Keys.Concat(countsB.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            var inA = countsA.TryGetValue(key, out var rowA) ? rowA.Count : 0;
            var inB = countsB.TryGetValue(key, out var rowB) ? rowB.Count : 0;
            if (inA != inB)
            {
                var values = inA > 0 ? rowA.Values : rowB.Values;
                return Different($"Row [{Display(values)}] appears {inA} time(s) on one side and {inB} on the other.");
            }
        }

        return new ComparisonResult(true, null);
    }

    private static Dictionary<string, (int Count, string[] Values)> Count(List<string[]> rows)
    {
        var counts = new Dictionary<string, (int Count, string[] Values)>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            // Length-prefixed, so a text that contains the separator cannot look like two columns.
            var key = string.Concat(row.Select(value => $"{value.Length}:{value}"));
            counts[key] = counts.TryGetValue(key, out var seen) ? (seen.Count + 1, row) : (1, row);
        }

        return counts;
    }

    private static string[] Normalize(object?[] row) => [.. row.Select(NormalizeValue)];

    private static string NormalizeValue(object? value) => value switch
    {
        null or DBNull => NullMarker,
        string text => text,
        bool flag => flag ? "true" : "false",
        decimal number => (number / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        float number => number.ToString("R", CultureInfo.InvariantCulture),
        DateTimeOffset instant => instant.UtcDateTime.ToString(InstantFormat, CultureInfo.InvariantCulture),
        DateTime instant => ToUtc(instant).ToString(InstantFormat, CultureInfo.InvariantCulture),
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        byte[] bytes => Convert.ToHexString(bytes),
        IEnumerable items => "{" + string.Join(',', items.Cast<object?>().Select(NormalizeValue).Select(v => v == NullMarker ? "NULL" : v)) + "}",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? NullMarker,
    };

    // The session time zone is UTC, so a timestamp without zone (Kind unspecified) already is UTC.
    private static DateTime ToUtc(DateTime value) => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;

    private static string Display(string[] row) => string.Join(" | ", row.Select(v => v == NullMarker ? "NULL" : v));

    private static ComparisonResult Different(string message) => new(false, message);
}
