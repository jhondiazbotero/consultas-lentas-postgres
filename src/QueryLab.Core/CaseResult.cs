namespace QueryLab.Core;

/// <summary>What was measured for one query (slow or fast): timings of the runs, blocks of the last one, and its plan.</summary>
public sealed record QueryMeasurement(
    double MedianMs,
    double MinMs,
    double MaxMs,
    IReadOnlyList<double> ExecutionMs,
    double PlanningMedianMs,
    long SharedHitBlocks,
    long SharedReadBlocks,
    int RowCount,
    IReadOnlyList<PlanNode> Nodes,
    string PlanText);

/// <summary>An index that did not exist before the fix and does after it.</summary>
public sealed record CreatedIndex(string Name, long Bytes);

/// <summary>How long the fix took and which indexes it left.</summary>
public sealed record FixMeasurement(double DurationMs, IReadOnlyList<CreatedIndex> Indexes);

/// <summary>The outcome of one case: both measurements, the fix, the comparison of the rows and the missing plan nodes.</summary>
public sealed record CaseResult(
    string Id,
    string Title,
    QueryMeasurement Slow,
    QueryMeasurement Fast,
    FixMeasurement? Fix,
    ComparisonResult Comparison,
    IReadOnlyList<PlanExpectation> SlowMissing,
    IReadOnlyList<PlanExpectation> FastMissing)
{
    /// <summary>Slow median divided by fast median.</summary>
    public double Speedup => Fast.MedianMs > 0 ? Slow.MedianMs / Fast.MedianMs : double.PositiveInfinity;

    /// <summary>The rows are equivalent and no expected plan node is missing.</summary>
    public bool Passed => Comparison.Equivalent && SlowMissing.Count == 0 && FastMissing.Count == 0;
}
