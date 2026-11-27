using QueryLab.Core;

namespace QueryLab.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class SeedTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Seed_CiScale_ProducesExactCounts()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        Assert.Equal(TestDatabase.Customers, await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers"));
        Assert.Equal(TestDatabase.Products, await db.ScalarAsync<int>("SELECT count(*) FROM shop.products"));
        Assert.Equal(TestDatabase.Orders, await db.ScalarAsync<int>("SELECT count(*) FROM shop.orders"));
        var items = await db.ScalarAsync<int>("SELECT count(*) FROM shop.order_items");
        Assert.InRange(items, 50_000, 250_000);
    }

    [Fact]
    public async Task Seed_CiScale_EveryOrderHasItemsAndTotalMatchesTheirSum()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var withoutItems = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.orders o WHERE NOT EXISTS (SELECT 1 FROM shop.order_items i WHERE i.order_id = o.id)");
        // Aggregate once and join: the schema has no index on order_items.order_id, so a correlated subquery per order would crawl.
        var wrongTotals = await db.ScalarAsync<int>(
            """
            SELECT count(*) FROM shop.orders o
            LEFT JOIN (SELECT order_id, sum(quantity * unit_price) AS total FROM shop.order_items GROUP BY order_id) s ON s.order_id = o.id
            WHERE o.total IS DISTINCT FROM s.total
            """);

        Assert.Equal(0, withoutItems);
        Assert.Equal(0, wrongTotals);
    }

    [Fact]
    public async Task Seed_CiScale_EveryPageIsAllVisibleSoIndexOnlyScansWork()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        // Without a full visibility map an index-only scan still visits the table and the planner skips it (case 07).
        var notAllVisible = await db.ScalarAsync<int>(
            """
            SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'shop' AND c.relkind = 'r' AND c.relallvisible < c.relpages
            """);

        Assert.Equal(0, notAllVisible);
    }

    [Fact]
    public async Task Seed_CiScale_ItemsUseTheProductPriceAndBetweenOneAndFiveLinesPerOrder()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var wrongPrices = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.order_items i JOIN shop.products p ON p.id = i.product_id WHERE i.unit_price <> p.price");
        var badLineCounts = await db.ScalarAsync<int>(
            "SELECT count(*) FROM (SELECT order_id FROM shop.order_items GROUP BY order_id HAVING count(*) NOT BETWEEN 1 AND 5) x");
        var badQuantities = await db.ScalarAsync<int>("SELECT count(*) FROM shop.order_items WHERE quantity NOT BETWEEN 1 AND 4");

        Assert.Equal(0, wrongPrices);
        Assert.Equal(0, badLineCounts);
        Assert.Equal(0, badQuantities);
    }

    [Fact]
    public async Task Seed_CiScale_EmailsAreUniqueAndAsciiWithMixedCase()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var customers = await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers");
        var distinct = await db.ScalarAsync<int>("SELECT count(DISTINCT email) FROM shop.customers");
        var nonAscii = await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers WHERE email !~ '^[A-Za-z0-9.]+@Example\\.com$'");
        var notMixedCase = await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers WHERE email = lower(email)");

        Assert.Equal(customers, distinct);
        Assert.Equal(0, nonAscii);
        Assert.Equal(0, notMixedCase);
    }

    [Fact]
    public async Task Seed_CiScale_FullNamesHaveNameAndTwoSurnames()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var wrong = await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers WHERE array_length(string_to_array(full_name, ' '), 1) <> 3");
        var withAccents = await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers WHERE full_name ~ '[áéíóúñ]'");

        Assert.Equal(0, wrong);
        Assert.True(withAccents > 0, "Some generated names should carry accents.");
    }

    [Fact]
    public async Task Seed_CiScale_CountriesAndStatusesUseOnlyAllowedValues()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var badCountries = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.customers WHERE country_code NOT IN ('CO','MX','US','ES','AR','CL','PE','EC')");
        var distinctCountries = await db.ScalarAsync<int>("SELECT count(DISTINCT country_code) FROM shop.customers");
        var badStatuses = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.orders WHERE status NOT IN ('pending','paid','shipped','delivered','cancelled')");
        var distinctStatuses = await db.ScalarAsync<int>("SELECT count(DISTINCT status) FROM shop.orders");

        Assert.Equal(0, badCountries);
        Assert.Equal(8, distinctCountries);
        Assert.Equal(0, badStatuses);
        Assert.Equal(5, distinctStatuses);
    }

    [Fact]
    public async Task Seed_CiScale_PendingAndColombiaSharesAreInsideTheirRanges()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var pending = await db.ScalarAsync<double>("SELECT count(*) FILTER (WHERE status = 'pending')::float8 / count(*) FROM shop.orders");
        var colombia = await db.ScalarAsync<double>("SELECT count(*) FILTER (WHERE country_code = 'CO')::float8 / count(*) FROM shop.customers");

        Assert.InRange(pending, 0.015, 0.025);
        Assert.InRange(colombia, 0.38, 0.42);
    }

    [Fact]
    public async Task Seed_CiScale_DatesStayInsideTheirRanges()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var customers = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.customers WHERE created_at < '2023-01-01Z' OR created_at > '2026-07-01Z'");
        var products = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.products WHERE created_at < '2023-01-01Z' OR created_at > '2024-01-01Z'");
        var orders = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.orders WHERE created_at < '2024-01-01Z' OR created_at > '2026-07-01Z'");
        var pricesOutside = await db.ScalarAsync<int>("SELECT count(*) FROM shop.products WHERE price NOT BETWEEN 1.00 AND 500.00");

        Assert.Equal(0, customers);
        Assert.Equal(0, products);
        Assert.Equal(0, orders);
        Assert.Equal(0, pricesOutside);
    }

    [Fact]
    public async Task Seed_CiScale_OneOrderInAHundredIsLoadedAtMidnightAndTheRestAlmostNever()
    {
        await using var db = await TestDatabase.CreateSeededAsync(fixture);

        var dateOnly = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.orders WHERE id % 100 = 0 AND created_at = date_trunc('day', created_at)");
        // A random timestamp can land on midnight by chance (1 in 86400 per order); the margin covers that.
        var othersAtMidnight = await db.ScalarAsync<int>(
            "SELECT count(*) FROM shop.orders WHERE id % 100 <> 0 AND created_at = date_trunc('day', created_at)");

        Assert.Equal(TestDatabase.Orders / 100, dateOnly);
        Assert.InRange(othersAtMidnight, 0, 5);
    }

    [Fact]
    public async Task Seed_TwoDatabasesSeededSeparately_HaveTheSameContentHash()
    {
        await using var first = await TestDatabase.CreateSeededAsync(fixture);
        await using var second = await TestDatabase.CreateSeededAsync(fixture);

        Assert.Equal(await first.ContentHashAsync(), await second.ContentHashAsync());
    }

    [Fact]
    public async Task Seed_RunTwiceOnTheSameDatabase_GivesTheSameHashAsOnce()
    {
        await using var once = await TestDatabase.CreateSeededAsync(fixture);
        await using var twice = await TestDatabase.CreateSeededAsync(fixture);
        await twice.SeedAsync();

        Assert.Equal(await once.ContentHashAsync(), await twice.ContentHashAsync());
        Assert.Equal(TestDatabase.Orders, await twice.ScalarAsync<int>("SELECT count(*) FROM shop.orders"));
        Assert.Equal(1L, await twice.ScalarAsync<long>("SELECT min(id) FROM shop.orders"));
    }

    [Fact]
    public async Task Seed_CiScale_FinishesWithinTwoMinutes()
    {
        await using var db = await TestDatabase.CreateAsync(fixture);

        await db.SeedAsync();

        TestContext.Current.TestOutputHelper?.WriteLine($"ci seed + VACUUM ANALYZE: {db.LastSeedDuration.TotalSeconds:F1} s");
        Assert.True(db.LastSeedDuration < TimeSpan.FromMinutes(2), $"The ci seed took {db.LastSeedDuration}.");
    }

    [Fact]
    public async Task Schema_AfterApplying_HasNoIndexesBesidesPrimaryKeysAndUniqueConstraints()
    {
        await using var db = await TestDatabase.CreateAsync(fixture);

        var extra = await db.ScalarAsync<int>(
            """
            SELECT count(*) FROM pg_index i
            JOIN pg_class c ON c.oid = i.indrelid
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'shop' AND NOT i.indisprimary
              AND NOT EXISTS (SELECT 1 FROM pg_constraint k WHERE k.conindid = i.indexrelid AND k.contype = 'u')
            """);

        Assert.Equal(0, extra);
    }

    [Fact]
    public async Task Schema_AppliedTwice_RebuildsWithoutErrorsAndEmpty()
    {
        await using var db = await TestDatabase.CreateAsync(fixture);
        var layout = RepositoryLayout.FromDirectory(AppContext.BaseDirectory);

        await db.ExecuteAsync(await File.ReadAllTextAsync(layout.SchemaPath, TestContext.Current.CancellationToken));

        Assert.Equal(0, await db.ScalarAsync<int>("SELECT count(*) FROM shop.customers"));
    }
}
