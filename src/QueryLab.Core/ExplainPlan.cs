using System.Text.Json;

namespace QueryLab.Core;

/// <summary>One node of the plan tree, flattened.</summary>
public sealed record PlanNode(string NodeType, string? IndexName, string? RelationName);

/// <summary>What the laboratory keeps from <c>EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)</c>.</summary>
public sealed class ExplainPlan
{
    private ExplainPlan(double executionMs, double planningMs, long sharedHitBlocks, long sharedReadBlocks, IReadOnlyList<PlanNode> nodes)
    {
        ExecutionMs = executionMs;
        PlanningMs = planningMs;
        SharedHitBlocks = sharedHitBlocks;
        SharedReadBlocks = sharedReadBlocks;
        Nodes = nodes;
    }

    public double ExecutionMs { get; }

    public double PlanningMs { get; }

    /// <summary>Shared buffer hits of the root node (it includes the children).</summary>
    public long SharedHitBlocks { get; }

    /// <summary>Shared blocks the root node read from outside the cache.</summary>
    public long SharedReadBlocks { get; }

    /// <summary>Every node of the tree, parent before children.</summary>
    public IReadOnlyList<PlanNode> Nodes { get; }

    /// <summary>Reads the document PostgreSQL returns for <c>EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)</c>.</summary>
    /// <exception cref="ArgumentException">The text is not an EXPLAIN JSON document.</exception>
    public static ExplainPlan Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("The text is not valid JSON.", nameof(json), exception);
        }

        using (document)
        {
            if (document.RootElement is not { ValueKind: JsonValueKind.Array } array || array.GetArrayLength() == 0
                || array[0].ValueKind != JsonValueKind.Object
                || !array[0].TryGetProperty("Plan", out var root) || root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("Node Type", out _)
                || !array[0].TryGetProperty("Execution Time", out var execution)
                || !array[0].TryGetProperty("Planning Time", out var planning))
            {
                throw new ArgumentException(
                    "The JSON is not an EXPLAIN (ANALYZE, FORMAT JSON) document: it needs a Plan, a Planning Time and an Execution Time.",
                    nameof(json));
            }

            var nodes = new List<PlanNode>();
            Flatten(root, nodes);
            return new ExplainPlan(
                execution.GetDouble(),
                planning.GetDouble(),
                ReadBlocks(root, "Shared Hit Blocks"),
                ReadBlocks(root, "Shared Read Blocks"),
                nodes);
        }
    }

    /// <summary>True when some node matches every field the expectation sets.</summary>
    public bool Satisfies(PlanExpectation expectation)
    {
        ArgumentNullException.ThrowIfNull(expectation);

        return Nodes.Any(node =>
            (expectation.NodeType is null || node.NodeType == expectation.NodeType)
            && (expectation.IndexName is null || node.IndexName == expectation.IndexName)
            && (expectation.Relation is null || node.RelationName == expectation.Relation));
    }

    private static void Flatten(JsonElement element, List<PlanNode> nodes)
    {
        nodes.Add(new PlanNode(
            element.GetProperty("Node Type").GetString()!,
            ReadText(element, "Index Name"),
            ReadText(element, "Relation Name")));

        if (element.TryGetProperty("Plans", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                Flatten(child, nodes);
            }
        }
    }

    private static string? ReadText(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    // Without BUFFERS the field is missing: that counts as zero.
    private static long ReadBlocks(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : 0;
}
