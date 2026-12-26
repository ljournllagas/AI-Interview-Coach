using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.JobInterviews;

[Collection("api-progress")]
public sealed class JobInterviewDataTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Deleting_a_job_description_deletes_its_rows_and_keeps_rows_without_a_job()
    {
        using var host = Host();
        var (_, _, userId) = await SignInAsync(host, "interview-job-delete");
        var jobId = await SeedJobAsync(userId);
        await SeedRowAsync(userId, jobId, "With job");
        await SeedRowAsync(userId, null, "No job");

        await using var db = factory.CreateDbContextForUser(userId);
        using var scope = ApiFactory.UserScope(userId);
        await db.JobDescriptions.Where(job => job.Id == jobId).ExecuteDeleteAsync(Ct);

        Assert.Equal(["No job"], await db.JobInterviews.Select(row => row.Label).ToListAsync(Ct));
    }

    [Fact]
    public async Task Rows_are_exported_and_removed_by_data_and_account_deletion()
    {
        using var host = Host();
        var (clientA, tokenA, userA) = await SignInAsync(host, "interview-export-a");
        var (clientB, tokenB, userB) = await SignInAsync(host, "interview-export-b");
        var jobId = await SeedJobAsync(userA);
        await SeedRowAsync(userA, jobId, "A with job");
        await SeedRowAsync(userA, null, "A without job");
        await SeedRowAsync(userB, null, "B without job");

        var exportText = await (await clientA.GetAsync("/api/v1/account/export", Ct)).Content.ReadAsStringAsync(Ct);
        var rows = JsonDocument.Parse(exportText).RootElement.GetProperty("jobInterviews").EnumerateArray().ToList();
        Assert.Equal(["A with job", "A without job"], rows.Select(row => row.GetProperty("label").GetString()!).Order());
        var exported = rows.Single(row => row.GetProperty("label").GetString() == "A with job");
        Assert.Equal(jobId, exported.GetProperty("jobDescriptionId").GetGuid());
        Assert.Equal("2027-01-15", exported.GetProperty("interviewDate").GetString());
        Assert.Equal(5, exported.GetProperty("hoursPerWeek").GetInt32());
        Assert.Equal("planned", exported.GetProperty("status").GetString());
        Assert.DoesNotContain("B without job", exportText, StringComparison.Ordinal);

        var deleted = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await CountRowsAsync(userA));
        Assert.Equal(1, await CountRowsAsync(userB));

        var account = await ApiClient.SendAsync(clientB, HttpMethod.Delete, "/api/v1/account", tokenB, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, account.StatusCode);
        Assert.Equal(0, await CountRowsAsync(userB));
    }

    [Fact]
    public async Task A_row_cannot_point_at_another_users_job_description()
    {
        using var host = Host();
        var (_, _, owner) = await SignInAsync(host, "interview-owner");
        var (_, _, other) = await SignInAsync(host, "interview-other");
        var foreignJob = await SeedJobAsync(owner);

        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedRowAsync(other, foreignJob, "Foreign"));
        Assert.Equal(0, await CountRowsAsync(other));
    }

    [Fact]
    public async Task The_test_reset_empties_the_table()
    {
        using var host = factory.WithConfig(("TestStorage:Enabled", "true"), ("TestReset:Enabled", "true"));
        var (client, token, userId) = await SignInAsync(host, "interview-reset");
        await SeedRowAsync(userId, null, "Reset me");

        var reset = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/test/reset", token, null);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        await using var db = factory.CreateDbContext();
        Assert.False(await db.JobInterviews.IgnoreQueryFilters().AnyAsync(Ct));
    }

    private WebApplicationFactory<Program> Host() =>
        factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(
        WebApplicationFactory<Program> host, string prefix)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task<Guid> SeedJobAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var now = DateTimeOffset.UtcNow;
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Title = "Engineer",
            Status = "active",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.JobDescriptions.Add(job);
        await db.SaveChangesAsync(Ct);
        return job.Id;
    }

    private async Task SeedRowAsync(Guid userId, Guid? jobId, string label)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var now = DateTimeOffset.UtcNow;
        db.JobInterviews.Add(new JobInterview
        {
            Id = Guid.NewGuid(),
            JobDescriptionId = jobId,
            CareerProfileKey = "ai-engineer",
            TargetLevel = "mid",
            Label = label,
            RoundType = JobInterviewRoundTypes.Technical,
            InterviewDate = new DateOnly(2027, 1, 15),
            HoursPerWeek = 5,
            Status = JobInterviewStatuses.Planned,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<int> CountRowsAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.JobInterviews.CountAsync(Ct);
    }
}
