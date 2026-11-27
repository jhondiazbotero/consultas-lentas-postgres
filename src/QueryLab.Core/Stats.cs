namespace QueryLab.Core;

/// <summary>Small descriptive statistics over a list of timings.</summary>
public static class Stats
{
    /// <summary>Middle value of the sorted list; with an even count, the average of the two in the middle.</summary>
    public static double Median(IReadOnlyList<double> values)
    {
        RequireValues(values);

        var sorted = values.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2.0;
    }

    public static double Min(IReadOnlyList<double> values)
    {
        RequireValues(values);
        return values.Min();
    }

    public static double Max(IReadOnlyList<double> values)
    {
        RequireValues(values);
        return values.Max();
    }

    private static void RequireValues(IReadOnlyList<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            throw new ArgumentException("At least one value is required.", nameof(values));
        }
    }
}
