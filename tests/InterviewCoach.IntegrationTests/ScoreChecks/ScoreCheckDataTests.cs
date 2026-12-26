using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Content;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Deletion;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.ScoreChecks;

[Collection("api")]
public sealed class ScoreCheckDataTests(ApiFactory factory) : DeletionTestBase(factory)
{
    [Fact]
    public async Task Score_checks_and_content_reports_are_exported_per_user_and_deleted_with_their_owner()
    {
        using var host = Host();
        var a = await SignInAsync(host, "score-data-a");
        var b = await SignInAsync(host, "score-data-b");
        var aDeleted = await SeedScoreCheckAsync(a.UserId);
        var aKept = await SeedScoreCheckAsync(a.UserId);
        var bKept = await SeedScoreCheckAsync(b.UserId);
        await SeedContentReportAsync(a.UserId);
        await SeedContentReportAsync(b.UserId);

        var export = await a.Client.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        using var document = JsonDocument.Parse(await export.Content.ReadAsStringAsync(Ct));
        var checks = document.RootElement.GetProperty("scoreChecks").EnumerateArray().ToList();
        Assert.Equal(
            new[] { aDeleted.CheckId, aKept.CheckId }.Order(),
            checks.Select(row => row.GetProperty("id").GetGuid()).Order());
        var report = Assert.Single(document.RootElement.GetProperty("contentReports").EnumerateArray().ToList());
        Assert.Equal(a.UserId, report.GetProperty("userId").GetGuid());

        var deletedInterview = await ApiClient.SendAsync(
            a.Client, HttpMethod.Delete, $"/api/v1/interviews/{aDeleted.InterviewId}", a.Token, null);
        Assert.Equal(HttpStatusCode.NoContent, deletedInterview.StatusCode);
        Assert.Equal((1, 1), await CountAsync(a.UserId));

        var deleteAll = await ApiClient.SendAsync(
            a.Client, HttpMethod.Delete, "/api/v1/data", a.Token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleteAll.StatusCode);
        Assert.Equal((0, 0), await CountAsync(a.UserId));
        Assert.Equal((1, 1), await CountAsync(b.UserId));

        var deleteAccount = await ApiClient.SendAsync(
            b.Client, HttpMethod.Delete, "/api/v1/account", b.Token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleteAccount.StatusCode);
        Assert.Equal((0, 0), await CountAsync(b.UserId));
    }

    [Fact]
    public async Task A_score_check_cannot_point_at_another_users_interview_or_turn()
    {
        using var host = Host();
        var a = await SignInAsync(host, "score-owner-a");
        var b = await SignInAsync(host, "score-owner-b");
        var own = await SeedScoreCheckAsync(a.UserId);
        var other = await SeedScoreCheckAsync(b.UserId);

        await using var db = Factory.CreateDbContextForUser(a.UserId);
        foreach (var (interviewId, turnId) in new[]
                 {
                     (other.InterviewId, own.TurnId),
                     (own.InterviewId, other.TurnId),
                 })
        {
            db.ScoreChecks.Add(NewScoreCheck(interviewId, turnId));
            using var scope = ApiFactory.UserScope(a.UserId);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("Cannot link a row to another user's record.", error.Message);
            db.ChangeTracker.Clear();
        }
    }

    private static ScoreCheck NewScoreCheck(Guid interviewId, Guid turnId) => new()
    {
        Id = Guid.NewGuid(),
        InterviewId = interviewId,
        TurnId = turnId,
        Reason = "too_low",
        FirstScores = "{}",
        SecondScores = "{}",
        FirstModelId = "test-reasoning",
        FirstPromptVersion = "answer-eval-7",
        FirstOverall = 7.25m,
        SecondOverall = 7.50m,
        Agreement = "agree",
        ModelId = "test-reasoning",
        PromptVersion = "answer-eval-7",
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host,
        string prefix)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = Factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task<(Guid InterviewId, Guid TurnId, Guid CheckId)> SeedScoreCheckAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        var interview = await SeedInterviewAsync(db, InterviewStatuses.Ended);
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interview.Id,
            Sequence = 1,
            Question = "Q",
            CompetencyKey = "c",
            QuestionType = "opening",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.InterviewTurns.Add(turn);
        var check = NewScoreCheck(interview.Id, turn.Id);
        db.ScoreChecks.Add(check);
        await db.SaveChangesAsync(Ct);
        return (interview.Id, turn.Id, check.Id);
    }

    private async Task SeedContentReportAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        db.ContentReports.Add(new ContentReport
        {
            Id = Guid.NewGuid(),
            ContentType = "glossary_term",
            ContentId = "term",
            Reason = "wrong",
            Note = "A note.",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<(int ScoreChecks, int ContentReports)> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        return (await db.ScoreChecks.CountAsync(Ct), await db.ContentReports.CountAsync(Ct));
    }
}
