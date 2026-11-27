namespace QueryLab.Runner;

/// <summary>Everything the commands take from the outside world, so tests can feed them without a real process.</summary>
/// <param name="GetVariable">Reads an environment variable (null when it is not set).</param>
/// <param name="Output">Normal messages.</param>
/// <param name="Error">Errors.</param>
/// <param name="Clock">Source of the report date.</param>
/// <param name="StartDirectory">A folder inside the repository, used to find <c>db/</c> and <c>cases/</c>.</param>
public sealed record CliEnvironment(
    Func<string, string?> GetVariable,
    TextWriter Output,
    TextWriter Error,
    TimeProvider Clock,
    string StartDirectory);
