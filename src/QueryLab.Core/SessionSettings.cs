using Npgsql;

namespace QueryLab.Core;

/// <summary>The fixed session settings every measuring connection gets, so the numbers do not depend on the server's defaults.</summary>
public static class SessionSettings
{
    private static readonly (string Name, string Value)[] Fixed =
    [
        ("TimeZone", "UTC"),
        ("jit", "off"),
        ("max_parallel_workers_per_gather", "0"),
    ];

    /// <summary>The settings as the report shows them (<c>TimeZone = 'UTC'</c>, <c>jit = off</c>...).</summary>
    public static IReadOnlyList<string> Descriptions { get; } =
    [
        "TimeZone = 'UTC'",
        "jit = off",
        "max_parallel_workers_per_gather = 0",
    ];

    /// <summary>Applies the settings to the connection for the rest of its session.</summary>
    public static async Task ApplyAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);

        foreach (var (name, value) in Fixed)
        {
            await SetAsync(connection, name, value, cancellationToken);
        }
    }

    internal static async Task SetAsync(NpgsqlConnection connection, string name, string value, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT set_config(@name, @value, false)", connection);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("value", value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
