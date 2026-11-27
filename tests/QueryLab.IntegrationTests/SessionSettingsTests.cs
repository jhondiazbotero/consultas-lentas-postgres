using QueryLab.Core;

namespace QueryLab.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class SessionSettingsTests(PostgresFixture fixture)
{
    [Fact]
    public async Task ApplyAsync_SetsEverySettingOfTheListTheReportDescribes()
    {
        await using var db = await TestDatabase.CreateAsync(fixture);
        await using var connection = await db.DataSource.OpenConnectionAsync(TestContext.Current.CancellationToken);

        await SessionSettings.ApplyAsync(connection, TestContext.Current.CancellationToken);

        Assert.NotEmpty(SessionSettings.Settings);
        Assert.Equal(SessionSettings.Settings.Count, SessionSettings.Descriptions.Count);
        foreach (var setting in SessionSettings.Settings)
        {
            await using var command = new Npgsql.NpgsqlCommand("SELECT current_setting(@name)", connection);
            command.Parameters.AddWithValue("name", setting.Name);
            Assert.Equal(setting.Value, (string?)await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }
    }
}
