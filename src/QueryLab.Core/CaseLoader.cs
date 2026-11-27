using System.Text.Json;
using System.Text.RegularExpressions;

namespace QueryLab.Core;

/// <summary>Reads the case folders (<c>cases/NN-slug/</c>) into <see cref="LabCase"/> values.</summary>
public static partial class CaseLoader
{
    private static readonly string[] RequiredFiles = ["case.json", "slow.sql", "fast.sql", "cleanup.sql", "README.md"];

    /// <summary>Loads every folder of <paramref name="casesDirectory"/> in name order; plain files are ignored.</summary>
    /// <exception cref="InvalidOperationException">A folder is not named <c>NN-slug</c>, or a case is incomplete or invalid; the message has the path.</exception>
    public static IReadOnlyList<LabCase> LoadAll(string casesDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(casesDirectory);
        if (!Directory.Exists(casesDirectory))
        {
            throw new InvalidOperationException($"The cases folder does not exist: {casesDirectory}");
        }

        return [.. Directory.EnumerateDirectories(casesDirectory)
            .Order(StringComparer.Ordinal)
            .Select(Load)];
    }

    /// <summary>Loads one case folder.</summary>
    /// <exception cref="InvalidOperationException">A required file is missing or <c>case.json</c> is not valid; the message has the path.</exception>
    public static LabCase Load(string caseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseDirectory);

        var directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(caseDirectory));
        var id = Path.GetFileName(directory);
        if (!IsCaseName(id))
        {
            throw new InvalidOperationException($"The folder name '{id}' is not a case name (NN-slug, lower case): {directory}");
        }

        foreach (var file in RequiredFiles)
        {
            var path = Path.Combine(directory, file);
            if (!File.Exists(path))
            {
                throw new InvalidOperationException($"Required file missing: {path}");
            }
        }

        var jsonPath = Path.Combine(directory, "case.json");
        var (title, ordered, slowExpected, fastExpected) = ReadDefinition(jsonPath);

        return new LabCase(
            id,
            title,
            ordered,
            slowExpected,
            fastExpected,
            ReadOptional(directory, "prepare.sql"),
            ReadOptional(directory, "params.sql"),
            File.ReadAllText(Path.Combine(directory, "slow.sql")),
            ReadOptional(directory, "fix.sql"),
            File.ReadAllText(Path.Combine(directory, "fast.sql")),
            File.ReadAllText(Path.Combine(directory, "cleanup.sql")));
    }

    private static bool IsCaseName(string name) => CaseNamePattern().IsMatch(name);

    [GeneratedRegex(@"^\d{2}-[a-z0-9-]+$")]
    private static partial Regex CaseNamePattern();

    private static string? ReadOptional(string directory, string file)
    {
        var path = Path.Combine(directory, file);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    private static (string Title, bool Ordered, IReadOnlyList<PlanExpectation> Slow, IReadOnlyList<PlanExpectation> Fast) ReadDefinition(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("the document must be a JSON object");
            }

            var title = root.TryGetProperty("title", out var titleElement) && titleElement.ValueKind == JsonValueKind.String
                ? titleElement.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new InvalidOperationException("\"title\" is required and must be a non-empty string");
            }

            if (!root.TryGetProperty("ordered", out var orderedElement) || orderedElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new InvalidOperationException("\"ordered\" is required and must be true or false");
            }

            return (
                title,
                orderedElement.GetBoolean(),
                ReadExpectations(root, "slowPlanMustContain"),
                ReadExpectations(root, "fastPlanMustContain"));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new InvalidOperationException($"Invalid case definition {path}: {exception.Message}", exception);
        }
    }

    private static List<PlanExpectation> ReadExpectations(JsonElement root, string name)
    {
        var expectations = new List<PlanExpectation>();
        if (!root.TryGetProperty(name, out var list))
        {
            return expectations;
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException($"\"{name}\" must be an array");
        }

        foreach (var item in list.EnumerateArray())
        {
            var expectation = new PlanExpectation(ReadString(item, "nodeType"), ReadString(item, "indexName"), ReadString(item, "relation"));
            if (expectation is { NodeType: null, IndexName: null, Relation: null })
            {
                throw new InvalidOperationException($"every item of \"{name}\" needs a \"nodeType\", an \"indexName\" or a \"relation\"");
            }

            expectations.Add(expectation);
        }

        return expectations;
    }

    private static string? ReadString(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
