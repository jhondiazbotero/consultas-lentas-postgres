namespace QueryLab.Core.Tests;

public sealed class StatsTests
{
    [Fact]
    public void Median_OddCount_ReturnsTheMiddleValue()
    {
        Assert.Equal(3.0, Stats.Median([5.0, 1.0, 3.0]));
    }

    [Fact]
    public void Median_EvenCount_ReturnsTheAverageOfTheTwoMiddleValues()
    {
        Assert.Equal(2.5, Stats.Median([4.0, 1.0, 3.0, 2.0]));
    }

    [Fact]
    public void Median_SingleValue_ReturnsIt()
    {
        Assert.Equal(7.25, Stats.Median([7.25]));
    }

    [Fact]
    public void Median_DoesNotModifyTheInput()
    {
        double[] values = [3.0, 1.0, 2.0];

        Stats.Median(values);

        Assert.Equal([3.0, 1.0, 2.0], values);
    }

    [Fact]
    public void Median_IgnoresOutliers()
    {
        Assert.Equal(10.0, Stats.Median([10.0, 10.0, 10.0, 9000.0, 0.1]));
    }

    [Fact]
    public void MinAndMax_ReturnTheExtremes()
    {
        double[] values = [4.0, 1.5, 9.0, 2.0];

        Assert.Equal(1.5, Stats.Min(values));
        Assert.Equal(9.0, Stats.Max(values));
    }

    [Fact]
    public void AllFunctions_EmptyList_ThrowArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Stats.Median([]));
        Assert.Throws<ArgumentException>(() => Stats.Min([]));
        Assert.Throws<ArgumentException>(() => Stats.Max([]));
    }
}
