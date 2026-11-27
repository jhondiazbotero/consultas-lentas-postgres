using System.Globalization;

namespace QueryLab.Core;

/// <summary>The command the user asked for.</summary>
public enum CliCommand
{
    Help,
    Seed,
    Run,
    Docs,
}

/// <summary>Size of the data set <c>seed</c> generates.</summary>
public enum SeedScale
{
    Ci,
    Full,
}

/// <summary>The command line is wrong; the message says what and shows the usage.</summary>
public sealed class CliUsageException(string message) : Exception(message);

/// <summary>The parsed command line of the runner: <c>seed --scale ci|full</c> or <c>run [--case NN] [--runs N] [--warmup N] [--out DIR]</c> or <c>docs [--in FILE] [--check]</c>.</summary>
public sealed record CliArguments(
    CliCommand Command,
    SeedScale Scale = SeedScale.Ci,
    string? CasePrefix = null,
    int Runs = CliArguments.DefaultRuns,
    int Warmup = CliArguments.DefaultWarmup,
    string OutputDirectory = CliArguments.DefaultOutputDirectory,
    string? InputPath = null,
    bool Check = false)
{
    public const int DefaultRuns = 10;
    public const int DefaultWarmup = 2;
    public const string DefaultOutputDirectory = "results";

    public const string Usage = """
        QueryLab: slow-query laboratory for PostgreSQL

        Usage:
          querylab seed --scale ci|full
              Drops and recreates the shop schema, loads the generated data and runs VACUUM ANALYZE.
              ci = 10000 customers, 2000 products, 50000 orders; full = 200000, 20000, 1000000.
          querylab run [--case NN] [--runs 10] [--warmup 2] [--out results]
              Runs the cases (or the one whose folder starts with NN) and writes
              <out>/latest.json, <out>/latest.md and <out>/plans/<case>/{slow,fast}.txt.
              --case writes a partial report, so it requires its own --out.
          querylab docs [--in results/latest.json] [--check]
              Writes results/chart.svg and the generated sections of README.md and of each case README
              (between the <!-- results:start --> and <!-- measured:start --> markers) from the results file.
              With --check it writes nothing and exits with 1 when any of those files is out of date.
              It fails (exit 1) when a folder of cases/ is not in the results file. It does not need a connection.

        The connection (seed and run) comes from the QUERYLAB_CONNECTION environment variable.
        Exit codes: 0 all good, 1 a case did not pass or the documentation is out of date, 2 wrong usage or missing connection, 3 the command failed.
        """;

    /// <summary>Row counts <c>shop.seed</c> receives for this scale.</summary>
    public static (int Customers, int Products, int Orders) CountsFor(SeedScale scale) => scale switch
    {
        SeedScale.Ci => (10_000, 2_000, 50_000),
        SeedScale.Full => (200_000, 20_000, 1_000_000),
        _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, "Unknown scale."),
    };

    /// <exception cref="CliUsageException">Unknown command or option, or an option without a valid value.</exception>
    public static CliArguments Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
        {
            return args.Length > 1 ? throw Fail("The help command takes no arguments.") : new CliArguments(CliCommand.Help);
        }

        return args[0] switch
        {
            "seed" => ParseSeed(args[1..]),
            "run" => ParseRun(args[1..]),
            "docs" => ParseDocs(args[1..]),
            var other => throw Fail($"Unknown command '{other}'."),
        };
    }

    private static CliArguments ParseSeed(string[] args)
    {
        var options = ReadOptions(args, ["--scale"]);
        if (!options.TryGetValue("--scale", out var scale))
        {
            throw Fail("seed needs --scale ci|full.");
        }

        return new CliArguments(
            CliCommand.Seed,
            Scale: scale switch
            {
                "ci" => SeedScale.Ci,
                "full" => SeedScale.Full,
                _ => throw Fail($"Unknown scale '{scale}': use ci or full."),
            });
    }

    private static CliArguments ParseRun(string[] args)
    {
        var options = ReadOptions(args, ["--case", "--runs", "--warmup", "--out"]);
        if (options.ContainsKey("--case") && !options.ContainsKey("--out"))
        {
            throw Fail("--case writes a partial report; give it its own --out so results/ keeps the full run.");
        }

        return new CliArguments(
            CliCommand.Run,
            CasePrefix: options.GetValueOrDefault("--case"),
            Runs: ReadInt(options, "--runs", DefaultRuns, minimum: 1),
            Warmup: ReadInt(options, "--warmup", DefaultWarmup, minimum: 0),
            OutputDirectory: options.GetValueOrDefault("--out") ?? DefaultOutputDirectory);
    }

    private static CliArguments ParseDocs(string[] args)
    {
        var options = ReadOptions(args, ["--in"], flags: ["--check"]);
        return new CliArguments(CliCommand.Docs, InputPath: options.GetValueOrDefault("--in"), Check: options.ContainsKey("--check"));
    }

    /// <summary>Reads <c>--name value</c> pairs; the names in <paramref name="flags"/> take no value and are stored with an empty one.</summary>
    private static Dictionary<string, string> ReadOptions(string[] args, string[] known, string[]? flags = null)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            var name = args[i];
            var isFlag = flags is not null && flags.Contains(name);
            if (!isFlag && !known.Contains(name))
            {
                throw Fail(name.StartsWith('-') ? $"Unknown option '{name}'." : $"Unexpected argument '{name}'.");
            }

            if (isFlag)
            {
                if (!options.TryAdd(name, string.Empty))
                {
                    throw Fail($"The option {name} appears more than once.");
                }

                continue;
            }

            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw Fail($"The option {name} needs a value.");
            }

            if (!options.TryAdd(name, args[++i]))
            {
                throw Fail($"The option {name} appears more than once.");
            }
        }

        return options;
    }

    private static int ReadInt(Dictionary<string, string> options, string name, int fallback, int minimum)
    {
        if (!options.TryGetValue(name, out var text))
        {
            return fallback;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < minimum)
        {
            throw Fail($"The option {name} needs a whole number of at least {minimum}, not '{text}'.");
        }

        return value;
    }

    private static CliUsageException Fail(string problem) => new($"{problem}{Environment.NewLine}{Environment.NewLine}{Usage}");
}
