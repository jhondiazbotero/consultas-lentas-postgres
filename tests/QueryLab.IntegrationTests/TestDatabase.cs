using System.Diagnostics;
using Npgsql;
using QueryLab.Core;

namespace QueryLab.IntegrationTests;

/// <summary>A database created just for one test, with the schema and the seed function applied.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public const int Customers = 10_000;
    public const int Products = 2_000;
    public const int Orders = 50_000;

    private static readonly string[] Tables = ["customers", "products", "orders", "order_items"];

    private readonly NpgsqlDataSource _dataSource;
    private readonly NpgsqlDataSource _admin;
    private readonly string _name;

    private TestDatabase(NpgsqlDataSource admin, NpgsqlDataSource dataSource, string name, string connectionString)
    {
        _admin = admin;
        _dataSource = dataSource;
        _name = name;
        ConnectionString = connectionString;
    }

    /// <summary>The connection string of this database, as the runner would receive it in its environment variable.</summary>
    public string ConnectionString { get; }

    public NpgsqlDataSource DataSource => _dataSource;

    /// <summary>How long the last call to <see cref="SeedAsync"/> took, VACUUM ANALYZE included.</summary>
    public TimeSpan LastSeedDuration { get; private set; }

    /// <summary>A database with nothing in it (no schema, no seed function): the <c>seed</c> command has to build everything.</summary>
    public static Task<TestDatabase> CreateBareAsync(PostgresFixture fixture) => CreateAsync(fixture, applySchema: false);

    public static async Task<TestDatabase> CreateAsync(PostgresFixture fixture, bool applySchema = true)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var layout = RepositoryLayout.FromDirectory(AppContext.BaseDirectory);
        var name = "t_" + Guid.NewGuid().ToString("N");

        var admin = NpgsqlDataSource.Create(fixture.AdminConnectionString);
        await using (var create = admin.CreateCommand($"CREATE DATABASE {name}"))
        {
            await create.ExecuteNonQueryAsync(cancellation);
        }

        var builder = new NpgsqlConnectionStringBuilder(fixture.AdminConnectionString) { Database = name };
        var dataSource = NpgsqlDataSource.Create(builder.ConnectionString);
        var database = new TestDatabase(admin, dataSource, name, builder.ConnectionString);

        if (applySchema)
        {
            await database.ExecuteAsync(await File.ReadAllTextAsync(layout.SchemaPath, cancellation));
            await database.ExecuteAsync(await File.ReadAllTextAsync(layout.SeedPath, cancellation));
        }

        return database;
    }

    /// <summary>Creates a database and seeds it once with the CI scale.</summary>
    public static async Task<TestDatabase> CreateSeededAsync(PostgresFixture fixture)
    {
        var database = await CreateAsync(fixture);
        await database.SeedAsync();
        return database;
    }

    /// <summary>Runs shop.seed with the CI scale and then VACUUM ANALYZE (the function cannot do it itself).</summary>
    public async Task SeedAsync()
    {
        var clock = Stopwatch.StartNew();
        await ExecuteAsync($"SELECT shop.seed({Customers}, {Products}, {Orders})");
        await ExecuteAsync("VACUUM ANALYZE");
        LastSeedDuration = clock.Elapsed;
    }

    /// <summary>Names of every index in the <c>shop</c> schema, sorted and comma-separated.</summary>
    public async Task<string> IndexNamesAsync()
        => await ScalarAsync<string>("SELECT coalesce(string_agg(indexname, ',' ORDER BY indexname), '') FROM pg_indexes WHERE schemaname = 'shop'");

    public async Task ExecuteAsync(string sql)
    {
        await using var command = _dataSource.CreateCommand(sql);
        command.CommandTimeout = 300;
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = _dataSource.CreateCommand(sql);
        command.CommandTimeout = 300;
        var value = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        return (T)Convert.ChangeType(value!, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>One md5 per table over every row ordered by id; two equal strings mean two identical data sets.</summary>
    public async Task<string> ContentHashAsync()
    {
        var hashes = new List<string>();
        foreach (var table in Tables)
        {
            hashes.Add(await ScalarAsync<string>($"SELECT md5(string_agg(t::text, '|' ORDER BY id)) FROM shop.{table} t"));
        }

        return string.Join('-', hashes);
    }

    public async ValueTask DisposeAsync()
    {
        await _dataSource.DisposeAsync();
        await using (var drop = _admin.CreateCommand($"DROP DATABASE IF EXISTS {_name} WITH (FORCE)"))
        {
            await drop.ExecuteNonQueryAsync(CancellationToken.None);
        }

        await _admin.DisposeAsync();
    }
}
