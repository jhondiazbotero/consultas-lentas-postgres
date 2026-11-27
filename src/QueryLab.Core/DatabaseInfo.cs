using Npgsql;

namespace QueryLab.Core;

/// <summary>Reads from the database what the report needs to say about it.</summary>
public static class DatabaseInfo
{
    /// <summary>The server version as PostgreSQL reports it, for example <c>18.7 (Debian 18.7-1.pgdg12+1)</c>.</summary>
    public static async Task<string> ReadPostgresVersionAsync(NpgsqlDataSource dataSource, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        await using var command = dataSource.CreateCommand("SHOW server_version");
        return (string)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>Exact row counts of the four tables.</summary>
    public static async Task<ScaleCounts> ReadScaleAsync(NpgsqlDataSource dataSource, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        await using var command = dataSource.CreateCommand(
            """
            SELECT (SELECT count(*) FROM shop.customers),
                   (SELECT count(*) FROM shop.products),
                   (SELECT count(*) FROM shop.orders),
                   (SELECT count(*) FROM shop.order_items)
            """);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return new ScaleCounts(reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3));
    }
}
