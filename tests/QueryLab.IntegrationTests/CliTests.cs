using QueryLab.Runner;

namespace QueryLab.IntegrationTests;

/// <summary>The command line without a database: usage, missing connection and the promise never to print the password.</summary>
public sealed class CliTests
{
    private const string Password = "SECRET123";

    private static async Task<(int Code, string Output, string Error)> RunAsync(string[] args, string? connection)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var environment = new CliEnvironment(
            name => name == Cli.ConnectionVariable ? connection : null,
            output,
            error,
            TimeProvider.System,
            AppContext.BaseDirectory);

        var code = await Cli.RunAsync(args, environment, TestContext.Current.CancellationToken);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public async Task Help_PrintsTheUsageAndExitsWithZero()
    {
        var (code, output, _) = await RunAsync([], connection: null);

        Assert.Equal(0, code);
        Assert.Contains("querylab seed --scale ci|full", output);
    }

    [Theory]
    [InlineData("seed", "--scale", "ci")]
    [InlineData("run")]
    public async Task MissingConnectionVariable_ExitsWithTwoAndSaysWhich(params string[] args)
    {
        var (code, _, error) = await RunAsync(args, connection: null);

        Assert.Equal(2, code);
        Assert.Contains("QUERYLAB_CONNECTION", error);
    }

    [Fact]
    public async Task RunWithCaseButWithoutOut_ExitsWithTwoAndExplainsWhy()
    {
        var (code, _, error) = await RunAsync(["run", "--case", "01"], connection: $"Host=localhost;Username=u;Password={Password}");

        Assert.Equal(2, code);
        Assert.Contains("--case writes a partial report; give it its own --out so results/ keeps the full run", error);
    }

    [Fact]
    public async Task BadArguments_ExitWithTwoAndShowTheUsage()
    {
        var (code, _, error) = await RunAsync(["run", "--nope"], connection: null);

        Assert.Equal(2, code);
        Assert.Contains("Unknown option '--nope'", error);
        Assert.Contains("Usage:", error);
    }

    [Fact]
    public async Task ConnectionStringThatDoesNotParse_ExitsWithTwoAndDoesNotEchoIt()
    {
        var (code, output, error) = await RunAsync(["run"], $"Host=h;Password={Password};Bogus Option=1");

        Assert.Equal(2, code);
        Assert.DoesNotContain(Password, output + error);
        Assert.Contains("not a valid connection string", error);
    }

    [Theory]
    [InlineData("run")]
    [InlineData("seed")]
    public async Task UnreachableDatabase_FailsWithThreeShowingOnlyHostPortAndDatabase(string command)
    {
        var connection = $"Host=127.0.0.1;Port=1;Database=labdb;Username=lab;Password={Password};Timeout=2;Pooling=false";
        string[] args = command == "seed" ? ["seed", "--scale", "ci"] : ["run"];

        var (code, output, error) = await RunAsync(args, connection);

        Assert.Equal(3, code);
        Assert.DoesNotContain(Password, output + error);
        Assert.Contains("127.0.0.1:1/labdb", output + error);
    }
}
