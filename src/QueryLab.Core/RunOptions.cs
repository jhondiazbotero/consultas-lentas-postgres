namespace QueryLab.Core;

/// <summary>How many times <see cref="CaseRunner"/> warms up and measures each query, and the longest a statement may run.</summary>
public sealed record RunOptions(int Warmup = 2, int Runs = 10, TimeSpan StatementTimeout = default)
{
    public static readonly TimeSpan DefaultStatementTimeout = TimeSpan.FromSeconds(120);

    public int Warmup { get; } = Warmup >= 0
        ? Warmup
        : throw new ArgumentOutOfRangeException(nameof(Warmup), Warmup, "Warmup cannot be negative.");

    public int Runs { get; } = Runs >= 1
        ? Runs
        : throw new ArgumentOutOfRangeException(nameof(Runs), Runs, "At least one measured run is needed.");

    /// <summary>Applied as <c>statement_timeout</c> to the session; the default (and any zero) is 120 seconds.</summary>
    public TimeSpan StatementTimeout { get; } = StatementTimeout > TimeSpan.Zero ? StatementTimeout : DefaultStatementTimeout;
}
