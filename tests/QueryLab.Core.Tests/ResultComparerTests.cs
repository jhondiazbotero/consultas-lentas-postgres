namespace QueryLab.Core.Tests;

public sealed class ResultComparerTests
{
    private static object?[] Row(params object?[] values) => values;

    [Fact]
    public void Compare_SameRowsSameOrder_AreEquivalent()
    {
        var result = ResultComparer.Compare([Row(1L, "a"), Row(2L, "b")], [Row(1L, "a"), Row(2L, "b")], ordered: true);

        Assert.True(result.Equivalent);
        Assert.Null(result.FirstDifference);
    }

    [Fact]
    public void Compare_Ordered_SameRowsInAnotherOrder_AreDifferentAndSayWhichRow()
    {
        var result = ResultComparer.Compare([Row(1L, "a"), Row(2L, "b")], [Row(2L, "b"), Row(1L, "a")], ordered: true);

        Assert.False(result.Equivalent);
        Assert.Contains("Row 1", result.FirstDifference);
        Assert.Contains("1 | a", result.FirstDifference);
        Assert.Contains("2 | b", result.FirstDifference);
    }

    [Fact]
    public void Compare_Unordered_SameRowsInAnotherOrder_AreEquivalent()
    {
        var result = ResultComparer.Compare([Row(1L, "a"), Row(2L, "b")], [Row(2L, "b"), Row(1L, "a")], ordered: false);

        Assert.True(result.Equivalent);
    }

    [Fact]
    public void Compare_Unordered_DuplicatesCount()
    {
        var result = ResultComparer.Compare([Row(1L), Row(1L), Row(2L)], [Row(1L), Row(2L), Row(2L)], ordered: false);

        Assert.False(result.Equivalent);
        Assert.NotNull(result.FirstDifference);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Compare_DifferentRowCount_ReportsBothCounts(bool ordered)
    {
        var result = ResultComparer.Compare([Row(1L), Row(2L)], [Row(1L)], ordered);

        Assert.False(result.Equivalent);
        Assert.Contains("2", result.FirstDifference);
        Assert.Contains("1", result.FirstDifference);
        Assert.Contains("count", result.FirstDifference, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compare_NullAndDbNull_AreTheSameValue()
    {
        var result = ResultComparer.Compare([Row(1L, null)], [Row(1L, DBNull.Value)], ordered: true);

        Assert.True(result.Equivalent);
    }

    [Fact]
    public void Compare_NullAgainstEmptyString_AreDifferent()
    {
        var result = ResultComparer.Compare([Row((object?)null)], [Row("")], ordered: true);

        Assert.False(result.Equivalent);
    }

    [Fact]
    public void Compare_NullAgainstTheTextNull_AreDifferent()
    {
        var result = ResultComparer.Compare([Row((object?)null)], [Row("NULL")], ordered: true);

        Assert.False(result.Equivalent);
    }

    [Fact]
    public void Compare_DecimalsWithDifferentScale_AreEquivalent()
    {
        var result = ResultComparer.Compare([Row(10.50m)], [Row(10.5m)], ordered: true);

        Assert.True(result.Equivalent);
    }

    [Fact]
    public void Compare_DecimalsThatDiffer_AreDifferentWithBothValues()
    {
        var result = ResultComparer.Compare([Row(10.50m)], [Row(10.51m)], ordered: true);

        Assert.False(result.Equivalent);
        Assert.Contains("10.5", result.FirstDifference);
        Assert.Contains("10.51", result.FirstDifference);
    }

    [Fact]
    public void Compare_SameInstantInDifferentOffsets_AreEquivalent()
    {
        var utc = new DateTimeOffset(2026, 3, 1, 15, 0, 0, TimeSpan.Zero);
        var bogota = new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.FromHours(-5));

        var result = ResultComparer.Compare([Row(utc)], [Row(bogota)], ordered: true);

        Assert.True(result.Equivalent);
    }

    [Fact]
    public void Compare_UtcDateTimeAndDateTimeOffset_AreEquivalent()
    {
        var instant = new DateTime(2026, 3, 1, 15, 0, 0, DateTimeKind.Utc);

        var result = ResultComparer.Compare([Row(instant)], [Row(new DateTimeOffset(instant))], ordered: true);

        Assert.True(result.Equivalent);
    }

    [Fact]
    public void Compare_DifferentInstants_ShowIso8601UtcInTheDifference()
    {
        var a = new DateTimeOffset(2026, 3, 1, 15, 0, 0, TimeSpan.Zero);
        var b = a.AddMilliseconds(1);

        var result = ResultComparer.Compare([Row(a)], [Row(b)], ordered: true);

        Assert.False(result.Equivalent);
        Assert.Contains("2026-03-01T15:00:00Z", result.FirstDifference);
        Assert.Contains("2026-03-01T15:00:00.001Z", result.FirstDifference);
    }

    [Fact]
    public void Compare_BothEmpty_AreEquivalent()
    {
        Assert.True(ResultComparer.Compare([], [], ordered: true).Equivalent);
        Assert.True(ResultComparer.Compare([], [], ordered: false).Equivalent);
    }

    [Fact]
    public void Compare_DifferentColumnCount_AreDifferent()
    {
        var result = ResultComparer.Compare([Row(1L, "a")], [Row(1L)], ordered: true);

        Assert.False(result.Equivalent);
    }

    [Fact]
    public void Compare_TextWithSeparatorsCannotFakeAnotherRow()
    {
        var result = ResultComparer.Compare([Row("a | b", "c")], [Row("a", "b | c")], ordered: true);

        Assert.False(result.Equivalent);
    }
}
