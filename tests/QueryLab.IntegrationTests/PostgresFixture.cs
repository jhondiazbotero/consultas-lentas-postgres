using Testcontainers.PostgreSql;

namespace QueryLab.IntegrationTests;

/// <summary>One PostgreSQL container for the whole collection; each test creates its own database inside it.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Image = "postgres:18.7-bookworm";

    // Testcontainers turns synchronous_commit off; with it off the VACUUM after seeding leaves pages not all-visible and case 07 loses its index-only scan.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image).WithCommand("-c", "synchronous_commit=on").Build();

    public string AdminConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
