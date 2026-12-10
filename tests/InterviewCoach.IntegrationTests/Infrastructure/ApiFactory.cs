using InterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace InterviewCoach.IntegrationTests.Infrastructure;

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    private readonly Dictionary<string, string?> _config = new()
    {
        ["App:PublicOrigin"] = "http://localhost:3000",
        ["Google:ClientId"] = "test-client",
        ["Google:ClientSecret"] = "test-secret",
        ["AllowedGoogleEmail"] = "owner@example.test",
        ["DataProtection:KeyEncryptionKey"] = Convert.ToBase64String(new byte[32]),
        ["TestAuth:Enabled"] = "true",
        ["RateLimiting:SignInPerMinute"] = "10000",
        ["RateLimiting:GeminiPerMinute"] = "10000",
    };

    public string ConnectionString => _config["ConnectionStrings:Postgres"]!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        _config["ConnectionStrings:Postgres"] = _postgres.GetConnectionString();

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public AppDbContext CreateDbContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    public WebApplicationFactory<Program> WithConfig(params (string Key, string? Value)[] values)
    {
        var config = new Dictionary<string, string?>(_config);
        foreach (var (key, value) in values)
        {
            config[key] = value;
        }

        return WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            foreach (var (key, value) in config)
            {
                builder.UseSetting(key, value);
            }
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        foreach (var (key, value) in _config)
        {
            builder.UseSetting(key, value);
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
