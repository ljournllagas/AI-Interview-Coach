using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.Domain.KnowledgeChecks;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InterviewCoach.IntegrationTests.KnowledgeChecks;

[Collection("api-progress")]
public sealed class KnowledgeCheckCertificateTests(ApiFactory factory) : IAsyncLifetime
{
    private const string DotNet = "dotnet-backend-engineer";
    private const string Setting = "Features:KnowledgeChecks";
    private const string Path = "/api/v1/certificates";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static readonly DateTimeOffset PassedAt = new(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await ClearAsync();

    public async ValueTask DisposeAsync() => await ClearAsync();

    [Fact]
    public async Task Create_checks_input_existing_offer_and_pass_in_that_order()
    {
        using var host = Host("false");
        var (client, token, userId) = await SignInAsync(host);
        var settings = host.Services.GetRequiredService<IConfiguration>();

        await AssertInvalidAsync(await CreateAsync(client, token, name: ""), "holderName");
        await AssertInvalidAsync(
            await PostAsync(client, token, new { kind = "diploma", careerProfileKey = DotNet, holderName = "Ada" }), "kind");
        await AssertInvalidAsync(
            await PostAsync(
                client, token, new { kind = "knowledge_check", careerProfileKey = DotNet, holderName = "Ada", targetLevel = "Senior" }),
            "targetLevel");

        await AssertRefusedAsync(await CreateAsync(client, token), "CERTIFICATE_NOT_OFFERED");
        settings[Setting] = "true";
        await AssertRefusedAsync(await CreateAsync(client, token, "nope"), "CERTIFICATE_NOT_OFFERED");
        await AssertRefusedAsync(await CreateAsync(client, token), "CERTIFICATE_NOT_EARNED");
        var attempt = await SeedAsync(userId, correct: 23);
        await AssertRefusedAsync(await CreateAsync(client, token), "CERTIFICATE_NOT_EARNED");

        await SetAsync(userId, attempt, correct: 24);
        var created = await CreateAsync(client, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
        Assert.Equal($"{Path}/{id}", created.Headers.Location?.ToString());

        settings[Setting] = "false";
        var again = await CreateAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(id, (await ApiClient.ReadJson(again)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_pass_of_another_profile_earns_nothing()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        await SeedAsync(userId, correct: 24, profile: "ai-engineer");

        await AssertRefusedAsync(await CreateAsync(client, token), "CERTIFICATE_NOT_EARNED");
    }

    [Fact]
    public async Task The_facts_are_those_of_the_pass_and_stay()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var attempt = await SeedAsync(userId, correct: 24);

        var certificate = await ApiClient.ReadJson(await CreateAsync(client, token));

        Assert.Equal("knowledge_check", certificate.GetProperty("kind").GetString());
        Assert.Equal(DotNet, certificate.GetProperty("careerProfileKey").GetString());
        var facts = certificate.GetProperty("facts");
        Assert.Equal("The name at the start", facts.GetProperty("profileName").GetString());
        Assert.Equal(30, facts.GetProperty("questionCount").GetInt32());
        Assert.Equal(24, facts.GetProperty("correctCount").GetInt32());
        Assert.Equal(PassedAt, facts.GetProperty("passedAt").GetDateTimeOffset());
        Assert.False(facts.TryGetProperty("trackName", out _));

        await SetAsync(userId, attempt, correct: 30, profileName: "A later name");
        var id = certificate.GetProperty("id").GetGuid();
        var read = await ReadAsync(client, $"{Path}/{id}");
        Assert.Equal(facts.GetRawText(), read.GetProperty("facts").GetRawText());
    }

    [Fact]
    public async Task Read_rename_and_delete_work_as_for_coding()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        await SeedAsync(userId, correct: 24);
        var first = await ApiClient.ReadJson(await CreateAsync(client, token));
        var id = first.GetProperty("id").GetGuid();
        host.Services.GetRequiredService<IConfiguration>()["Features:CodingCertificates"] = "false";

        var list = await ReadAsync(client, Path);
        Assert.Equal("knowledge_check", list.GetProperty("certificates")[0].GetProperty("kind").GetString());

        var renamed = await ApiClient.SendAsync(client, HttpMethod.Put, $"{Path}/{id}/name", token, new { holderName = "Grace" });
        Assert.Equal("Grace", (await ApiClient.ReadJson(renamed)).GetProperty("holderName").GetString());

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, $"{Path}/{id}", token, null);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        var second = await CreateAsync(client, token);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(
            first.GetProperty("facts").GetRawText(),
            (await ApiClient.ReadJson(second)).GetProperty("facts").GetRawText());
    }

    [Fact]
    public async Task A_coding_certificate_keeps_its_facts()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        await SeedAsync(userId, correct: 24);
        using (ApiFactory.UserScope(userId))
        {
            await using var db = factory.CreateDbContextForUser(userId);
            db.Certificates.Add(new Certificate
            {
                Kind = Certificate.CodingTrack,
                CareerProfileKey = DotNet,
                HolderName = "Ada",
                Code = "coding-code1",
                Facts = """{"trackName":".NET","languages":["csharp"],"total":9,"ownPassed":9,"firstPassAt":"2026-09-01T00:00:00+00:00","lastPassAt":"2026-09-02T00:00:00+00:00"}""",
                RulesVersion = 1,
                IssuedAt = PassedAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        // One certificate for each kind of the same profile.
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(client, token)).StatusCode);

        var certificates = (await ReadAsync(client, Path)).GetProperty("certificates").EnumerateArray().ToList();
        Assert.Equal(["coding_track", "knowledge_check"], certificates.Select(item => item.GetProperty("kind").GetString()));
        var coding = certificates[0].GetProperty("facts");
        Assert.Equal(".NET", coding.GetProperty("trackName").GetString());
        Assert.Equal("csharp", coding.GetProperty("languages")[0].GetString());
        Assert.False(coding.TryGetProperty("passedAt", out _));
    }

    private WebApplicationFactory<Program> Host(string offered = "true") =>
        factory.WithConfig((Setting, offered), ("Features:DraftKnowledgeChecks", "true"))
            // A delete writes a tombstone to the document storage.
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDocumentStorage>();
                services.AddSingleton<IDocumentStorage>(new InMemoryDocumentStorage());
            }));

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, object body) =>
        ApiClient.SendAsync(client, HttpMethod.Post, Path, token, body);

    private static Task<HttpResponseMessage> CreateAsync(
        HttpClient client, string token, string profile = DotNet, string name = "Ada") =>
        PostAsync(client, token, new { kind = "knowledge_check", careerProfileKey = profile, holderName = name });

    private static async Task<JsonElement> ReadAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(code, (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ApiClient.ReadJson(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(property => property.Name));
    }

    private async Task<Guid> SeedAsync(Guid userId, int correct, string profile = DotNet)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var attempt = new KnowledgeCheckAttempt
        {
            Id = Guid.NewGuid(),
            CareerProfileKey = profile,
            Questions = JsonSerializer.Serialize(new AttemptPaper("The name at the start", []), Web),
            CorrectCount = correct,
            StartedAt = PassedAt.AddMinutes(-20),
            SubmittedAt = PassedAt,
        };
        db.KnowledgeCheckAttempts.Add(attempt);
        await db.SaveChangesAsync(Ct);
        return attempt.Id;
    }

    private async Task SetAsync(Guid userId, Guid id, int correct, string? profileName = null)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var attempt = await db.KnowledgeCheckAttempts.SingleAsync(row => row.Id == id, Ct);
        attempt.CorrectCount = correct;
        if (profileName is not null)
        {
            attempt.Questions = JsonSerializer.Serialize(new AttemptPaper(profileName, []), Web);
        }

        await db.SaveChangesAsync(Ct);
    }

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(WebApplicationFactory<Program> host)
    {
        var email = $"knowledge-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task ClearAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM knowledge_check_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM certificates;", Ct);
    }
}
