using QueryLab.Core;

namespace QueryLab.Runner;

/// <summary>
/// The <c>docs</c> command: writes <c>results/chart.svg</c>, <c>latest.md</c> next to the input and the generated sections of the READMEs from the results file,
/// or, with <c>--check</c>, only reports which of those files would change. A case folder that is not in the report is an error in both modes.
/// </summary>
public static class DocsCommand
{
    public const string ResultsSection = "results";
    public const string CaseSection = "measured";

    /// <summary>A file the command owns (or part of it) and the text it should have.</summary>
    private sealed record Target(string Path, string Content);

    public static async Task<int> RunAsync(CliArguments arguments, CliEnvironment environment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(environment);

        try
        {
            var layout = Cli.FindLayout(environment);
            var input = arguments.InputPath is null
                ? Path.Combine(layout.Root, "results", "latest.json")
                : Path.GetFullPath(arguments.InputPath, environment.StartDirectory);

            var (targets, unmeasured) = await BuildTargetsAsync(layout, input, cancellationToken);
            if (unmeasured.Count > 0)
            {
                await environment.Error.WriteLineAsync(
                    $"The report {Path.GetRelativePath(layout.Root, input)} has no results for these case folders: {string.Join(", ", unmeasured)}. Run the cases again before generating the documentation.");
                return Cli.CaseFailed;
            }

            var outdated = new List<Target>();
            foreach (var target in targets)
            {
                if (!File.Exists(target.Path) || await File.ReadAllTextAsync(target.Path, cancellationToken) != target.Content)
                {
                    outdated.Add(target);
                }
            }

            return arguments.Check
                ? await CheckAsync(outdated, layout, input, environment)
                : await WriteAsync(outdated, layout, environment, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            await environment.Error.WriteLineAsync($"The docs command failed: {exception.Message}");
            return Cli.RunFailed;
        }
    }

    private static async Task<(IReadOnlyList<Target> Targets, IReadOnlyList<string> Unmeasured)> BuildTargetsAsync(RepositoryLayout layout, string input, CancellationToken cancellationToken)
    {
        LabReport report;
        try
        {
            report = ReportWriter.FromJson(await File.ReadAllTextAsync(input, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"{input}: {exception.Message}", exception);
        }

        var targets = new List<Target>
        {
            new(Path.Combine(layout.Root, "results", "chart.svg"), ChartWriter.ToSvg(report)),
            // Rewritten too, so its numbers follow the current format of the report.
            new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(input))!, "latest.md"), ReportWriter.ToMarkdown(report)),
        };
        targets.Add(await ReplaceSectionAsync(Path.Combine(layout.Root, "README.md"), ResultsSection, DocsWriter.ResultsTable(report), cancellationToken));

        var caseDirectories = Directory.Exists(layout.CasesDirectory)
            ? Directory.GetDirectories(layout.CasesDirectory).Order(StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();
        var unmeasured = new List<string>();
        foreach (var directory in caseDirectories)
        {
            var id = Path.GetFileName(directory);
            if (report.Cases.Any(result => result.Id == id))
            {
                targets.Add(await ReplaceSectionAsync(Path.Combine(directory, "README.md"), CaseSection, DocsWriter.CaseTable(report, id), cancellationToken));
            }
            else
            {
                unmeasured.Add(id);
            }
        }

        return (targets, unmeasured);
    }

    private static async Task<Target> ReplaceSectionAsync(string path, string section, string content, CancellationToken cancellationToken)
    {
        var text = await File.ReadAllTextAsync(path, cancellationToken);
        try
        {
            return new Target(path, MarkerSection.Replace(text, section, content));
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"{path}: {exception.Message}", exception);
        }
    }

    private static async Task<int> CheckAsync(List<Target> outdated, RepositoryLayout layout, string input, CliEnvironment environment)
    {
        if (outdated.Count == 0)
        {
            await environment.Output.WriteLineAsync($"The documentation matches {Path.GetRelativePath(layout.Root, input)}.");
            return Cli.Ok;
        }

        await environment.Error.WriteLineAsync($"The documentation does not match {Path.GetRelativePath(layout.Root, input)}. Out of date (run 'docs' to regenerate):");
        foreach (var target in outdated)
        {
            await environment.Error.WriteLineAsync($"  {Path.GetRelativePath(layout.Root, target.Path)}");
        }

        return Cli.CaseFailed;
    }

    private static async Task<int> WriteAsync(List<Target> outdated, RepositoryLayout layout, CliEnvironment environment, CancellationToken cancellationToken)
    {
        if (outdated.Count == 0)
        {
            await environment.Output.WriteLineAsync("Nothing to change: the documentation already matches the results.");
            return Cli.Ok;
        }

        foreach (var target in outdated)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target.Path)!);
            await File.WriteAllTextAsync(target.Path, target.Content, cancellationToken);
            await environment.Output.WriteLineAsync($"Updated {Path.GetRelativePath(layout.Root, target.Path)}");
        }

        return Cli.Ok;
    }
}
