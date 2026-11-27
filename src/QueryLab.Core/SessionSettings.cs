using Npgsql;

namespace QueryLab.Core;

/// <summary>One session setting: its name, its value and whether the report shows the value between quotes.</summary>
public sealed record SessionSetting(string Name, string Value, bool Quoted = false)
{
    /// <summary>The setting as the report shows it (<c>TimeZone = 'UTC'</c>, <c>jit = off</c>...).</summary>
    public string Describe() => Quoted ? $"{Name} = '{Value}'" : $"{Name} = {Value}";
}

/// <summary>The fixed session settings every measuring connection gets, so the numbers do not depend on the server's defaults.</summary>
public static class SessionSettings
{
    /// <summary>The single list the applied settings and the descriptions in the report both come from.</summary>
    public static IReadOnlyList<SessionSetting> Settings { get; } =
    [
        new("TimeZone", "UTC", Quoted: true),
        new("jit", "off"),
        new("max_parallel_workers_per_gather", "0"),
    ];

    /// <summary>The settings as the report shows them, in the same order they are applied.</summary>
    public static IReadOnlyList<string> Descriptions { get; } = [.. Settings.Select(setting => setting.Describe())];

    /// <summary>Applies the settings to the connection for the rest of its session.</summary>
    public static async Task ApplyAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);

        foreach (var setting in Settings)
        {
            await SetAsync(connection, setting.Name, setting.Value, cancellationToken);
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
