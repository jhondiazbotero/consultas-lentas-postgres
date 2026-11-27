using QueryLab.Runner;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

var environment = new CliEnvironment(
    Environment.GetEnvironmentVariable,
    Console.Out,
    Console.Error,
    TimeProvider.System,
    Directory.GetCurrentDirectory());

return await Cli.RunAsync(args, environment, cancellation.Token);
