using System.Text.Json;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.Domain.KnowledgeChecks;
using InterviewCoach.IntegrationTests.Deletion;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.KnowledgeChecks;

public sealed class KnowledgeCheckDataTests(ApiFactory factory) : DeletionTestBase(factory)
{
    private const string DotNet = "dotnet-backend-engineer";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static readonly DateTimeOffset Start = new(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);

    private static readonly AttemptPaper Paper = new(
        ".NET Backend Engineer",
        [
            new AttemptQuestion(
                "q-1", "dotnet.async", "Async", "What is asked?", ["a", "b", "c", "d"], 2, "Because of c.",
                new BankSource("Docs", "Publisher", "https://example.test/docs")),
        ]);

    [Fact]
    public async Task The_export_holds_attempts_and_hides_the_open_answers()
    {
        using var host = Host();
        var (client, _, userId) = await SignInAsync(host);
        var (_, _, otherId) = await SignInAsync(host);
        var open = await SeedAttemptAsync(userId, Start.AddDays(1), submitted: false);
        var submitted = await SeedAttemptAsync(userId, Start, submitted: true);
        var other = await SeedAttemptAsync(otherId, Start, submitted: true);

        var text = await client.GetStringAsync("/api/v1/account/export", Ct);

        using var export = JsonDocument.Parse(text);
        var attempts = export.RootElement.GetProperty("knowledgeCheckAttempts").EnumerateArray().ToList();
        Assert.Equal([submitted, open], attempts.Select(item => item.GetProperty("id").GetGuid()));
        Assert.DoesNotContain(other.ToString(), text, StringComparison.Ordinal);
        Assert.All(attempts, item =>
        {
            Assert.Equal(
                ["answers", "careerProfileKey", "correctCount", "id", "profileName", "questions", "startedAt", "submittedAt"],
                item.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.Equal(".NET Backend Engineer", item.GetProperty("profileName").GetString());
            Assert.Equal(1, item.GetProperty("answers").GetProperty("q-1").GetInt32());
        });
        Assert.Equal(
            ["competencyKey", "competencyName", "correctIndex", "explanation", "id", "options", "source", "text"],
            Names(attempts[0]));
        Assert.Equal(["competencyKey", "competencyName", "id", "options", "source", "text"], Names(attempts[1]));

        static IEnumerable<string> Names(JsonElement attempt) => attempt.GetProperty("questions")[0]
            .EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal);
    }

    [Fact]
    public async Task Delete_all_removes_attempts_and_certificates()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var (_, _, otherId) = await SignInAsync(host);
        foreach (var owner in new[] { userId, otherId })
        {
            await SeedAttemptAsync(owner, Start, submitted: true);
            await SeedAttemptAsync(owner, Start.AddDays(1), submitted: false);
            await SeedCertificateAsync(owner);
        }

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });

        Assert.True(deleted.IsSuccessStatusCode, deleted.StatusCode.ToString());
        Assert.Equal((0, 0), await CountAsync(userId));
        Assert.Equal((2, 1), await CountAsync(otherId));
    }

    [Fact]
    public async Task Account_deletion_removes_attempts()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var (_, _, otherId) = await SignInAsync(host);
        await SeedAttemptAsync(userId, Start, submitted: true);
        await SeedAttemptAsync(otherId, Start, submitted: true);

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/account", token, new { confirm = "DELETE" });

        Assert.True(deleted.IsSuccessStatusCode, deleted.StatusCode.ToString());
        Assert.Equal((0, 0), await CountAsync(userId));
        Assert.Equal((1, 0), await CountAsync(otherId));
    }

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(WebApplicationFactory<Program> host)
    {
        var email = $"knowledge-data-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = Factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task<Guid> SeedAttemptAsync(Guid userId, DateTimeOffset startedAt, bool submitted)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        var attempt = new KnowledgeCheckAttempt
        {
            Id = Guid.NewGuid(),
            CareerProfileKey = DotNet,
            Questions = JsonSerializer.Serialize(Paper, Web),
            Answers = """{"q-1":1}""",
            CorrectCount = submitted ? 0 : null,
            StartedAt = startedAt,
            SubmittedAt = submitted ? startedAt.AddMinutes(20) : null,
        };
        db.KnowledgeCheckAttempts.Add(attempt);
        await db.SaveChangesAsync(Ct);
        return attempt.Id;
    }

    private async Task SeedCertificateAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        db.Certificates.Add(new Certificate
        {
            Kind = Certificate.KnowledgeCheck,
            CareerProfileKey = DotNet,
            HolderName = "Ada",
            Code = Guid.NewGuid().ToString("N")[..12],
            Facts = "{}",
            RulesVersion = 1,
            IssuedAt = Start,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<(int Attempts, int Certificates)> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        return (await db.KnowledgeCheckAttempts.CountAsync(Ct), await db.Certificates.CountAsync(Ct));
    }
}
