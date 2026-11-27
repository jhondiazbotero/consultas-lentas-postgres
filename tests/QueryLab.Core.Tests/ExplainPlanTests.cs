namespace QueryLab.Core.Tests;

// The JSON files in TestData come from a real PostgreSQL 18.7 (ci scale), captured with
// EXPLAIN (ANALYZE, BUFFERS, TIMING OFF, FORMAT JSON).
public sealed class ExplainPlanTests
{
    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", name));

    [Fact]
    public void Parse_SeqScanPlan_ReadsTimingsAndRootBlocks()
    {
        var plan = ExplainPlan.Parse(Read("plan-seq-scan.json"));

        Assert.Equal(1.853, plan.ExecutionMs);
        Assert.Equal(0.085, plan.PlanningMs);
        Assert.Equal(461, plan.SharedHitBlocks);
        Assert.Equal(0, plan.SharedReadBlocks);
    }

    [Fact]
    public void Parse_SeqScanPlan_FlattensTheTreeParentFirst()
    {
        var plan = ExplainPlan.Parse(Read("plan-seq-scan.json"));

        Assert.Equal(
            [new PlanNode("Limit", null, null), new PlanNode("Sort", null, null), new PlanNode("Seq Scan", null, "orders")],
            plan.Nodes);
    }

    [Fact]
    public void Parse_PlanWithBitmapScan_ReadsReadBlocksFromTheRootNotFromPlanning()
    {
        var plan = ExplainPlan.Parse(Read("plan-index-scan.json"));

        // The file also has a "Planning" object with 46 hits and 1 read: those are not the root node's.
        Assert.Equal(8, plan.SharedHitBlocks);
        Assert.Equal(3, plan.SharedReadBlocks);
        Assert.Contains(new PlanNode("Bitmap Index Scan", "ix_orders_customer_created", null), plan.Nodes);
        Assert.Contains(new PlanNode("Bitmap Heap Scan", null, "orders"), plan.Nodes);
    }

    [Fact]
    public void Parse_IndexScanPlan_ReadsIndexNameAndRelation()
    {
        var plan = ExplainPlan.Parse(Read("plan-index-scan-pk.json"));

        Assert.Equal([new PlanNode("Index Scan", "orders_pkey", "orders")], plan.Nodes);
        Assert.Equal(0.015, plan.ExecutionMs);
        Assert.Equal(3, plan.SharedHitBlocks);
    }

    [Fact]
    public void Parse_JoinPlan_WalksEveryBranch()
    {
        var plan = ExplainPlan.Parse(Read("plan-hash-join.json"));

        Assert.Equal(["Sort", "Aggregate", "Hash Join", "Seq Scan", "Hash", "Seq Scan"], plan.Nodes.Select(node => node.NodeType));
        Assert.Equal(["orders", "customers"], plan.Nodes.Where(node => node.RelationName is not null).Select(node => node.RelationName));
        Assert.Equal(586, plan.SharedHitBlocks);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"Plan\": {}}")]
    [InlineData("[{\"Planning Time\": 1}]")]
    public void Parse_NotAnExplainDocument_ThrowsArgumentException(string json)
    {
        Assert.Throws<ArgumentException>(() => ExplainPlan.Parse(json));
    }

    [Fact]
    public void Satisfies_NodeTypeOnly_MatchesAnyNodeOfThatType()
    {
        var plan = ExplainPlan.Parse(Read("plan-seq-scan.json"));

        Assert.True(plan.Satisfies(new PlanExpectation("Seq Scan")));
        Assert.True(plan.Satisfies(new PlanExpectation("Sort")));
        Assert.False(plan.Satisfies(new PlanExpectation("Index Scan")));
    }

    [Fact]
    public void Satisfies_WithRelation_NeedsTheSameNodeToMatchBoth()
    {
        var plan = ExplainPlan.Parse(Read("plan-hash-join.json"));

        Assert.True(plan.Satisfies(new PlanExpectation("Seq Scan", Relation: "customers")));
        Assert.False(plan.Satisfies(new PlanExpectation("Seq Scan", Relation: "products")));
        Assert.False(plan.Satisfies(new PlanExpectation("Hash", Relation: "customers")));
    }

    [Fact]
    public void Satisfies_WithIndexName_ChecksTheNameOfThatNode()
    {
        var plan = ExplainPlan.Parse(Read("plan-index-scan-pk.json"));

        Assert.True(plan.Satisfies(new PlanExpectation("Index Scan", IndexName: "orders_pkey")));
        Assert.True(plan.Satisfies(new PlanExpectation("Index Scan", IndexName: "orders_pkey", Relation: "orders")));
        Assert.False(plan.Satisfies(new PlanExpectation("Index Scan", IndexName: "ix_other")));
        Assert.False(plan.Satisfies(new PlanExpectation("Index Only Scan", IndexName: "orders_pkey")));
    }

    [Fact]
    public void Satisfies_BitmapIndexScanIsNotAnIndexScan()
    {
        var plan = ExplainPlan.Parse(Read("plan-index-scan.json"));

        Assert.False(plan.Satisfies(new PlanExpectation("Index Scan", IndexName: "ix_orders_customer_created")));
        Assert.True(plan.Satisfies(new PlanExpectation("Bitmap Index Scan", IndexName: "ix_orders_customer_created")));
    }

    [Fact]
    public void Satisfies_WithoutNodeType_MatchesAnyNodeThatUsesTheIndex()
    {
        var plan = ExplainPlan.Parse(Read("plan-index-scan.json"));

        Assert.True(plan.Satisfies(new PlanExpectation(IndexName: "ix_orders_customer_created")));
        Assert.False(plan.Satisfies(new PlanExpectation(IndexName: "ix_other")));
    }
}
