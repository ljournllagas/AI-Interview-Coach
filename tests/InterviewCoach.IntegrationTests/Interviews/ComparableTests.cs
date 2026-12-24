using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class ComparableTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Profile = "dotnet-backend-engineer";

    private static readonly DateTimeOffset Newest = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Report_lists_other_ended_interviews_from_the_same_cohort()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var current = await SeedAsync(endedAt: Newest.AddDays(1));
        await AddReportAsync(current, 1, ReportStatuses.Completed, 7m);
        var newest = await SeedAsync(endedAt: Newest);
        await AddReportAsync(newest, 1, ReportStatuses.Completed, 8m);
        var older = await SeedAsync(endedAt: Newest.AddDays(-1));
        await AddReportAsync(older, 1, ReportStatuses.Completed, 6m);
        await AddReportAsync(await SeedAsync(level: InterviewTargetLevels.Senior), 1, ReportStatuses.Completed, 9m);
        await AddReportAsync(await SeedAsync(profile: "ai-engineer"), 1, ReportStatuses.Completed, 9m);
        await AddReportAsync(await SeedAsync(mode: InterviewModes.Learning), 1, ReportStatuses.Completed, 9m);
        var abandoned = await SeedAsync(status: InterviewStatuses.Abandoned);
        await AddReportAsync(abandoned, 1, ReportStatuses.Completed, 9m);
        await AddReportAsync(
            await SeedAsync(level: InterviewTargetLevels.AiAssessed),
            1,
            ReportStatuses.Completed,
            9m);
        await SeedAsync(endedAt: Newest.AddDays(-2));

        var comparable = await ComparableAsync(client, current);

        Assert.Equal([newest, older], comparable.Select(item => item.GetProperty("interviewId").GetGuid()));
        Assert.Equal(8m, comparable[0].GetProperty("overall").GetDecimal());
        Assert.Equal(Newest, comparable[0].GetProperty("endedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Report_collapses_retried_interviews_to_the_latest_completed_report()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var current = await SeedAsync(endedAt: Newest.AddDays(1));
        await AddReportAsync(current, 1, ReportStatuses.Completed, 7m);
        var retried = await SeedAsync(endedAt: Newest);
        await AddReportAsync(retried, 1, ReportStatuses.Completed, 5m);
        await AddReportAsync(retried, 2, ReportStatuses.Completed, 9m);

        var comparable = await ComparableAsync(client, current);

        var item = Assert.Single(comparable);
        Assert.Equal(retried, item.GetProperty("interviewId").GetGuid());
        Assert.Equal(9m, item.GetProperty("overall").GetDecimal());
    }

    [Fact]
    public async Task Report_excludes_an_older_completed_report_when_the_latest_attempt_failed()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var current = await SeedAsync(endedAt: Newest.AddDays(1));
        await AddReportAsync(current, 1, ReportStatuses.Completed, 7m);
        var retried = await SeedAsync(endedAt: Newest);
        await AddReportAsync(retried, 1, ReportStatuses.Completed, 8m);
        await AddReportAsync(retried, 2, ReportStatuses.Failed, null);

        var comparable = await ComparableAsync(client, current);

        Assert.Empty(comparable);
    }

    [Fact]
    public async Task Report_has_no_comparables_until_its_latest_report_is_completed()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var current = await SeedAsync(endedAt: Newest.AddDays(1));
        await AddReportAsync(current, 1, ReportStatuses.Completed, 7m);
        await AddReportAsync(current, 2, ReportStatuses.Failed, null);
        var candidate = await SeedAsync(endedAt: Newest);
        await AddReportAsync(candidate, 1, ReportStatuses.Completed, 8m);

        var comparable = await ComparableAsync(client, current);

        Assert.Empty(comparable);
    }

    [Fact]
    public async Task Learning_and_ai_assessed_reports_have_no_comparables()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var learning = await SeedAsync(endedAt: Newest.AddDays(1), mode: InterviewModes.Learning);
        await AddReportAsync(learning, 1, ReportStatuses.Completed, 7m);
        var aiAssessed = await SeedAsync(
            endedAt: Newest.AddDays(1),
            level: InterviewTargetLevels.AiAssessed);
        await AddReportAsync(aiAssessed, 1, ReportStatuses.Completed, 7m);
        await AddReportAsync(await SeedAsync(endedAt: Newest), 1, ReportStatuses.Completed, 8m);

        Assert.Empty(await ComparableAsync(client, learning));
        Assert.Empty(await ComparableAsync(client, aiAssessed));
    }

    [Fact]
    public async Task Report_returns_the_newest_ten_comparables()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var current = await SeedAsync(endedAt: Newest.AddDays(1));
        await AddReportAsync(current, 1, ReportStatuses.Completed, 7m);
        var candidates = new List<Guid>();
        for (var index = 0; index < 11; index++)
        {
            var id = await SeedAsync(endedAt: Newest.AddDays(-index));
            await AddReportAsync(id, 1, ReportStatuses.Completed, 8m);
            candidates.Add(id);
        }

        var comparable = await ComparableAsync(client, current);

        Assert.Equal(candidates.Take(10), comparable.Select(item => item.GetProperty("interviewId").GetGuid()));
        Assert.DoesNotContain(candidates[10], comparable.Select(item => item.GetProperty("interviewId").GetGuid()));
    }

    [Fact]
    public async Task Retry_returns_the_same_comparable_list()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var current = await SeedAsync(endedAt: Newest.AddDays(1));
        await AddReportAsync(current, 1, ReportStatuses.Failed, null);
        await AddTurnAsync(current);
        var candidate = await SeedAsync(endedAt: Newest);
        await AddReportAsync(candidate, 1, ReportStatuses.Completed, 8m);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{current}/report/retry",
            token,
            null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var item = Assert.Single(body.GetProperty("comparable").EnumerateArray());
        Assert.Equal(candidate, item.GetProperty("interviewId").GetGuid());
    }

    private async Task<Guid> SeedAsync(
        string profile = Profile,
        string level = InterviewTargetLevels.Mid,
        string mode = InterviewModes.Interview,
        DateTimeOffset? endedAt = null,
        string status = InterviewStatuses.Ended)
    {
        await using var db = Factory.CreateDbContext();
        var profileRow = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profile, Ct);
        var version = await db.CareerProfileVersions.SingleAsync(
            row => row.CareerProfileId == profileRow.Id
                && row.VersionNumber == profileRow.CurrentVersionNumber,
            Ct);
        var now = DateTimeOffset.UtcNow;
        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = status,
            EndedAt = endedAt ?? Newest,
            CareerProfileKey = profile,
            CareerProfileId = profileRow.Id,
            CareerProfileVersionId = version.Id,
            ProfileVersionNumber = version.VersionNumber,
            RubricVersion = version.RubricVersion,
            Mode = mode,
            Channel = InterviewChannels.Text,
            TargetLevel = level,
            StartingLevel = InterviewTargetLevels.Mid,
            TargetRoleTitle = "Engineer",
            DurationLimitMinutes = 30,
            Plan = "{}",
            LastCheckpointAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Interviews.Add(interview);
        await db.SaveChangesAsync(Ct);
        return interview.Id;
    }

    private async Task AddReportAsync(Guid interviewId, int version, string status, decimal? overall)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        db.InterviewReports.Add(new InterviewReport
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Version = version,
            Status = status,
            Report = overall is { } value ? $$"""{"overall":{{value}}}""" : null,
            CoveragePartial = false,
            ModelId = "test-economy",
            PromptVersion = "report-1",
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task AddTurnAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        db.InterviewTurns.Add(new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = 1,
            Question = "A question?",
            Answer = "An answer.",
            CompetencyKey = "dotnet.async-concurrency",
            QuestionType = "concept",
            CreatedAt = now,
            AnsweredAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private static async Task<List<JsonElement>> ComparableAsync(HttpClient client, Guid interviewId)
    {
        var body = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/interviews/{interviewId}/report", Ct));
        return body.GetProperty("comparable").EnumerateArray().ToList();
    }
}
