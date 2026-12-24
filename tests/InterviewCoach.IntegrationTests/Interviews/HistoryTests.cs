using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class HistoryTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private static readonly DateTimeOffset EndedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset AbandonedAt = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset ExpiredAt = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task List_filters_by_status_with_one_row_per_interview()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var (ended, abandoned, expired, open) = await SeedClosedAsync();

        Assert.Equal([ended], await IdsAsync(client, "status=ended"));
        Assert.Equal([abandoned], await IdsAsync(client, "status=abandoned"));
        Assert.Equal([expired], await IdsAsync(client, "status=expired"));
        Assert.Equal(
            new[] { ended, abandoned, expired, open }.Order(),
            (await IdsAsync(client, "")).Order());
    }

    [Fact]
    public async Task List_returns_closed_at_the_latest_report_status_and_the_snapshotted_name()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var (ended, abandoned, expired, open) = await SeedClosedAsync();
        await InsertReportAsync(ended, 1, ReportStatuses.Completed);
        await InsertReportAsync(ended, 2, ReportStatuses.Failed);

        var rows = await ListAsync(client, "");

        var endedRow = Row(rows, ended);
        Assert.Equal(EndedAt, endedRow.GetProperty("closedAt").GetDateTimeOffset());
        Assert.Equal(ReportStatuses.Failed, endedRow.GetProperty("reportStatus").GetString());
        var abandonedRow = Row(rows, abandoned);
        Assert.Equal(AbandonedAt, abandonedRow.GetProperty("closedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, abandonedRow.GetProperty("reportStatus").ValueKind);
        var expiredRow = Row(rows, expired);
        Assert.Equal(ExpiredAt, expiredRow.GetProperty("closedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, expiredRow.GetProperty("reportStatus").ValueKind);
        var openRow = Row(rows, open);
        Assert.Equal(JsonValueKind.Null, openRow.GetProperty("closedAt").ValueKind);

        var displayName = await VersionDisplayNameAsync(ended);
        Assert.Equal(displayName, endedRow.GetProperty("careerProfileDisplayName").GetString());
        Assert.Equal(JsonValueKind.String, endedRow.GetProperty("updatedAt").ValueKind);
    }

    [Fact]
    public async Task List_filters_by_career_profile_and_uses_the_version_display_name()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        Guid backend;
        Guid ai;
        await using (var db = Factory.CreateDbContext())
        {
            backend = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
            ai = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
        }

        await MoveToProfileAsync(backend, "dotnet-backend-engineer");
        await MoveToProfileAsync(ai, "ai-engineer");
        await SetProfileDisplayNameAsync("ai-engineer", "Renamed Profile");

        try
        {
            var aiIds = await IdsAsync(client, "careerProfileKey=ai-engineer");
            var backendRows = await ListAsync(client, "careerProfileKey=dotnet-backend-engineer");

            Assert.Equal([ai], aiIds);
            var aiRow = Row(await ListAsync(client, "careerProfileKey=ai-engineer"), ai);
            Assert.Equal("AI Engineer", aiRow.GetProperty("careerProfileDisplayName").GetString());
            var backendRow = Assert.Single(backendRows.EnumerateArray());
            Assert.Equal(backend, backendRow.GetProperty("id").GetGuid());
            Assert.Equal(
                ".NET Backend Engineer",
                backendRow.GetProperty("careerProfileDisplayName").GetString());
        }
        finally
        {
            await SetProfileDisplayNameAsync("ai-engineer", "AI Engineer");
        }
    }

    [Fact]
    public async Task List_rejects_an_unknown_status_and_profile_key()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var badStatus = await client.GetAsync("/api/v1/interviews?status=open", Ct);
        var badKey = await client.GetAsync("/api/v1/interviews?careerProfileKey=nope", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
        Assert.Equal(
            "Use all, ended, abandoned or expired.",
            (await ApiClient.ReadJson(badStatus)).GetProperty("errors").GetProperty("status")[0].GetString());
        Assert.Equal(HttpStatusCode.BadRequest, badKey.StatusCode);
        Assert.Equal(
            "Choose a career profile.",
            (await ApiClient.ReadJson(badKey))
                .GetProperty("errors")
                .GetProperty("careerProfileKey")[0]
                .GetString());
    }

    private async Task<(Guid Ended, Guid Abandoned, Guid Expired, Guid Open)> SeedClosedAsync()
    {
        Guid ended;
        Guid abandoned;
        Guid expired;
        Guid open;
        await using (var db = Factory.CreateDbContext())
        {
            ended = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
            abandoned = (await SeedInterviewAsync(db, InterviewStatuses.Abandoned)).Id;
            expired = (await SeedInterviewAsync(db, InterviewStatuses.Expired)).Id;
            open = (await SeedInterviewAsync(db, InterviewStatuses.Ready)).Id;
        }

        await ExecuteAsync(
            $"""
            UPDATE interviews SET ended_at = {EndedAt} WHERE id = {ended};
            UPDATE interviews SET abandoned_at = {AbandonedAt} WHERE id = {abandoned};
            UPDATE interviews SET expired_at = {ExpiredAt} WHERE id = {expired};
            """);
        return (ended, abandoned, expired, open);
    }

    private async Task<JsonElement> ListAsync(HttpClient client, string query) =>
        await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews?{query}", Ct));

    private async Task<List<Guid>> IdsAsync(HttpClient client, string query) =>
        (await ListAsync(client, query)).EnumerateArray()
        .Select(item => item.GetProperty("id").GetGuid())
        .ToList();

    private static JsonElement Row(JsonElement rows, Guid id) =>
        rows.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id);

    private async Task InsertReportAsync(Guid interviewId, int version, string status)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        db.InterviewReports.Add(new InterviewReport
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Version = version,
            Status = status,
            Report = status == ReportStatuses.Completed ? """{"overall":7.0}""" : null,
            CoveragePartial = false,
            ModelId = "test-economy",
            PromptVersion = "report-1",
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<string> VersionDisplayNameAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Interviews
            .Where(interview => interview.Id == interviewId)
            .Join(
                db.CareerProfileVersions,
                interview => interview.CareerProfileVersionId,
                version => version.Id,
                (_, version) => version.DisplayName)
            .SingleAsync(Ct);
    }

    private async Task MoveToProfileAsync(Guid interviewId, string profileKey)
    {
        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var version = await db.CareerProfileVersions.SingleAsync(
            row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber, Ct);
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET career_profile_key = {profileKey}, career_profile_id = {profile.Id},
                career_profile_version_id = {version.Id}, profile_version_number = {version.VersionNumber},
                rubric_version = {version.RubricVersion}
            WHERE id = {interviewId}
            """,
            Ct);
    }

    private async Task SetProfileDisplayNameAsync(string profileKey, string displayName)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE career_profiles SET display_name = {displayName} WHERE profile_key = {profileKey}",
            Ct);
    }

    private async Task ExecuteAsync(FormattableString sql)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(sql, Ct);
    }
}
