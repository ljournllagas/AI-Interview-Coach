using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Deletion;

[Collection("api")]
public sealed class InterviewDeletionTests(ApiFactory factory) : DeletionTestBase(factory)
{
    [Fact]
    public async Task Delete_ended_interview_writes_the_dated_tombstone_and_audit()
    {
        Guid id;
        await using (var db = Factory.CreateDbContext())
        {
            id = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
            var turnId = Guid.NewGuid();
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = id,
                Sequence = 1,
                Question = "Tell me about a project.",
                CompetencyKey = "c",
                QuestionType = "opening",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            db.InterviewTurnHints.Add(new InterviewTurnHint
            {
                Id = Guid.NewGuid(),
                InterviewId = id,
                TurnId = turnId,
                HintId = Guid.NewGuid(),
                Level = 1,
                Text = "A saved hint.",
                PromptVersion = "interview-hint-1",
                ModelId = "test-economy",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/interviews/{id}", token, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync(Ct));
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.Interviews.AnyAsync(row => row.Id == id, Ct));
        Assert.False(await check.InterviewTurnHints.AnyAsync(hint => hint.InterviewId == id, Ct));
        Assert.False(await check.InterviewTurns.AnyAsync(turn => turn.InterviewId == id, Ct));
        var tombstone = await check.DeletionTombstones.SingleAsync(Ct);
        Assert.Equal("interview", tombstone.EntityType);
        Assert.Equal(id.ToString(), tombstone.EntityId);
        var key = $"deletion-ledger/{tombstone.DeletedAt:yyyy}/{tombstone.DeletedAt:MM}/interviews/{id}.json";
        Assert.Equal(key, tombstone.R2LedgerKey);
        using var payload = JsonDocument.Parse(Storage.Objects[key]);
        Assert.Equal(["deletedAt", "entityId", "entityType", "userId"], PropertyNames(payload));
        Assert.Equal("interview", payload.RootElement.GetProperty("entityType").GetString());
        Assert.Equal(id.ToString(), payload.RootElement.GetProperty("entityId").GetString());
        Assert.Equal(
            tombstone.DeletedAt.ToUnixTimeSeconds(),
            payload.RootElement.GetProperty("deletedAt").GetDateTimeOffset().ToUnixTimeSeconds());
        Assert.True(await check.AuditEvents.AnyAsync(entry => entry.EventType == "interview.deleted", Ct));
    }

    [Fact]
    public async Task Delete_open_interview_is_409_and_writes_nothing()
    {
        Guid id;
        await using (var db = Factory.CreateDbContext())
        {
            id = (await SeedInterviewAsync(db, InterviewStatuses.Ready)).Id;
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/interviews/{id}", token, null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("INTERVIEW_NOT_CLOSED", body.GetProperty("code").GetString());
        Assert.Equal("Finish or abandon the interview first.", body.GetProperty("detail").GetString());
        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Interviews.AnyAsync(row => row.Id == id, Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Empty(Storage.Objects);
    }

    [Fact]
    public async Task Delete_unknown_interview_is_404_and_writes_nothing()
    {
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/interviews/{Guid.NewGuid()}", token, null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("INTERVIEW_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Empty(Storage.Objects);
    }

    [Fact]
    public async Task Delete_runs_the_sweep_before_the_status_check()
    {
        Guid id;
        await using (var db = Factory.CreateDbContext())
        {
            id = (await SeedInterviewAsync(
                db,
                InterviewStatuses.Ready,
                checkpointAt: DateTimeOffset.UtcNow.AddDays(-8))).Id;
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/interviews/{id}", token, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.Interviews.AnyAsync(row => row.Id == id, Ct));
        Assert.Equal("interview", (await check.DeletionTombstones.SingleAsync(Ct)).EntityType);
    }

    [Fact]
    public async Task Repeat_delete_is_404_with_one_tombstone_row_and_object()
    {
        Guid id;
        await using (var db = Factory.CreateDbContext())
        {
            id = (await SeedInterviewAsync(db, InterviewStatuses.Abandoned)).Id;
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var first = await ApiClient.SendAsync(client, HttpMethod.Delete, $"/api/v1/interviews/{id}", token, null);
        var second = await ApiClient.SendAsync(client, HttpMethod.Delete, $"/api/v1/interviews/{id}", token, null);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        await using var check = Factory.CreateDbContext();
        Assert.Single(await check.DeletionTombstones.ToListAsync(Ct));
        Assert.Single(Storage.Objects);
        Assert.Single(await check.AuditEvents
            .Where(entry => entry.EventType == "interview.deleted" && entry.SubjectId == id.ToString())
            .ToListAsync(Ct));
    }

    [Fact]
    public async Task Two_interviews_share_a_version_then_one_is_deleted()
    {
        Guid first;
        Guid second;
        Guid jobVersionId;
        await using (var db = Factory.CreateDbContext())
        {
            var jobId = await SeedJobDescriptionAsync(db, Hash('a'));
            jobVersionId = await db.JobDescriptionVersions
                .Where(version => version.JobDescriptionId == jobId)
                .Select(version => version.Id)
                .FirstAsync(Ct);
            await db.Database.ExecuteSqlAsync(
                $"UPDATE job_description_versions SET used_at = now() WHERE id = {jobVersionId}", Ct);
            first = (await SeedInterviewAsync(db, InterviewStatuses.Ended, jobVersionId: jobVersionId)).Id;
            second = (await SeedInterviewAsync(db, InterviewStatuses.Ended, jobVersionId: jobVersionId)).Id;
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(
                client, HttpMethod.Delete, $"/api/v1/interviews/{first}", token, null)).StatusCode);

        await using (var check = Factory.CreateDbContext())
        {
            Assert.NotNull((await check.JobDescriptionVersions.SingleAsync(Ct)).UsedAt);
        }

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(
                client, HttpMethod.Delete, $"/api/v1/interviews/{second}", token, null)).StatusCode);

        await using var final = Factory.CreateDbContext();
        Assert.Null((await final.JobDescriptionVersions.SingleAsync(Ct)).UsedAt);
    }

    [Fact]
    public async Task Deleting_the_last_reference_clears_used_at()
    {
        Guid id;
        Guid jobVersionId;
        Guid resumeVersionId;
        await using (var db = Factory.CreateDbContext())
        {
            var jobId = await SeedJobDescriptionAsync(db, Hash('a'));
            jobVersionId = await db.JobDescriptionVersions
                .Where(version => version.JobDescriptionId == jobId)
                .Select(version => version.Id)
                .FirstAsync(Ct);
            var resumeId = await SeedResumeAsync(db, Hash('b'));
            resumeVersionId = await db.ResumeVersions
                .Where(version => version.ResumeId == resumeId)
                .Select(version => version.Id)
                .FirstAsync(Ct);
            await db.Database.ExecuteSqlAsync(
                $"UPDATE job_description_versions SET used_at = now() WHERE id = {jobVersionId}", Ct);
            await db.Database.ExecuteSqlAsync(
                $"UPDATE resume_versions SET used_at = now() WHERE id = {resumeVersionId}", Ct);
            id = (await SeedInterviewAsync(
                db,
                InterviewStatuses.Ended,
                jobVersionId: jobVersionId,
                resumeVersionId: resumeVersionId)).Id;
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/interviews/{id}", token, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var check = Factory.CreateDbContext();
        Assert.Null((await check.JobDescriptionVersions.SingleAsync(Ct)).UsedAt);
        Assert.Null((await check.ResumeVersions.SingleAsync(Ct)).UsedAt);
        Assert.True(Storage.Objects.ContainsKey((await check.ResumeVersions.SingleAsync(Ct)).R2ObjectKey));
    }

    [Fact]
    public async Task Tombstone_write_failure_keeps_the_interview()
    {
        Guid id;
        await using (var db = Factory.CreateDbContext())
        {
            id = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
        }

        Storage.FailWrites = true;
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/interviews/{id}", token, null);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("DELETION_TOMBSTONE_FAILED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Interviews.AnyAsync(row => row.Id == id, Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
    }

    [Fact]
    public async Task Signed_out_delete_is_401()
    {
        Guid id;
        await using (var db = Factory.CreateDbContext())
        {
            id = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
        }

        using var host = Host();
        using var client = host.CreateClient();

        var response = await client.DeleteAsync($"/api/v1/interviews/{id}", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_the_interview_then_its_document_succeeds()
    {
        Guid interviewId;
        Guid jobId;
        await using (var db = Factory.CreateDbContext())
        {
            jobId = await SeedJobDescriptionAsync(db, "hash-1");
            var versionId = (await db.JobDescriptionVersions.SingleAsync(Ct)).Id;
            interviewId = (await SeedInterviewAsync(
                db, InterviewStatuses.Ended, jobVersionId: versionId)).Id;
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(client, HttpMethod.Delete, $"/api/v1/interviews/{interviewId}", token, null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(client, HttpMethod.Delete, $"/api/v1/job-descriptions/{jobId}", token, null)).StatusCode);
    }

    private static string[] PropertyNames(JsonDocument document) =>
        document.RootElement.EnumerateObject().Select(property => property.Name).Order().ToArray();
}

