namespace QueryLab.Core.Tests;

public sealed class CliArgumentsTests
{
    [Theory]
    [InlineData]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public void Parse_NoCommandOrHelp_IsHelp(params string[] args)
    {
        Assert.Equal(CliCommand.Help, CliArguments.Parse(args).Command);
    }

    [Theory]
    [InlineData("ci", SeedScale.Ci)]
    [InlineData("full", SeedScale.Full)]
    public void Parse_Seed_ReadsTheScale(string text, SeedScale expected)
    {
        var arguments = CliArguments.Parse(["seed", "--scale", text]);

        Assert.Equal(CliCommand.Seed, arguments.Command);
        Assert.Equal(expected, arguments.Scale);
    }

    [Fact]
    public void Parse_RunWithoutOptions_UsesTheDefaults()
    {
        var arguments = CliArguments.Parse(["run"]);

        Assert.Equal(new CliArguments(CliCommand.Run, SeedScale.Ci, null, 10, 2, "results"), arguments);
    }

    [Fact]
    public void Parse_RunWithAllOptions_ReadsThemInAnyOrder()
    {
        var arguments = CliArguments.Parse(["run", "--out", "tmp/out", "--warmup", "0", "--case", "03", "--runs", "5"]);

        Assert.Equal(CliCommand.Run, arguments.Command);
        Assert.Equal("03", arguments.CasePrefix);
        Assert.Equal(5, arguments.Runs);
        Assert.Equal(0, arguments.Warmup);
        Assert.Equal("tmp/out", arguments.OutputDirectory);
    }

    [Theory]
    [InlineData(new[] { "seed" }, "--scale")]
    [InlineData(new[] { "seed", "--scale" }, "needs a value")]
    [InlineData(new[] { "seed", "--scale", "huge" }, "huge")]
    [InlineData(new[] { "seed", "--scale", "ci", "--scale", "full" }, "more than once")]
    [InlineData(new[] { "seed", "--case", "01" }, "Unknown option '--case'")]
    [InlineData(new[] { "run", "--verbose" }, "Unknown option '--verbose'")]
    [InlineData(new[] { "run", "--case" }, "--case needs a value")]
    [InlineData(new[] { "run", "--case", "--runs", "3" }, "--case needs a value")]
    [InlineData(new[] { "run", "--runs", "ten" }, "--runs")]
    [InlineData(new[] { "run", "--runs", "0" }, "--runs")]
    [InlineData(new[] { "run", "--runs", "-3" }, "--runs")]
    [InlineData(new[] { "run", "--warmup", "-1" }, "--warmup")]
    [InlineData(new[] { "run", "01" }, "Unexpected argument '01'")]
    [InlineData(new[] { "explode" }, "Unknown command 'explode'")]
    [InlineData(new[] { "help", "run" }, "help")]
    public void Parse_BadCommandLine_ThrowsWithTheProblemAndTheUsage(string[] args, string expected)
    {
        var exception = Assert.Throws<CliUsageException>(() => CliArguments.Parse(args));

        Assert.Contains(expected, exception.Message);
        Assert.Contains("Usage:", exception.Message);
        Assert.Contains("querylab seed --scale ci|full", exception.Message);
    }

    [Fact]
    public void Parse_WarmupZero_IsAccepted()
    {
        Assert.Equal(0, CliArguments.Parse(["run", "--warmup", "0"]).Warmup);
    }

    [Fact]
    public void CountsFor_GivesTheAgreedSizes()
    {
        Assert.Equal((10_000, 2_000, 50_000), CliArguments.CountsFor(SeedScale.Ci));
        Assert.Equal((200_000, 20_000, 1_000_000), CliArguments.CountsFor(SeedScale.Full));
    }
}
