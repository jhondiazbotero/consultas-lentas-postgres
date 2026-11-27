namespace QueryLab.Core;

/// <summary>A plan node a case expects to find: it holds when SOME node matches every field that is set.</summary>
public sealed record PlanExpectation(string NodeType, string? IndexName = null, string? Relation = null);
