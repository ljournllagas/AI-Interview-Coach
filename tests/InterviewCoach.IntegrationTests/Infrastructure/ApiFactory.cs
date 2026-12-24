using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Settings;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Testcontainers.PostgreSql;

namespace InterviewCoach.IntegrationTests.Infrastructure;

// Collections run in parallel, and each one gets its own ApiFactory and Postgres container.
// Pick the one that the other tests in the folder use. In Interviews, voice tests use "api-voice".
[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;

[CollectionDefinition("api-interviews")]
public sealed class ApiInterviewsCollection : ICollectionFixture<ApiFactory>;

[CollectionDefinition("api-voice")]
public sealed class ApiVoiceCollection : ICollectionFixture<ApiFactory>;

[CollectionDefinition("api-study")]
public sealed class ApiStudyCollection : ICollectionFixture<ApiFactory>;

[CollectionDefinition("api-progress")]
public sealed class ApiProgressCollection : ICollectionFixture<ApiFactory>;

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
        ["Gemini:ApiKey"] = "test-gemini-key",
        ["Gemini:EconomyModelId"] = "test-economy",
        ["Gemini:ReasoningModelId"] = "test-reasoning",
        ["Gemini:LiveModelId"] = "test-live",
        ["Gemini:RateCard:Models:test-live:InputPerMillionUsd"] = "3",
        ["Gemini:RateCard:Models:test-live:OutputPerMillionUsd"] = "12",
        ["AiBudget:LiveInputTokensPerMinute"] = "1500",
        ["AiBudget:LiveOutputTokensPerMinute"] = "750",
        ["Gemini:RateCard:Version"] = "test-card",
        ["Gemini:RateCard:Models:test-economy:InputPerMillionUsd"] = "0.1",
        ["Gemini:RateCard:Models:test-economy:OutputPerMillionUsd"] = "0.2",
        ["Gemini:RateCard:Models:test-reasoning:InputPerMillionUsd"] = "0.3",
        ["Gemini:RateCard:Models:test-reasoning:OutputPerMillionUsd"] = "0.4",
        ["AiBudget:FxPhpPerUsd"] = "56.5",
        ["R2:AccountId"] = "test-account",
        ["R2:AccessKeyId"] = "test-key",
        ["R2:SecretAccessKey"] = "test-secret",
        ["R2:Bucket"] = "test-bucket",
        ["VoiceConsent:CurrentVersion"] = "2026-12-19-user-keys",
        ["AiConsent:CurrentVersion"] = "2026-12-23-report-explainer",
        ["UserKeyEncryption:ActiveVersion"] = "1",
        ["UserKeyEncryption:Keys:1"] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray()),
        ["RateLimiting:Auth:PermitLimit"] = "10000",
        ["RateLimiting:GeminiKey:PermitLimit"] = "10000",
        ["RateLimiting:GeminiKey:IpPermitLimit"] = "10000",
        ["RateLimiting:Account:PermitLimit"] = "10000",
        ["RateLimiting:Fallback:PermitLimit"] = "100000",
        ["TestAuth:Enabled"] = "true",
    };

    public string ConnectionString => _config["ConnectionStrings:Postgres"]!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        _config["ConnectionStrings:Postgres"] = _postgres.GetConnectionString();

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();

        var published = await new CareerProfilePublisher(db, TimeProvider.System)
            .PublishAsync(RepoPaths.CareerProfileContent, CancellationToken.None);
        if (!published.Succeeded)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, published.Errors));
        }
    }

    public async Task<string> CreateIsolatedDatabaseAsync()
    {
        var databaseName = $"test_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(_postgres.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Database = databaseName,
        }.ConnectionString;

        await using var db = CreateDbContext(connectionString);
        await db.Database.MigrateAsync();

        return connectionString;
    }

    public static IDisposable UserScope(Guid userId) => InterviewCoach.Application.Auth.UserContext.Impersonate(userId);

    public AppDbContext CreateDbContext() => CreateDbContext(ConnectionString);

    public AppDbContext CreateDbContext(string connectionString) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options,
        new InterviewCoach.Infrastructure.Persistence.SystemCurrentUser(AppDbContext.LegacyOwnerId));

    public AppDbContext CreateDbContextForUser(Guid userId, string? connectionString = null) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString ?? ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options,
        new InterviewCoach.Infrastructure.Persistence.SystemCurrentUser(userId));

    public async Task<string> CreateDatabaseAtMigrationAsync(string targetMigrationId)
    {
        var databaseName = $"test_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(_postgres.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Database = databaseName,
        }.ConnectionString;
        await using var db = CreateDbContext(connectionString);
        var migrator = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>();
        await migrator.MigrateAsync(targetMigrationId);
        return connectionString;
    }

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

    public WebApplicationFactory<Program> WithDocumentFakes(
        FakeAiProvider ai,
        IDocumentStorage storage,
        bool recordLedger = false) =>
        WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IGenerativeAIProvider>();
            services.RemoveAll<IDocumentStorage>();
            if (recordLedger)
            {
                var modelId = _config["Gemini:ReasoningModelId"]!;
                services.AddScoped<IGenerativeAIProvider>(provider => new LedgerRecordingProvider(
                    ai,
                    provider.GetRequiredService<IUsageLedger>(),
                    modelId));
            }
            else
            {
                services.AddSingleton<IGenerativeAIProvider>(ai);
            }

            services.AddSingleton<IDocumentStorage>(storage);
        }));

    public WebApplicationFactory<Program> WithGeminiKeyVerifier(IGeminiKeyVerifier verifier) =>
        WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IGeminiKeyVerifier>();
            services.AddSingleton(verifier);
        }));

    public WebApplicationFactory<Program> WithCodingRunner(ICodeExecutionRunner runner) =>
        WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICodeExecutionRunner>();
            services.AddSingleton(runner);
            services.RemoveAll<IDocumentStorage>();
            services.AddSingleton<IDocumentStorage>(new InMemoryDocumentStorage());
        }));

    public WebApplicationFactory<Program> WithCodingRunnerAndAi(
        ICodeExecutionRunner runner,
        FakeAiProvider ai,
        bool recordLedger = false) =>
        WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICodeExecutionRunner>();
            services.AddSingleton(runner);
            services.RemoveAll<IDocumentStorage>();
            services.AddSingleton<IDocumentStorage>(new InMemoryDocumentStorage());
            services.RemoveAll<IGenerativeAIProvider>();
            if (recordLedger)
            {
                var modelId = _config["Gemini:ReasoningModelId"]!;
                services.AddScoped<IGenerativeAIProvider>(provider => new LedgerRecordingProvider(
                    ai,
                    provider.GetRequiredService<IUsageLedger>(),
                    modelId));
            }
            else
            {
                services.AddSingleton<IGenerativeAIProvider>(ai);
            }
        }));

    public WebApplicationFactory<Program> WithLiveTokenFake(
        FakeLiveTokenIssuer fake,
        RecordingVoiceEventLog? voiceLog = null) =>
        WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILiveTokenIssuer>();
            services.AddScoped<ILiveTokenIssuer>(_ => fake);
            if (voiceLog is not null)
            {
                services.RemoveAll<IVoiceEventLog>();
                services.AddSingleton<IVoiceEventLog>(voiceLog);
            }
        }));

    public WebApplicationFactory<Program> WithVoiceLog(RecordingVoiceEventLog log) =>
        WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IVoiceEventLog>();
            services.AddSingleton<IVoiceEventLog>(log);
        }));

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

