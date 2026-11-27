namespace QueryLab.Core;

/// <summary>A plan node a case expects to find: it holds when SOME node matches every field that is set (at least one is).</summary>
public sealed record PlanExpectation(string? NodeType = null, string? IndexName = null, string? Relation = null);
