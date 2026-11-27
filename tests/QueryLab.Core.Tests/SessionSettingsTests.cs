namespace QueryLab.Core.Tests;

public sealed class SessionSettingsTests
{
    [Fact]
    public void Descriptions_AreBuiltFromTheSameListThatIsApplied()
    {
        Assert.Equal(SessionSettings.Settings.Select(setting => setting.Describe()), SessionSettings.Descriptions);
    }

    [Fact]
    public void Descriptions_ReadAsTheReportShowsThem()
    {
        Assert.Equal(["TimeZone = 'UTC'", "jit = off", "max_parallel_workers_per_gather = 0"], SessionSettings.Descriptions);
    }

    [Theory]
    [InlineData("TimeZone", "UTC", true, "TimeZone = 'UTC'")]
    [InlineData("jit", "off", false, "jit = off")]
    public void Describe_QuotesTheValueOnlyWhenAsked(string name, string value, bool quoted, string expected)
    {
        Assert.Equal(expected, new SessionSetting(name, value, quoted).Describe());
    }
}
