using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.JobInterviews;

[Collection("api-progress")]
public sealed class JobInterviewDataTests(ApiFactory factory)
{
    private static readonly DateTimeOffset RecordedAt = new(2026, 12, 20, 8, 0, 0, TimeSpan.Zero);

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
    public async Task The_record_is_exported_and_removed_with_its_row_job_data_and_account()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host, "record-lifecycle");
        var jobId = await SeedJobAsync(userId);
        var deletedRow = await SeedRowAsync(userId, null, "Deleted row");
        await SeedRecordAsync(userId, deletedRow, "Asked about the deleted row");
        var jobRow = await SeedRowAsync(userId, jobId, "With job");
        await SeedRecordAsync(userId, jobRow, "Asked about the job");

        var exportText = await (await client.GetAsync("/api/v1/account/export", Ct)).Content.ReadAsStringAsync(Ct);
        var export = JsonDocument.Parse(exportText).RootElement;
        var row = export.GetProperty("jobInterviews").EnumerateArray()
            .Single(item => item.GetProperty("label").GetString() == "With job");
        Assert.Equal("waiting", row.GetProperty("result").GetString());
        Assert.Equal("Note for With job", row.GetProperty("notes").GetString());
        Assert.Equal(RecordedAt, row.GetProperty("recordedAt").GetDateTimeOffset());
        Assert.Equal(
            ["Asked about the deleted row", "Asked about the job"],
            export.GetProperty("jobInterviewQuestions").EnumerateArray()
                .Select(item => item.GetProperty("question").GetString()!).Order());

        var removed = await ApiClient.SendAsync(client, HttpMethod.Delete, $"/api/v1/job-interviews/{deletedRow}", token, null);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal((1, 1), await CountRecordsAsync(userId));

        await using (var db = factory.CreateDbContextForUser(userId))
        {
            using var scope = ApiFactory.UserScope(userId);
            await db.JobDescriptions.Where(job => job.Id == jobId).ExecuteDeleteAsync(Ct);
        }

        Assert.Equal((0, 0), await CountRecordsAsync(userId));

        await SeedRecordAsync(userId, await SeedRowAsync(userId, null, "Data"), "Before delete all");
        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal((0, 0), await CountRecordsAsync(userId));

        var (leaver, leaverToken, leaverId) = await SignInAsync(host, "record-account");
        await SeedRecordAsync(leaverId, await SeedRowAsync(leaverId, null, "Account"), "Before account deletion");
        var account = await ApiClient.SendAsync(leaver, HttpMethod.Delete, "/api/v1/account", leaverToken, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, account.StatusCode);
        Assert.Equal((0, 0), await CountRecordsAsync(leaverId));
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
    public async Task A_question_or_drill_cannot_point_at_another_users_record()
    {
        using var host = Host();
        var (_, _, owner) = await SignInAsync(host, "record-owner");
        var (_, _, other) = await SignInAsync(host, "record-other");
        var foreignRow = await SeedRowAsync(owner, null, "Mine");
        await SeedRecordAsync(owner, foreignRow, "Mine only");
        Guid foreignQuestion;
        using (ApiFactory.UserScope(owner))
        {
            await using var db = factory.CreateDbContextForUser(owner);
            foreignQuestion = await db.JobInterviewQuestions.Select(row => row.Id).SingleAsync(Ct);
        }

        using var scope = ApiFactory.UserScope(other);
        await using (var db = factory.CreateDbContextForUser(other))
        {
            db.JobInterviewQuestions.Add(new JobInterviewQuestion
            {
                Id = Guid.NewGuid(),
                JobInterviewId = foreignRow,
                Sequence = 1,
                Question = "Foreign",
                CreatedAt = RecordedAt,
                UpdatedAt = RecordedAt,
            });
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
        }

        await using (var db = factory.CreateDbContextForUser(other))
        {
            var version = await db.CareerProfileVersions.AsNoTracking().FirstAsync(Ct);
            db.PracticeDrills.Add(new PracticeDrill
            {
                Id = Guid.NewGuid(),
                SourceJobInterviewQuestionId = foreignQuestion,
                CareerProfileId = version.CareerProfileId,
                CareerProfileVersionId = version.Id,
                Question = "Foreign",
                CompetencyKey = "prep-brief",
                QuestionType = "concept",
                TargetLevel = "mid",
                JudgedLevel = "mid",
                CreatedAt = RecordedAt,
                UpdatedAt = RecordedAt,
            });
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
        }
    }

    [Fact]
    public async Task The_test_reset_empties_the_table()
    {
        using var host = factory.WithConfig(("TestStorage:Enabled", "true"), ("TestReset:Enabled", "true"));
        var (client, token, userId) = await SignInAsync(host, "interview-reset");
        await SeedRecordAsync(userId, await SeedRowAsync(userId, null, "Reset me"), "Reset me too");

        var reset = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/test/reset", token, null);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        await using var db = factory.CreateDbContext();
        Assert.False(await db.JobInterviews.IgnoreQueryFilters().AnyAsync(Ct));
        Assert.False(await db.JobInterviewQuestions.IgnoreQueryFilters().AnyAsync(Ct));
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

    private async Task<Guid> SeedRowAsync(Guid userId, Guid? jobId, string label)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var now = DateTimeOffset.UtcNow;
        var id = Guid.NewGuid();
        db.JobInterviews.Add(new JobInterview
        {
            Id = id,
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
        return id;
    }

    // A record on the row, with one question and one drill of that question.
    private async Task SeedRecordAsync(Guid userId, Guid rowId, string question)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var row = await db.JobInterviews.SingleAsync(item => item.Id == rowId, Ct);
        row.Result = JobInterviewResults.Waiting;
        row.Notes = $"Note for {row.Label}";
        row.RecordedAt = RecordedAt;
        var version = await db.CareerProfileVersions.AsNoTracking()
            .FirstAsync(item => item.CareerProfile.ProfileKey == row.CareerProfileKey, Ct);
        var stored = new JobInterviewQuestion
        {
            Id = Guid.NewGuid(),
            JobInterviewId = rowId,
            Sequence = 1,
            Question = question,
            QuestionType = JobInterviewQuestionTypes.Technical,
            CreatedAt = RecordedAt,
            UpdatedAt = RecordedAt,
        };
        db.JobInterviewQuestions.Add(stored);
        await db.SaveChangesAsync(Ct);
        db.PracticeDrills.Add(new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceJobInterviewQuestionId = stored.Id,
            CareerProfileId = version.CareerProfileId,
            CareerProfileVersionId = version.Id,
            Question = question,
            CompetencyKey = "prep-brief",
            QuestionType = "concept",
            TargetLevel = "mid",
            JudgedLevel = "mid",
            CreatedAt = RecordedAt,
            UpdatedAt = RecordedAt,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<(int Questions, int Drills)> CountRecordsAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return (
            await db.JobInterviewQuestions.CountAsync(Ct),
            await db.PracticeDrills.CountAsync(drill => drill.SourceJobInterviewQuestionId != null, Ct));
    }

    private async Task<int> CountRowsAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.JobInterviews.CountAsync(Ct);
    }
}
