using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Health;

[Collection("api")]
public sealed class HealthReadyTests(ApiFactory api)
{
    [Fact]
    public async Task Ready_when_database_reachable()
    {
        using var client = api.CreateClient();

        var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ReadyResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("ready", body!.Status);
        Assert.Equal("ok", body.Checks.Database);
        Assert.Equal("ok", body.Checks.Config.GetString());
    }

    [Fact]
    public async Task Not_ready_when_key_encryption_key_is_missing()
    {
        using var factory = api.WithConfig(("DataProtection:KeyEncryptionKey", "  "));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ReadyResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("not_ready", body!.Status);
        Assert.Equal("ok", body.Checks.Database);
        Assert.Contains(
            "DataProtection:KeyEncryptionKey",
            body.Checks.Config.EnumerateArray().Select(name => name.GetString()));
    }

    [Fact]
    public async Task Not_ready_but_live_when_database_unreachable()
    {
        using var factory = api.WithConfig(
            ("ConnectionStrings:Postgres", "Host=localhost;Port=1;Database=test;Username=test;Password=test"));
        using var client = factory.CreateClient();

        var ready = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
        var live = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        var body = await ready.Content.ReadFromJsonAsync<ReadyResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("unreachable", body!.Checks.Database);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }

    [Fact]
    public async Task Api_startup_does_not_migrate()
    {
        var databaseName = $"no_migrate_{Guid.NewGuid():N}";
        await CreateDatabaseAsync(databaseName);

        var connectionString = new NpgsqlConnectionStringBuilder(api.ConnectionString)
        {
            Database = databaseName,
        }.ConnectionString;

        using var factory = api.WithConfig(("ConnectionStrings:Postgres", connectionString));
        using var client = factory.CreateClient();

        var live = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_name = '__EFMigrationsHistory'",
            connection);

        Assert.Equal(0L, await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    private async Task CreateDatabaseAsync(string databaseName)
    {
        var adminConnectionString = new NpgsqlConnectionStringBuilder(api.ConnectionString)
        {
            Database = "postgres",
        }.ConnectionString;

        await using var connection = new NpgsqlConnection(adminConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private sealed record ReadyResponse(string Status, string Version, ReadyChecks Checks);

    private sealed record ReadyChecks(string Database, JsonElement Config);
}
