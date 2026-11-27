namespace QueryLab.Core;

/// <summary>A case read from its folder: the slow query, the fix, the fast query and what the plans must show.</summary>
public sealed record LabCase(
    string Id,
    string Title,
    bool Ordered,
    IReadOnlyList<PlanExpectation> SlowPlanMustContain,
    IReadOnlyList<PlanExpectation> FastPlanMustContain,
    string? PrepareSql,
    string? ParamsSql,
    string SlowSql,
    string? FixSql,
    string FastSql,
    string CleanupSql);
