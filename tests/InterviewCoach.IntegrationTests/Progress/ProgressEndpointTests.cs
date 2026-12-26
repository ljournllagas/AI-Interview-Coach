using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Progress;

[Collection("api-progress")]
public sealed class ProgressEndpointTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Dotnet = "dotnet-backend-engineer";

    private const string Ai = "ai-engineer";

    private static readonly DateTimeOffset Base = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Progress_routes_require_auth_and_mutations_require_antiforgery()
    {
        using var host = Factory.WithConfig();
        var skill = await SkillAsync(Dotnet, "async-await");
        using (var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        }))
        {
            foreach (var path in EndpointPaths(Dotnet))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(path, Ct)).StatusCode);
            }

            var put = await ApiClient.SendAsync(
                anonymous,
                HttpMethod.Put,
                $"/api/v1/progress/skills/{skill.Id}/manual-level",
                null,
                new { careerProfileKey = Dotnet, proficiency = "advanced", explanation = "Reason." });
            var complete = await ApiClient.SendAsync(
                anonymous,
                HttpMethod.Post,
                $"/api/v1/learning-recommendations/{Guid.NewGuid()}/complete?careerProfileKey={Dotnet}",
                null,
                null);
            Assert.Equal(HttpStatusCode.Unauthorized, put.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, complete.StatusCode);
        }

        var (client, token) = await ApiClient.SignedInAsync(host);
        var withoutTokenPut = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/progress/skills/{skill.Id}/manual-level",
            null,
            new { careerProfileKey = Dotnet, proficiency = "advanced", explanation = "Reason." });
        var withoutTokenComplete = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{Guid.NewGuid()}/complete?careerProfileKey={Dotnet}",
            null,
            null);

        Assert.Equal(HttpStatusCode.BadRequest, withoutTokenPut.StatusCode);
        Assert.Equal("application/problem+json", withoutTokenPut.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.BadRequest, withoutTokenComplete.StatusCode);
        Assert.Equal("application/problem+json", withoutTokenComplete.Content.Headers.ContentType?.MediaType);
        Assert.NotEqual(0, token.Length);
    }

    [Fact]
    public async Task Profile_key_is_validated_and_non_active_profiles_are_404()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        foreach (var basePath in new[]
        {
            "/api/v1/progress/overview",
            "/api/v1/progress/skills",
            "/api/v1/learning-recommendations",
        })
        {
            await AssertValidationAsync(
                await client.GetAsync(basePath, Ct),
                "careerProfileKey",
                "Choose a career profile.");
            await AssertValidationAsync(
                await client.GetAsync($"{basePath}?careerProfileKey=%20%20", Ct),
                "careerProfileKey",
                "Choose a career profile.");
            await AssertProblemAsync(
                await client.GetAsync($"{basePath}?careerProfileKey=no-such-profile", Ct),
                HttpStatusCode.NotFound,
                "CAREER_PROFILE_NOT_FOUND",
                "Career Profile not found.");
        }

        var blankBody = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/progress/skills/{Guid.NewGuid()}/manual-level",
            token,
            new { careerProfileKey = " ", proficiency = "not-a-level", explanation = "" });
        var blankProblem = await ApiClient.ReadJson(blankBody);
        Assert.Equal(HttpStatusCode.BadRequest, blankBody.StatusCode);
        Assert.Equal(
            "Choose a career profile.",
            blankProblem.GetProperty("errors").GetProperty("careerProfileKey").EnumerateArray().First().GetString());
        Assert.False(blankProblem.GetProperty("errors").TryGetProperty("proficiency", out _));
        Assert.False(blankProblem.GetProperty("errors").TryGetProperty("explanation", out _));

        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Put,
                $"/api/v1/progress/skills/{Guid.NewGuid()}/manual-level",
                token,
                new { careerProfileKey = "no-such-profile", proficiency = "not-a-level", explanation = "" }),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");

        await AssertValidationAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-recommendations/{Guid.NewGuid()}/complete",
                token,
                null),
            "careerProfileKey",
            "Choose a career profile.");
        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-recommendations/{Guid.NewGuid()}/complete?careerProfileKey=no-such-profile",
                token,
                null),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");

        foreach (var lifecycle in new[] { "planned", "retired" })
        {
            await SetLifecycleAsync(Ai, lifecycle);
            try
            {
                foreach (var path in EndpointPaths(Ai))
                {
                    await AssertProblemAsync(
                        await client.GetAsync(path, Ct),
                        HttpStatusCode.NotFound,
                        "CAREER_PROFILE_NOT_FOUND",
                        "Career Profile not found.");
                }

                await AssertProblemAsync(
                    await ApiClient.SendAsync(
                        client,
                        HttpMethod.Put,
                        $"/api/v1/progress/skills/{Guid.NewGuid()}/manual-level",
                        token,
                        new { careerProfileKey = Ai, proficiency = "advanced", explanation = "Reason." }),
                    HttpStatusCode.NotFound,
                    "CAREER_PROFILE_NOT_FOUND",
                    "Career Profile not found.");
                await AssertProblemAsync(
                    await ApiClient.SendAsync(
                        client,
                        HttpMethod.Post,
                        $"/api/v1/learning-recommendations/{Guid.NewGuid()}/complete?careerProfileKey={Ai}",
                        token,
                        null),
                    HttpStatusCode.NotFound,
                    "CAREER_PROFILE_NOT_FOUND",
                    "Career Profile not found.");
            }
            finally
            {
                await SetLifecycleAsync(Ai, "active");
            }
        }
    }

    [Fact]
    public async Task Manual_level_validation_order_messages_and_success_response()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        await AssertProblemAsync(
            await PutManualAsync(client, token, Guid.NewGuid(), Dotnet, "not-a-level", ""),
            HttpStatusCode.NotFound,
            "SKILL_NOT_FOUND",
            "Skill not found.");

        await AssertProblemAsync(
            await PutManualAsync(client, token, skill.Id, Ai, "not-a-level", ""),
            HttpStatusCode.NotFound,
            "SKILL_NOT_FOUND",
            "Skill not found.");

        var invalid = await PutManualAsync(client, token, skill.Id, Dotnet, "wizard", "   ");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var invalidBody = await ApiClient.ReadJson(invalid);
        var errors = invalidBody.GetProperty("errors");
        Assert.Equal(
            "Choose a proficiency level.",
            errors.GetProperty("proficiency").EnumerateArray().First().GetString());
        Assert.Equal(
            "Explain this change in 1 to 500 characters.",
            errors.GetProperty("explanation").EnumerateArray().First().GetString());

        await AssertValidationAsync(
            await PutManualAsync(client, token, skill.Id, Dotnet, "advanced", new string('x', 501)),
            "explanation",
            "Explain this change in 1 to 500 characters.");

        var response = await PutManualAsync(client, token, skill.Id, Dotnet, "advanced", "  Shipped an async pipeline.  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.False(body.TryGetProperty("skills", out _));
        Assert.Equal(skill.Id, body.GetProperty("id").GetGuid());
        Assert.Equal("async-await", body.GetProperty("skillKey").GetString());
        Assert.Equal("advanced", body.GetProperty("proficiency").GetString());
        Assert.Equal("manual", body.GetProperty("source").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("confidence").ValueKind);
        Assert.Equal("Shipped an async pipeline.", body.GetProperty("manualExplanation").GetString());
        Assert.Equal(0, body.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(0, body.GetProperty("qualifyingCount").GetInt32());
        var history = body.GetProperty("history").EnumerateArray().Single();
        Assert.Equal("manual", history.GetProperty("source").GetString());
        Assert.Equal("advanced", history.GetProperty("proficiency").GetString());
        Assert.Equal(JsonValueKind.Null, history.GetProperty("confidence").ValueKind);
        Assert.Equal(JsonValueKind.Null, history.GetProperty("evidence").ValueKind);
        Assert.Equal("Shipped an async pipeline.", history.GetProperty("explanation").GetString());
        Assert.Equal(JsonValueKind.Null, history.GetProperty("interviewId").ValueKind);
        Assert.Equal(JsonValueKind.Null, history.GetProperty("turnId").ValueKind);
        Assert.Equal(JsonValueKind.Null, history.GetProperty("competencyKey").ValueKind);
        await AssertSingleManualRowAsync(profile.ProfileId, skill.Id, "advanced", "Shipped an async pipeline.");
    }

    [Fact]
    public async Task Overview_with_no_reports_is_empty_and_conservative()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetOverviewAsync(client, Dotnet);

        Assert.Equal(Dotnet, body.GetProperty("careerProfileKey").GetString());
        Assert.Equal(".NET Backend Engineer", body.GetProperty("displayName").GetString());
        Assert.Equal(3, body.GetProperty("profileVersionNumber").GetInt32());
        Assert.Equal("2", body.GetProperty("rubricVersion").GetString());
        Assert.Equal(0, body.GetProperty("completedReportCount").GetInt32());
        Assert.Equal(0, body.GetProperty("recentReports").GetArrayLength());
        Assert.Equal(0, body.GetProperty("comparable").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("latest").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("previous").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("delta").ValueKind);
        Assert.Equal(0, body.GetProperty("dimensions").GetArrayLength());
        Assert.Equal(0, body.GetProperty("recurringGaps").GetArrayLength());
    }

    [Fact]
    public async Task Overview_with_one_comparable_report_has_latest_but_no_delta()
    {
        var interviewId = await SeedInterviewAsync(endedAt: Base);
        await SeedReportAsync(
            interviewId,
            version: 1,
            status: ReportStatuses.Completed,
            overall: 7m,
            dimensions: [Dimension("technical_accuracy", 8, true, "Technical Accuracy")],
            weaknesses: ["Rarely mentions monitoring"]);

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetOverviewAsync(client, Dotnet);

        Assert.Equal(1, body.GetProperty("completedReportCount").GetInt32());
        var recent = body.GetProperty("recentReports").EnumerateArray().Single();
        Assert.Equal(interviewId, recent.GetProperty("interviewId").GetGuid());
        Assert.Equal("mid", recent.GetProperty("targetLevel").GetString());
        Assert.Equal("2", recent.GetProperty("rubricVersion").GetString());
        Assert.Equal("interview", recent.GetProperty("mode").GetString());
        Assert.Equal(7m, recent.GetProperty("overall").GetDecimal());
        Assert.True(recent.GetProperty("comparable").GetBoolean());

        var comparable = body.GetProperty("comparable").EnumerateArray().Single();
        Assert.Equal(interviewId, comparable.GetProperty("interviewId").GetGuid());
        Assert.Equal(8m, comparable.GetProperty("dimensions")[0].GetProperty("weight").GetDecimal());
        var latest = body.GetProperty("latest");
        Assert.Equal(interviewId, latest.GetProperty("interviewId").GetGuid());
        Assert.Equal(7m, latest.GetProperty("overall").GetDecimal());
        Assert.Equal(1, latest.GetProperty("dimensions").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("previous").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("delta").ValueKind);

        var dimension = body.GetProperty("dimensions").EnumerateArray().Single();
        Assert.Equal("technical_accuracy", dimension.GetProperty("key").GetString());
        Assert.Equal("Technical Accuracy", dimension.GetProperty("displayName").GetString());
        Assert.Equal(8m, dimension.GetProperty("score").GetDecimal());
        Assert.Equal(1, dimension.GetProperty("assessedCount").GetInt32());
        Assert.Equal(interviewId, dimension.GetProperty("latestInterviewId").GetGuid());

        var gap = body.GetProperty("recurringGaps").EnumerateArray().Single();
        Assert.Equal("Rarely mentions monitoring", gap.GetProperty("label").GetString());
        Assert.Equal(1, gap.GetProperty("count").GetInt32());
        Assert.Equal(interviewId, gap.GetProperty("latestInterviewId").GetGuid());
    }

    [Fact]
    public async Task Overview_with_two_comparable_reports_computes_delta_and_dimension_averages()
    {
        var olderId = await SeedInterviewAsync(endedAt: Base);
        await SeedReportAsync(
            olderId,
            1,
            ReportStatuses.Completed,
            6.8m,
            dimensions:
            [
                Dimension("technical_accuracy", 7, true, "Technical Accuracy"),
                Dimension("depth_of_knowledge", 6, true, "Depth of Knowledge"),
            ]);
        var newerId = await SeedInterviewAsync(endedAt: Base.AddDays(1));
        await SeedReportAsync(
            newerId,
            1,
            ReportStatuses.Completed,
            7.5m,
            dimensions:
            [
                Dimension("technical_accuracy", 8, true, "Technical Accuracy"),
                Dimension("depth_of_knowledge", 4, false, "Depth of Knowledge"),
            ]);

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetOverviewAsync(client, Dotnet);

        Assert.Equal(
            [olderId, newerId],
            body.GetProperty("comparable").EnumerateArray().Select(item => item.GetProperty("interviewId").GetGuid()));
        Assert.Equal(newerId, body.GetProperty("latest").GetProperty("interviewId").GetGuid());
        Assert.Equal(olderId, body.GetProperty("previous").GetProperty("interviewId").GetGuid());
        Assert.Equal(0.7m, body.GetProperty("delta").GetDecimal());

        var dimensions = body.GetProperty("dimensions").EnumerateArray().ToList();
        Assert.Equal(2, dimensions.Count);
        Assert.Equal("depth_of_knowledge", dimensions[0].GetProperty("key").GetString());
        Assert.Equal(6m, dimensions[0].GetProperty("score").GetDecimal());
        Assert.Equal(1, dimensions[0].GetProperty("assessedCount").GetInt32());
        Assert.Equal(olderId, dimensions[0].GetProperty("latestInterviewId").GetGuid());
        Assert.Equal("technical_accuracy", dimensions[1].GetProperty("key").GetString());
        Assert.Equal(7.5m, dimensions[1].GetProperty("score").GetDecimal());
        Assert.Equal(2, dimensions[1].GetProperty("assessedCount").GetInt32());
        Assert.Equal(newerId, dimensions[1].GetProperty("latestInterviewId").GetGuid());
    }

    [Fact]
    public async Task Overview_excludes_non_comparable_and_latest_attempt_failed_or_pending_reports()
    {
        var olderId = await SeedInterviewAsync(endedAt: Base.AddDays(8));
        await SeedReportAsync(olderId, 1, ReportStatuses.Completed, 7m, weaknesses: ["Shared gap"]);
        var newestId = await SeedInterviewAsync(endedAt: Base.AddDays(10));
        await SeedReportAsync(newestId, 1, ReportStatuses.Completed, 8m, weaknesses: ["shared gap"]);

        var learningId = await SeedInterviewAsync(mode: InterviewModes.Learning, endedAt: Base.AddDays(12));
        await SeedReportAsync(learningId, 1, ReportStatuses.Completed, 9m, weaknesses: ["Learning gap"]);
        var aiAssessedId = await SeedInterviewAsync(
            targetLevel: InterviewTargetLevels.AiAssessed,
            endedAt: Base.AddDays(13));
        await SeedReportAsync(aiAssessedId, 1, ReportStatuses.Completed, 9m, weaknesses: ["AI gap"]);
        var seniorId = await SeedInterviewAsync(
            targetLevel: InterviewTargetLevels.Senior,
            endedAt: Base.AddDays(9).AddHours(12));
        await SeedReportAsync(seniorId, 1, ReportStatuses.Completed, 9m);
        var otherRubricId = await SeedInterviewAsync(
            rubricVersion: "3",
            endedAt: Base.AddDays(9));
        await SeedReportAsync(otherRubricId, 1, ReportStatuses.Completed, 9m);

        var failedLatestId = await SeedInterviewAsync(endedAt: Base.AddDays(7));
        await SeedReportAsync(failedLatestId, 1, ReportStatuses.Completed, 6m, weaknesses: ["Hidden failure gap"]);
        await SeedReportAsync(failedLatestId, 2, ReportStatuses.Failed, null);
        var pendingLatestId = await SeedInterviewAsync(endedAt: Base.AddDays(6));
        await SeedReportAsync(pendingLatestId, 1, ReportStatuses.Completed, 6m, weaknesses: ["Pending gap"]);
        await SeedReportAsync(pendingLatestId, 2, ReportStatuses.Pending, null);
        var noOverallId = await SeedInterviewAsync(endedAt: Base.AddDays(5));
        await SeedReportAsync(noOverallId, 1, ReportStatuses.Completed, null, weaknesses: ["No overall gap"]);
        var openId = await SeedInterviewAsync(
            status: InterviewStatuses.Active,
            endedAt: Base.AddDays(13));
        await SeedReportAsync(openId, 1, ReportStatuses.Completed, 9m, weaknesses: ["Open gap"]);

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetOverviewAsync(client, Dotnet);

        Assert.Equal(6, body.GetProperty("completedReportCount").GetInt32());
        Assert.Equal(
            [olderId, newestId],
            body.GetProperty("comparable").EnumerateArray().Select(item => item.GetProperty("interviewId").GetGuid()));
        Assert.Equal(8m, body.GetProperty("latest").GetProperty("overall").GetDecimal());
        Assert.Equal(1.0m, body.GetProperty("delta").GetDecimal());

        var recent = body.GetProperty("recentReports").EnumerateArray().ToList();
        Assert.Equal(
            [aiAssessedId, learningId, newestId, seniorId, otherRubricId, olderId],
            recent.Select(item => item.GetProperty("interviewId").GetGuid()));
        Assert.DoesNotContain(recent, item => item.GetProperty("interviewId").GetGuid() == failedLatestId
            || item.GetProperty("interviewId").GetGuid() == pendingLatestId
            || item.GetProperty("interviewId").GetGuid() == noOverallId
            || item.GetProperty("interviewId").GetGuid() == openId);
        Assert.All(recent, item => Assert.Equal(
            item.GetProperty("interviewId").GetGuid() == olderId
                || item.GetProperty("interviewId").GetGuid() == newestId,
            item.GetProperty("comparable").GetBoolean()));

        var gap = body.GetProperty("recurringGaps").EnumerateArray().Single();
        Assert.Equal("shared gap", gap.GetProperty("label").GetString());
        Assert.Equal(2, gap.GetProperty("count").GetInt32());
        Assert.Equal(newestId, gap.GetProperty("latestInterviewId").GetGuid());
    }

    [Fact]
    public async Task Overview_groups_recurring_gaps_and_ignores_learning_mode_gaps()
    {
        var newestGaps = await SeedInterviewAsync(endedAt: Base.AddDays(4));
        await SeedReportAsync(
            newestGaps,
            1,
            ReportStatuses.Completed,
            8m,
            weaknesses:
            [
                "  rarely   MENTIONS monitoring ",
                "Missing trade-offs",
                "Weak A",
                " Weak A ",
                "",
            ]);
        var olderGaps = await SeedInterviewAsync(endedAt: Base.AddDays(3));
        await SeedReportAsync(
            olderGaps,
            1,
            ReportStatuses.Completed,
            7m,
            weaknesses: ["Rarely mentions monitoring", "missing trade-offs", "Weak A", "Weak B"]);
        var oldestGaps = await SeedInterviewAsync(endedAt: Base.AddDays(2));
        await SeedReportAsync(
            oldestGaps,
            1,
            ReportStatuses.Completed,
            6m,
            weaknesses: ["Rarely mentions monitoring", "Weak B", "Weak C", "Weak D"]);
        var learning = await SeedInterviewAsync(mode: InterviewModes.Learning, endedAt: Base.AddDays(20));
        await SeedReportAsync(learning, 1, ReportStatuses.Completed, 9m, weaknesses: ["Learning gap"]);

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetOverviewAsync(client, Dotnet);

        var gaps = body.GetProperty("recurringGaps").EnumerateArray().ToList();
        Assert.Equal(4, gaps.Count);
        Assert.Equal("rarely MENTIONS monitoring", gaps[0].GetProperty("label").GetString());
        Assert.Equal(3, gaps[0].GetProperty("count").GetInt32());
        Assert.Equal(newestGaps, gaps[0].GetProperty("latestInterviewId").GetGuid());
        Assert.Equal("Missing trade-offs", gaps[1].GetProperty("label").GetString());
        Assert.Equal(2, gaps[1].GetProperty("count").GetInt32());
        Assert.Equal(newestGaps, gaps[1].GetProperty("latestInterviewId").GetGuid());
        Assert.Equal("Weak A", gaps[2].GetProperty("label").GetString());
        Assert.Equal("Weak B", gaps[3].GetProperty("label").GetString());
        Assert.Equal(olderGaps, gaps[3].GetProperty("latestInterviewId").GetGuid());
        Assert.Single(
            body.GetProperty("recentReports").EnumerateArray(),
            item => item.GetProperty("mode").GetString() == InterviewModes.Learning
                && !item.GetProperty("comparable").GetBoolean());
    }

    [Fact]
    public async Task Skills_catalogue_lists_current_version_mappings_and_starts_not_yet_assessed()
    {
        var profile = await ProfileAsync(Dotnet);
        var interviewId = await SeedInterviewAsync(endedAt: Base);
        await SeedTurnAsync(interviewId);
        await SeedReportAsync(interviewId, 1, ReportStatuses.Completed, 7m);
        var expectedCount = await MappedSkillCountAsync(profile.VersionId);

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetSkillsAsync(client, Dotnet);

        Assert.Equal(Dotnet, body.GetProperty("careerProfileKey").GetString());
        Assert.Equal(".NET Backend Engineer", body.GetProperty("displayName").GetString());
        Assert.Equal(3, body.GetProperty("profileVersionNumber").GetInt32());
        Assert.Equal("2", body.GetProperty("rubricVersion").GetString());
        var skills = body.GetProperty("skills").EnumerateArray().ToList();
        Assert.Equal(expectedCount, skills.Count);
        var expectedOrder = skills
            .Select(skill => (
                DisplayName: skill.GetProperty("displayName").GetString()!,
                SkillKey: skill.GetProperty("skillKey").GetString()!))
            .OrderBy(skill => skill.DisplayName, StringComparer.Ordinal)
            .ThenBy(skill => skill.SkillKey, StringComparer.Ordinal)
            .Select(skill => skill.SkillKey)
            .ToList();
        Assert.Equal(
            expectedOrder,
            skills.Select(skill => skill.GetProperty("skillKey").GetString()!));
        var asyncSkill = skills.Single(skill => skill.GetProperty("skillKey").GetString() == "async-await");
        Assert.Equal("Languages and runtime", asyncSkill.GetProperty("category").GetString());
        var competency = asyncSkill.GetProperty("competencies").EnumerateArray().Single();
        Assert.Equal("dotnet.async-concurrency", competency.GetProperty("key").GetString());
        Assert.Equal("Async and concurrency", competency.GetProperty("displayName").GetString());
        Assert.All(skills, skill =>
        {
            Assert.Equal(JsonValueKind.Null, skill.GetProperty("proficiency").ValueKind);
            Assert.Equal(JsonValueKind.Null, skill.GetProperty("source").ValueKind);
            Assert.Equal(JsonValueKind.Null, skill.GetProperty("confidence").ValueKind);
            Assert.Equal(0, skill.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(0, skill.GetProperty("qualifyingCount").GetInt32());
            Assert.Equal(JsonValueKind.Null, skill.GetProperty("lastAssessedAt").ValueKind);
            Assert.Equal(JsonValueKind.Null, skill.GetProperty("manualExplanation").ValueKind);
            Assert.Equal(0, skill.GetProperty("history").GetArrayLength());
        });
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.SkillAssessments.AnyAsync(
            row => row.CareerProfileId == profile.ProfileId,
            Ct));
    }

    [Fact]
    public async Task Skills_require_three_qualifying_assessments_from_two_interviews_and_use_median()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        var firstInterview = await SeedInterviewAsync(endedAt: Base.AddDays(1));
        var firstTurn1 = await SeedTurnAsync(firstInterview, 1);
        var firstTurn2 = await SeedTurnAsync(firstInterview, 2);
        var secondInterview = await SeedInterviewAsync(endedAt: Base.AddDays(2));
        var secondTurn1 = await SeedTurnAsync(secondInterview, 1);
        var secondTurn2 = await SeedTurnAsync(secondInterview, 2);
        var learningInterview = await SeedInterviewAsync(
            mode: InterviewModes.Learning,
            endedAt: Base.AddDays(3));
        var learningTurn = await SeedTurnAsync(learningInterview, 1);
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var firstId = await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            firstInterview,
            firstTurn1,
            "beginner",
            "high",
            "First evidence.",
            Base.AddMinutes(1));
        var secondId = await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            secondInterview,
            secondTurn1,
            "intermediate",
            "high",
            "Second evidence.",
            Base.AddMinutes(2));
        var twoRows = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal(JsonValueKind.Null, twoRows.GetProperty("proficiency").ValueKind);
        Assert.Equal(2, twoRows.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(2, twoRows.GetProperty("qualifyingCount").GetInt32());
        Assert.Equal(2, twoRows.GetProperty("history").GetArrayLength());

        var thirdId = await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            firstInterview,
            firstTurn2,
            "expert",
            "high",
            "Third evidence.",
            Base.AddMinutes(3));
        var threeRows = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal("intermediate", threeRows.GetProperty("proficiency").GetString());
        Assert.Equal("ai", threeRows.GetProperty("source").GetString());
        Assert.Equal("high", threeRows.GetProperty("confidence").GetString());
        Assert.Equal(3, threeRows.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(3, threeRows.GetProperty("qualifyingCount").GetInt32());
        Assert.Equal(
            [thirdId, secondId, firstId],
            threeRows.GetProperty("history").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()));

        var lowId = await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            secondInterview,
            secondTurn2,
            "expert",
            "low",
            "Low confidence evidence.",
            Base.AddMinutes(4));
        var learningId = await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            learningInterview,
            learningTurn,
            "expert",
            "medium",
            "Learning evidence.",
            Base.AddMinutes(5));
        var withNonQualifying = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal("intermediate", withNonQualifying.GetProperty("proficiency").GetString());
        Assert.Equal("high", withNonQualifying.GetProperty("confidence").GetString());
        Assert.Equal(5, withNonQualifying.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(3, withNonQualifying.GetProperty("qualifyingCount").GetInt32());
        Assert.Equal(learningId, withNonQualifying.GetProperty("history")[0].GetProperty("id").GetGuid());
        Assert.Equal(lowId, withNonQualifying.GetProperty("history")[1].GetProperty("id").GetGuid());

        var mediumId = await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            secondInterview,
            await SeedTurnAsync(secondInterview, 3),
            "intermediate",
            "medium",
            "Medium confidence evidence.",
            Base.AddMinutes(6));
        var withMedium = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal("intermediate", withMedium.GetProperty("proficiency").GetString());
        Assert.Equal("medium", withMedium.GetProperty("confidence").GetString());
        Assert.Equal(6, withMedium.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(4, withMedium.GetProperty("qualifyingCount").GetInt32());
        Assert.Equal(mediumId, withMedium.GetProperty("history")[0].GetProperty("id").GetGuid());
        Assert.Equal(
            Base.AddMinutes(6),
            withMedium.GetProperty("lastAssessedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Skills_with_three_qualifying_rows_from_one_interview_stay_not_yet_assessed()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        var interview = await SeedInterviewAsync(endedAt: Base);
        for (var index = 1; index <= 3; index++)
        {
            await SeedAiAssessmentAsync(
                profile.ProfileId,
                skill.Id,
                interview,
                await SeedTurnAsync(interview, index),
                "advanced",
                "high",
                "Evidence.",
                Base.AddMinutes(index));
        }

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal(JsonValueKind.Null, body.GetProperty("proficiency").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("source").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("confidence").ValueKind);
        Assert.Equal(3, body.GetProperty("qualifyingCount").GetInt32());
    }

    [Fact]
    public async Task Skills_manual_level_overrides_ai_and_keeps_ai_history_and_counts()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        var firstInterview = await SeedInterviewAsync(endedAt: Base.AddDays(1));
        var secondInterview = await SeedInterviewAsync(endedAt: Base.AddDays(2));
        await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            firstInterview,
            await SeedTurnAsync(firstInterview, 1),
            "beginner",
            "high",
            "First evidence.",
            Base.AddMinutes(1));
        await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            firstInterview,
            await SeedTurnAsync(firstInterview, 2),
            "intermediate",
            "medium",
            "Second evidence.",
            Base.AddMinutes(2));
        await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            secondInterview,
            await SeedTurnAsync(secondInterview, 1),
            "expert",
            "high",
            "Third evidence.",
            Base.AddMinutes(3));

        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var firstPut = await PutManualAsync(client, token, skill.Id, Dotnet, "advanced", "First override.");
        Assert.Equal(HttpStatusCode.OK, firstPut.StatusCode);
        var first = await ApiClient.ReadJson(firstPut);
        Assert.Equal("advanced", first.GetProperty("proficiency").GetString());
        Assert.Equal("manual", first.GetProperty("source").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("confidence").ValueKind);
        Assert.Equal("First override.", first.GetProperty("manualExplanation").GetString());
        Assert.Equal(3, first.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(3, first.GetProperty("qualifyingCount").GetInt32());
        var firstHistory = first.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(4, firstHistory.Count);
        Assert.Equal("manual", firstHistory[0].GetProperty("source").GetString());
        Assert.Equal("advanced", firstHistory[0].GetProperty("proficiency").GetString());
        Assert.Equal("First override.", firstHistory[0].GetProperty("explanation").GetString());
        Assert.Equal(JsonValueKind.Null, firstHistory[0].GetProperty("evidence").ValueKind);
        Assert.All(firstHistory.Skip(1), row => Assert.Equal("ai", row.GetProperty("source").GetString()));

        var secondPut = await PutManualAsync(client, token, skill.Id, Dotnet, "expert", "Second override.");
        Assert.Equal(HttpStatusCode.OK, secondPut.StatusCode);
        var second = await ApiClient.ReadJson(secondPut);
        Assert.Equal("expert", second.GetProperty("proficiency").GetString());
        Assert.Equal("Second override.", second.GetProperty("manualExplanation").GetString());
        var secondHistory = second.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(5, secondHistory.Count);
        Assert.Equal("Second override.", secondHistory[0].GetProperty("explanation").GetString());
        Assert.Equal("First override.", secondHistory[1].GetProperty("explanation").GetString());
        Assert.Equal(3, second.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(3, second.GetProperty("qualifyingCount").GetInt32());

        var fromCatalogue = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal("expert", fromCatalogue.GetProperty("proficiency").GetString());
        Assert.Equal("manual", fromCatalogue.GetProperty("source").GetString());
        Assert.Equal("Second override.", fromCatalogue.GetProperty("manualExplanation").GetString());
        Assert.Equal(3, fromCatalogue.GetProperty("evidenceCount").GetInt32());
    }

    [Fact]
    public async Task Skills_history_is_capped_at_twenty_newest_rows()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        await using (var db = Factory.CreateDbContext())
        {
            for (var index = 0; index < 25; index++)
            {
                var at = Base.AddMinutes(index);
                db.SkillAssessments.Add(new SkillAssessment
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profile.ProfileId,
                    SkillId = skill.Id,
                    Source = "manual",
                    Proficiency = "intermediate",
                    Explanation = $"Override {index}.",
                    AssessedAt = at,
                    CreatedAt = at,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal("Override 24.", body.GetProperty("manualExplanation").GetString());
        var history = body.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(20, history.Count);
        Assert.Equal("Override 24.", history[0].GetProperty("explanation").GetString());
        Assert.Equal("Override 5.", history[^1].GetProperty("explanation").GetString());
        Assert.Equal(
            Enumerable.Range(5, 20).Reverse().Select(index => Base.AddMinutes(index)),
            history.Select(row => row.GetProperty("assessedAt").GetDateTimeOffset()));
    }

    [Fact]
    public async Task Skills_shared_skill_assessments_do_not_leak_between_profiles()
    {
        var dotnetProfile = await ProfileAsync(Dotnet);
        var aiProfile = await ProfileAsync(Ai);
        var dotnetSkill = await SkillAsync(Dotnet, "unit-testing");
        var aiSkill = await SkillAsync(Ai, "unit-testing");
        Assert.Equal(dotnetSkill.Id, aiSkill.Id);
        var dotnetInterview = await SeedInterviewAsync(endedAt: Base);
        await SeedAiAssessmentAsync(
            dotnetProfile.ProfileId,
            dotnetSkill.Id,
            dotnetInterview,
            await SeedTurnAsync(dotnetInterview, 1),
            "advanced",
            "high",
            "Dotnet evidence.",
            Base.AddMinutes(1));
        await SeedManualAssessmentAsync(
            dotnetProfile.ProfileId,
            dotnetSkill.Id,
            "expert",
            "Dotnet manual.",
            Base.AddMinutes(2));
        var recommendationId = await SeedRecommendationAsync(
            dotnetProfile,
            "dotnet.automated-testing",
            dotnetSkill.Id,
            "Practice integration tests");

        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var dotnetBody = await GetSkillAsync(client, Dotnet, "unit-testing");
        Assert.Equal("expert", dotnetBody.GetProperty("proficiency").GetString());
        Assert.Equal("Dotnet manual.", dotnetBody.GetProperty("manualExplanation").GetString());
        Assert.Equal(1, dotnetBody.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(2, dotnetBody.GetProperty("history").GetArrayLength());

        var aiBody = await GetSkillAsync(client, Ai, "unit-testing");
        Assert.Equal(JsonValueKind.Null, aiBody.GetProperty("proficiency").ValueKind);
        Assert.Equal(JsonValueKind.Null, aiBody.GetProperty("source").ValueKind);
        Assert.Equal(JsonValueKind.Null, aiBody.GetProperty("manualExplanation").ValueKind);
        Assert.Equal(0, aiBody.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(0, aiBody.GetProperty("qualifyingCount").GetInt32());
        Assert.Equal(0, aiBody.GetProperty("history").GetArrayLength());

        Assert.Equal(1, (await GetRecommendationsAsync(client, Dotnet)).GetArrayLength());
        Assert.Equal(0, (await GetRecommendationsAsync(client, Ai)).GetArrayLength());
        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-recommendations/{recommendationId}/complete?careerProfileKey={Ai}",
                token,
                null),
            HttpStatusCode.NotFound,
            "LEARNING_RECOMMENDATION_NOT_FOUND",
            "Learning recommendation not found.");
        Assert.True((await GetRecommendationsAsync(client, Dotnet)).GetArrayLength() == 1);

        var complete = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{recommendationId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        Assert.Equal("completed", (await ApiClient.ReadJson(complete)).GetProperty("status").GetString());
        Assert.NotEqual(dotnetProfile.ProfileId, aiProfile.ProfileId);
    }

    [Fact]
    public async Task Skills_profile_version_publish_hides_removed_skills_but_keeps_stored_rows()
    {
        var profile = await ProfileAsync(Dotnet);
        var removedSkill = await SkillAsync(Dotnet, "async-await");
        var keptSkill = await SkillAsync(Dotnet, "linq");
        await SeedManualAssessmentAsync(
            profile.ProfileId,
            removedSkill.Id,
            "advanced",
            "Stored override.",
            Base.AddMinutes(1));
        var recommendationId = await SeedRecommendationAsync(
            profile,
            removedSkill.CompetencyKey,
            removedSkill.Id,
            "Keep practicing async");
        var originalVersion = profile.VersionNumber;
        var sourceVersionId = profile.VersionId;
        var nextVersionId = Guid.NewGuid();
        var nextVersionNumber = originalVersion + 1;
        var insertedVersionIds = new List<Guid>();

        try
        {
            await using (var db = Factory.CreateDbContext())
            {
                var source = await db.CareerProfileVersions.AsNoTracking()
                    .SingleAsync(version => version.Id == sourceVersionId, Ct);
                await InsertVersionCopyAsync(db, source, nextVersionNumber, nextVersionId, removedSkill.Id, includeRemoved: false);
                insertedVersionIds.Add(nextVersionId);
                var profileRow = await db.CareerProfiles.SingleAsync(row => row.Id == profile.ProfileId, Ct);
                profileRow.CurrentVersionNumber = nextVersionNumber;
                await db.SaveChangesAsync(Ct);
            }

            using var host = Factory.WithConfig();
            var (client, _) = await ApiClient.SignedInAsync(host);
            var afterRemoval = await GetSkillsAsync(client, Dotnet);
            Assert.Equal(nextVersionNumber, afterRemoval.GetProperty("profileVersionNumber").GetInt32());
            var hidden = afterRemoval.GetProperty("skills").EnumerateArray().ToList();
            Assert.DoesNotContain(hidden, skill => skill.GetProperty("skillKey").GetString() == "async-await");
            var kept = hidden.Single(skill => skill.GetProperty("skillKey").GetString() == "linq");
            Assert.Equal(keptSkill.Id, kept.GetProperty("id").GetGuid());
            Assert.DoesNotContain(hidden, skill => skill.GetProperty("id").GetGuid() == removedSkill.Id);

            var recommendation = (await GetRecommendationsAsync(client, Dotnet)).EnumerateArray().Single();
            Assert.Equal(recommendationId, recommendation.GetProperty("id").GetGuid());
            Assert.Equal(removedSkill.Id, recommendation.GetProperty("skillId").GetGuid());
            Assert.Equal("async-await", recommendation.GetProperty("skillKey").GetString());
            Assert.Equal("async/await and Task", recommendation.GetProperty("skillDisplayName").GetString());

            await using (var db = Factory.CreateDbContext())
            {
                var stored = await db.SkillAssessments.AsNoTracking()
                    .SingleAsync(row => row.CareerProfileId == profile.ProfileId && row.SkillId == removedSkill.Id, Ct);
                Assert.Equal("Stored override.", stored.Explanation);
                var storedRecommendation = await db.LearningRecommendations.AsNoTracking()
                    .SingleAsync(row => row.Id == recommendationId, Ct);
                Assert.Equal(profile.ProfileId, storedRecommendation.CareerProfileId);
                Assert.Equal(removedSkill.Id, storedRecommendation.SkillId);
            }

            var restoredVersionId = Guid.NewGuid();
            await using (var db = Factory.CreateDbContext())
            {
                var source = await db.CareerProfileVersions.AsNoTracking()
                    .SingleAsync(version => version.Id == sourceVersionId, Ct);
                await InsertVersionCopyAsync(
                    db,
                    source,
                    nextVersionNumber + 1,
                    restoredVersionId,
                    removedSkill.Id,
                    includeRemoved: true);
                insertedVersionIds.Add(restoredVersionId);
                var profileRow = await db.CareerProfiles.SingleAsync(row => row.Id == profile.ProfileId, Ct);
                profileRow.CurrentVersionNumber = nextVersionNumber + 1;
                await db.SaveChangesAsync(Ct);
            }

            var afterRestore = await GetSkillAsync(client, Dotnet, "async-await");
            Assert.Equal(removedSkill.Id, afterRestore.GetProperty("id").GetGuid());
            Assert.Equal("advanced", afterRestore.GetProperty("proficiency").GetString());
            Assert.Equal("manual", afterRestore.GetProperty("source").GetString());
            Assert.Equal("Stored override.", afterRestore.GetProperty("manualExplanation").GetString());
            Assert.Equal(1, afterRestore.GetProperty("history").GetArrayLength());
        }
        finally
        {
            await using var db = Factory.CreateDbContext();
            var profileRow = await db.CareerProfiles.SingleAsync(row => row.Id == profile.ProfileId, Ct);
            profileRow.CurrentVersionNumber = originalVersion;
            await db.SaveChangesAsync(Ct);
            foreach (var versionId in insertedVersionIds)
            {
                var competencyIds = await db.ProfileCompetencies.AsNoTracking()
                    .Where(row => row.CareerProfileVersionId == versionId)
                    .Select(row => row.Id)
                    .ToListAsync(Ct);
                await db.ProfileCompetencySkills
                    .Where(row => competencyIds.Contains(row.ProfileCompetencyId))
                    .ExecuteDeleteAsync(Ct);
                await db.ProfileCompetencies
                    .Where(row => row.CareerProfileVersionId == versionId)
                    .ExecuteDeleteAsync(Ct);
                await db.CareerProfileVersions
                    .Where(row => row.Id == versionId)
                    .ExecuteDeleteAsync(Ct);
            }
        }
    }

    [Fact]
    public async Task Recommendations_list_is_ordered_active_only_and_complete_is_idempotent()
    {
        var profile = await ProfileAsync(Dotnet);
        var aiProfile = await ProfileAsync(Ai);
        var skill = await SkillAsync(Dotnet, "async-await");
        var later = Base.AddHours(2);
        var firstId = await SeedRecommendationAsync(
            profile,
            "dotnet.async-concurrency",
            skill.Id,
            "First active",
            recurrenceCount: 1,
            createdAt: Base,
            updatedAt: Base);
        var secondId = await SeedRecommendationAsync(
            profile,
            "dotnet.async-concurrency",
            null,
            "Second active",
            recurrenceCount: 3,
            createdAt: Base,
            updatedAt: Base.AddHours(1));
        var thirdId = await SeedRecommendationAsync(
            profile,
            "missing.competency",
            null,
            "Third active",
            recurrenceCount: 3,
            createdAt: Base,
            updatedAt: later);
        var completedId = await SeedRecommendationAsync(
            profile,
            "dotnet.async-concurrency",
            null,
            "Completed",
            recurrenceCount: 5,
            status: "completed",
            completedAt: Base.AddHours(3));
        await SeedRecommendationAsync(
            aiProfile,
            "ai.llm-mechanics",
            null,
            "Other profile");

        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var list = await GetRecommendationsAsync(client, Dotnet);
        Assert.Equal(JsonValueKind.Array, list.ValueKind);
        Assert.Equal(
            [thirdId, secondId, firstId],
            list.EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
        var third = list[2];
        Assert.False(third.TryGetProperty("dedupeKey", out _));
        Assert.False(third.TryGetProperty("careerProfileId", out _));
        Assert.Equal(Dotnet, third.GetProperty("careerProfileKey").GetString());
        Assert.Equal("dotnet.async-concurrency", third.GetProperty("competencyKey").GetString());
        Assert.Equal("Async and concurrency", third.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(skill.Id, third.GetProperty("skillId").GetGuid());
        Assert.Equal("async-await", third.GetProperty("skillKey").GetString());
        Assert.Equal("async/await and Task", third.GetProperty("skillDisplayName").GetString());
        Assert.Equal("First active", third.GetProperty("title").GetString());
        Assert.Equal("Activity", third.GetProperty("activity").GetString());
        Assert.Equal("Rationale", third.GetProperty("rationale").GetString());
        Assert.Equal(1, third.GetProperty("recurrenceCount").GetInt32());
        Assert.Equal("active", third.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, third.GetProperty("sourceInterviewId").ValueKind);
        Assert.Equal(JsonValueKind.Null, third.GetProperty("completedAt").ValueKind);
        var fallback = list[0];
        Assert.Equal("missing.competency", fallback.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, fallback.GetProperty("skillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, fallback.GetProperty("skillKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, fallback.GetProperty("skillDisplayName").ValueKind);

        var complete = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{firstId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var completed = await ApiClient.ReadJson(complete);
        Assert.Equal("completed", completed.GetProperty("status").GetString());
        var completedAt = completed.GetProperty("completedAt").GetDateTimeOffset();
        var updatedAt = completed.GetProperty("updatedAt").GetDateTimeOffset();
        Assert.Equal(completedAt, updatedAt);
        Assert.Equal(
            [thirdId, secondId],
            (await GetRecommendationsAsync(client, Dotnet)).EnumerateArray()
                .Select(item => item.GetProperty("id").GetGuid()));

        var completeAgain = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{firstId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, completeAgain.StatusCode);
        var completedAgain = await ApiClient.ReadJson(completeAgain);
        Assert.Equal(completedAt, completedAgain.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(updatedAt, completedAgain.GetProperty("updatedAt").GetDateTimeOffset());

        var completeAlreadyCompleted = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{completedId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, completeAlreadyCompleted.StatusCode);
        Assert.Equal(
            Base.AddHours(3),
            (await ApiClient.ReadJson(completeAlreadyCompleted)).GetProperty("completedAt").GetDateTimeOffset());

        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-recommendations/{Guid.NewGuid()}/complete?careerProfileKey={Dotnet}",
                token,
                null),
            HttpStatusCode.NotFound,
            "LEARNING_RECOMMENDATION_NOT_FOUND",
            "Learning recommendation not found.");
        var aiRecommendation = (await GetRecommendationsAsync(client, Ai)).EnumerateArray().Single();
        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-recommendations/{aiRecommendation.GetProperty("id").GetGuid()}/complete?careerProfileKey={Dotnet}",
                token,
                null),
            HttpStatusCode.NotFound,
            "LEARNING_RECOMMENDATION_NOT_FOUND",
            "Learning recommendation not found.");
    }

    [Fact]
    public async Task Concurrent_complete_calls_keep_the_first_completion_timestamps()
    {
        var profile = await ProfileAsync(Dotnet);
        var recommendationId = await SeedRecommendationAsync(
            profile,
            "dotnet.async-concurrency",
            null,
            "Concurrent complete");
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var locked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var lockTask = Task.Run(async () =>
        {
            await using var db = Factory.CreateDbContext();
            await using var transaction = await db.Database.BeginTransactionAsync(Ct);
            await db.LearningRecommendations
                .FromSqlInterpolated(
                    $"SELECT * FROM learning_recommendations WHERE id = {recommendationId} FOR UPDATE")
                .ToListAsync(Ct);
            locked.TrySetResult(true);
            await release.Task;
            await transaction.RollbackAsync(Ct);
        }, Ct);
        await locked.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        var first = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{recommendationId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        var second = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{recommendationId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        await Task.Delay(200, Ct);
        release.TrySetResult(true);
        await lockTask;
        var responses = await Task.WhenAll(first, second);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var bodies = await Task.WhenAll(responses.Select(ApiClient.ReadJson));
        var completedAt = bodies[0].GetProperty("completedAt").GetDateTimeOffset();
        Assert.Equal(completedAt, bodies[1].GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(bodies[0].GetProperty("updatedAt").GetDateTimeOffset(), completedAt);
        Assert.Equal(completedAt, bodies[1].GetProperty("updatedAt").GetDateTimeOffset());
        var stored = await GetRecommendationsAsync(client, Dotnet);
        Assert.Equal(0, stored.GetArrayLength());
        await using var check = Factory.CreateDbContext();
        var row = await check.LearningRecommendations.AsNoTracking()
            .SingleAsync(item => item.Id == recommendationId, Ct);
        Assert.Equal("completed", row.Status);
        Assert.Equal(completedAt, row.CompletedAt);
        Assert.Equal(completedAt, row.UpdatedAt);
    }

    [Fact]
    public async Task Recommendations_generate_from_completed_report_reactivate_and_ignore_returning_interview()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var firstInterviewId = await CreateInterviewAsync(client, token);
        var (competencyKey, skillKey) = await PlannedCompetencyAndSkillAsync(firstInterviewId);
        var title = $"Practice async flows {Guid.NewGuid():N}";
        ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => ReportWithRecommendation(
            competencyKey,
            skillKey,
            title,
            "First activity",
            "First rationale");
        await SeedTurnAsync(firstInterviewId, 1);

        var firstComplete = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{firstInterviewId}/complete",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, firstComplete.StatusCode);
        Assert.Equal("completed", (await ApiClient.ReadJson(firstComplete)).GetProperty("reportStatus").GetString());

        var afterFirst = await GetRecommendationsAsync(client, Dotnet);
        var recommendation = afterFirst.EnumerateArray().Single();
        var recommendationId = recommendation.GetProperty("id").GetGuid();
        Assert.Equal(title, recommendation.GetProperty("title").GetString());
        Assert.Equal("First activity", recommendation.GetProperty("activity").GetString());
        Assert.Equal("First rationale", recommendation.GetProperty("rationale").GetString());
        Assert.Equal(1, recommendation.GetProperty("recurrenceCount").GetInt32());
        Assert.Equal("active", recommendation.GetProperty("status").GetString());
        Assert.Equal(firstInterviewId, recommendation.GetProperty("sourceInterviewId").GetGuid());
        Assert.Equal(skillKey, recommendation.GetProperty("skillKey").GetString());

        var completeRecommendation = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-recommendations/{recommendationId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, completeRecommendation.StatusCode);
        Assert.Equal(0, (await GetRecommendationsAsync(client, Dotnet)).GetArrayLength());

        var secondInterviewId = await CreateInterviewAsync(client, token);
        ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => ReportWithRecommendation(
            competencyKey,
            skillKey,
            title,
            "Second activity",
            "Second rationale");
        await SeedTurnAsync(secondInterviewId, 1);
        var secondComplete = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{secondInterviewId}/complete",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, secondComplete.StatusCode);
        Assert.Equal("completed", (await ApiClient.ReadJson(secondComplete)).GetProperty("reportStatus").GetString());

        var afterSecond = await GetRecommendationsAsync(client, Dotnet);
        var reactivated = afterSecond.EnumerateArray().Single();
        Assert.Equal(recommendationId, reactivated.GetProperty("id").GetGuid());
        Assert.Equal(2, reactivated.GetProperty("recurrenceCount").GetInt32());
        Assert.Equal("active", reactivated.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, reactivated.GetProperty("completedAt").ValueKind);
        Assert.Equal("Second activity", reactivated.GetProperty("activity").GetString());
        Assert.Equal("Second rationale", reactivated.GetProperty("rationale").GetString());
        Assert.Equal(firstInterviewId, reactivated.GetProperty("sourceInterviewId").GetGuid());
        var updatedAt = reactivated.GetProperty("updatedAt").GetDateTimeOffset();

        await using (var db = Factory.CreateDbContext())
        {
            var interview = await db.Interviews.SingleAsync(row => row.Id == firstInterviewId, Ct);
            var writer = new LearningRecommendationWriter(db);
            await using var transaction = await db.Database.BeginTransactionAsync(Ct);
            await writer.RecordAsync(
                interview,
                [new ReportRecommendationView(competencyKey, skillKey, title, "Return activity", "Return rationale")],
                Base.AddHours(5),
                Ct);
            await transaction.CommitAsync(Ct);
        }

        var afterReturn = (await GetRecommendationsAsync(client, Dotnet)).EnumerateArray().Single();
        Assert.Equal(2, afterReturn.GetProperty("recurrenceCount").GetInt32());
        Assert.Equal("Second activity", afterReturn.GetProperty("activity").GetString());
        Assert.Equal("Second rationale", afterReturn.GetProperty("rationale").GetString());
        Assert.Equal(updatedAt, afterReturn.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(firstInterviewId, afterReturn.GetProperty("sourceInterviewId").GetGuid());
    }

    [Fact]
    public async Task Reevaluation_replaces_turn_skill_evidence_in_progress_history()
    {
        var ai = new FakeAiProvider();
        var interviewId = await SeedInterviewAsync(endedAt: Base);
        var turnId = await SeedTurnAsync(interviewId, 1);
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvaluationWithAssessment(
            "basic",
            "medium",
            "First evidence.");
        var first = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{interviewId}/turns/{turnId}/evaluate",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvaluationWithAssessment(
            "advanced",
            "high",
            "Second evidence.");
        var second = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{interviewId}/turns/{turnId}/evaluate",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var body = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal(1, body.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(1, body.GetProperty("qualifyingCount").GetInt32());
        var history = body.GetProperty("history").EnumerateArray().Single();
        Assert.Equal("advanced", history.GetProperty("proficiency").GetString());
        Assert.Equal("high", history.GetProperty("confidence").GetString());
        Assert.Equal("Second evidence.", history.GetProperty("evidence").GetString());
        Assert.Equal(interviewId, history.GetProperty("interviewId").GetGuid());
        Assert.Equal(turnId, history.GetProperty("turnId").GetGuid());
        Assert.Equal("dotnet.async-concurrency", history.GetProperty("competencyKey").GetString());
    }

    [Fact]
    public async Task Progress_responses_do_not_leak_prompts_rubrics_model_output_or_directives()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        var interviewId = await SeedInterviewAsync(endedAt: Base);
        await SeedTurnAsync(interviewId);
        await SeedReportAsync(
            interviewId,
            1,
            ReportStatuses.Completed,
            8m,
            dimensions: [Dimension("technical_accuracy", 8, true, "Technical Accuracy")],
            weaknesses: ["Visible weakness"],
            extra: new Dictionary<string, object?>
            {
                ["systemPrompt"] = "SECRET_PROMPT",
                ["rubric"] = "SECRET_RUBRIC",
                ["rawModelOutput"] = "SECRET_MODEL",
                ["directiveNote"] = "SECRET_DIRECTIVE",
            });
        await SeedManualAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            "advanced",
            "Visible explanation.",
            Base.AddMinutes(1));
        await SeedRecommendationAsync(
            profile,
            "dotnet.async-concurrency",
            skill.Id,
            "Visible title",
            activity: "Visible activity",
            rationale: "Visible rationale");

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var responses = new List<string>();
        foreach (var path in EndpointPaths(Dotnet))
        {
            var response = await client.GetAsync(path, Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            responses.Add(await response.Content.ReadAsStringAsync(Ct));
        }

        foreach (var text in responses)
        {
            Assert.DoesNotContain("SECRET_PROMPT", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_RUBRIC", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_MODEL", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_DIRECTIVE", text, StringComparison.Ordinal);
            Assert.DoesNotContain("dedupe", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("careerProfileId", text, StringComparison.Ordinal);
            Assert.DoesNotContain("systemPrompt", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("rawModelOutput", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("directiveNote", text, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("Visible weakness", responses[0], StringComparison.Ordinal);
        Assert.Contains("Visible explanation.", responses[1], StringComparison.Ordinal);
        Assert.Contains("Visible title", responses[2], StringComparison.Ordinal);
        Assert.Contains("Visible activity", responses[2], StringComparison.Ordinal);
        Assert.Contains("Visible rationale", responses[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_interview_cascades_ai_evidence_and_keeps_manual_rows_and_recommendations()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        var interviewId = await SeedInterviewAsync(endedAt: Base);
        var turnId = await SeedTurnAsync(interviewId, 1);
        await SeedAiAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            interviewId,
            turnId,
            "expert",
            "high",
            "AI evidence.",
            Base.AddMinutes(1));
        await SeedManualAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            "advanced",
            "Manual survives.",
            Base.AddMinutes(2));
        var recommendationId = await SeedRecommendationAsync(
            profile,
            "dotnet.async-concurrency",
            skill.Id,
            "Surviving recommendation",
            sourceInterviewId: interviewId,
            lastSourceInterviewId: interviewId);
        await using (var db = Factory.CreateDbContext())
        {
            db.LearningRecommendationSources.Add(new LearningRecommendationSource
            {
                RecommendationId = recommendationId,
                InterviewId = interviewId,
                CreatedAt = Base.AddMinutes(3),
            });
            await db.SaveChangesAsync(Ct);
            var interview = await db.Interviews.SingleAsync(row => row.Id == interviewId, Ct);
            db.Interviews.Remove(interview);
            await db.SaveChangesAsync(Ct);
        }

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var skillBody = await GetSkillAsync(client, Dotnet, "async-await");
        Assert.Equal("advanced", skillBody.GetProperty("proficiency").GetString());
        Assert.Equal("manual", skillBody.GetProperty("source").GetString());
        Assert.Equal(0, skillBody.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(0, skillBody.GetProperty("qualifyingCount").GetInt32());
        Assert.Equal("Manual survives.", skillBody.GetProperty("manualExplanation").GetString());
        Assert.Equal(1, skillBody.GetProperty("history").GetArrayLength());
        var recommendation = (await GetRecommendationsAsync(client, Dotnet)).EnumerateArray().Single();
        Assert.Equal(recommendationId, recommendation.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, recommendation.GetProperty("sourceInterviewId").ValueKind);
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.LearningRecommendationSources.AnyAsync(Ct));
        Assert.True(await check.LearningRecommendations.AnyAsync(row => row.Id == recommendationId, Ct));
    }

    [Fact]
    public async Task Delete_all_resets_progress_and_recommendations_and_keeps_profiles_and_skills()
    {
        var profile = await ProfileAsync(Dotnet);
        var skill = await SkillAsync(Dotnet, "async-await");
        await SeedManualAssessmentAsync(
            profile.ProfileId,
            skill.Id,
            "advanced",
            "Delete me.",
            Base.AddMinutes(1));
        await SeedRecommendationAsync(
            profile,
            "dotnet.async-concurrency",
            skill.Id,
            "Delete me too");
        var skillCount = 0;
        await using (var db = Factory.CreateDbContext())
        {
            skillCount = await db.SkillCatalog.CountAsync(Ct);
        }

        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var delete = await ApiClient.SendAsync(
            client,
            HttpMethod.Delete,
            "/api/v1/data",
            token,
            new { confirm = "DELETE" });

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        await using (var db = Factory.CreateDbContext())
        {
            Assert.False(await db.SkillAssessments.AnyAsync(Ct));
            Assert.False(await db.LearningRecommendations.AnyAsync(Ct));
            Assert.False(await db.LearningRecommendationSources.AnyAsync(Ct));
            Assert.Equal(skillCount, await db.SkillCatalog.CountAsync(Ct));
            Assert.True(await db.CareerProfiles.AnyAsync(Ct));
        }

        var blocked = await client.GetAsync(
            $"/api/v1/progress/skills?careerProfileKey={Uri.EscapeDataString(Dotnet)}",
            Ct);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var blockedBody = await ApiClient.ReadJson(blocked);
        Assert.Equal("ONBOARDING_REQUIRED", blockedBody.GetProperty("code").GetString());
        Assert.Equal("profile", blockedBody.GetProperty("currentStep").GetString());

        await using (var db = Factory.CreateDbContext())
        {
            var user = await db.Users.SingleAsync(row => row.Id == AppDbContext.LegacyOwnerId, Ct);
            user.OnboardingCompletedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(Ct);
        }

        var skills = await GetSkillsAsync(client, Dotnet);
        Assert.All(skills.GetProperty("skills").EnumerateArray(), item =>
        {
            Assert.Equal(JsonValueKind.Null, item.GetProperty("proficiency").ValueKind);
            Assert.Equal(0, item.GetProperty("history").GetArrayLength());
        });
        Assert.Equal(0, (await GetRecommendationsAsync(client, Dotnet)).GetArrayLength());
    }

    private static IEnumerable<string> EndpointPaths(string profileKey) =>
    [
        $"/api/v1/progress/overview?careerProfileKey={profileKey}",
        $"/api/v1/progress/skills?careerProfileKey={profileKey}",
        $"/api/v1/learning-recommendations?careerProfileKey={profileKey}",
    ];

    private static ReportDimensionView Dimension(
        string key,
        int score,
        bool assessed,
        string displayName) =>
        new(key, displayName, score, assessed, 8m, "Evidence from the report.");

    private async Task<ProfileRow> ProfileAsync(string key)
    {
        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.AsNoTracking()
            .SingleAsync(row => row.ProfileKey == key, Ct);
        var version = await db.CareerProfileVersions.AsNoTracking()
            .SingleAsync(
                row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber,
                Ct);
        return new ProfileRow(
            profile.Id,
            profile.ProfileKey,
            profile.DisplayName,
            version.VersionNumber,
            version.Id,
            version.RubricVersion);
    }

    private async Task<SkillRow> SkillAsync(string profileKey, string skillKey)
    {
        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.AsNoTracking()
            .SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var versionId = await db.CareerProfileVersions.AsNoTracking()
            .Where(row => row.CareerProfileId == profile.Id
                && row.VersionNumber == profile.CurrentVersionNumber)
            .Select(row => row.Id)
            .SingleAsync(Ct);
        var rows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profileCompetency.CareerProfileVersionId == versionId
                && skill.SkillKey == skillKey
            select new
            {
                SkillId = skill.Id,
                skill.SkillKey,
                skill.DisplayName,
                skill.Category,
                CompetencyKey = competency.CompetencyKey,
                CompetencyDisplayName = competency.DisplayName,
            }).ToListAsync(Ct);
        var first = rows.First();
        return new SkillRow(
            first.SkillId,
            first.SkillKey,
            first.DisplayName,
            first.Category,
            first.CompetencyKey,
            first.CompetencyDisplayName);
    }

    private async Task<int> MappedSkillCountAsync(Guid versionId)
    {
        await using var db = Factory.CreateDbContext();
        var ids = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == versionId
                && skill.Status == "active"
            select skill.Id).Distinct().ToListAsync(Ct);
        return ids.Count;
    }

    [Fact]
    public async Task An_evaluated_behavioral_turn_changes_no_mastery_plan_or_progress()
    {
        var interviewId = await SeedInterviewAsync();
        var turnId = await SeedTurnAsync(interviewId, competencyKey: "behavioral.conflict");
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("technical_accuracy", null, 9m, true, "Evidence.")],
            [],
            [],
            "Better.",
            null,
            [new SkillAssessmentModel("async-await", "expert", "high", "A claim.")]);
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        async Task<string> SnapshotAsync()
        {
            var plan = await client.GetAsync($"/api/v1/learning-plan?careerProfileKey={Dotnet}", Ct);
            Assert.Equal(HttpStatusCode.OK, plan.StatusCode);
            return (await GetOverviewAsync(client, Dotnet)).GetRawText()
                + (await GetSkillsAsync(client, Dotnet)).GetRawText()
                + await plan.Content.ReadAsStringAsync(Ct);
        }

        var before = await SnapshotAsync();
        var evaluated = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{interviewId}/turns/{turnId}/evaluate", token, null);
        var after = await SnapshotAsync();

        Assert.Equal(HttpStatusCode.OK, evaluated.StatusCode);
        Assert.Single(ai.Calls);
        Assert.Equal(before, after);
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.SkillAssessments.AnyAsync(row => row.TurnId == turnId, Ct));
    }

    private async Task<Guid> SeedInterviewAsync(
        string profileKey = Dotnet,
        string status = InterviewStatuses.Ended,
        string targetLevel = InterviewTargetLevels.Mid,
        string mode = InterviewModes.Interview,
        DateTimeOffset? endedAt = null,
        string? rubricVersion = null)
    {
        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var version = await db.CareerProfileVersions.SingleAsync(
            row => row.CareerProfileId == profile.Id
                && row.VersionNumber == profile.CurrentVersionNumber,
            Ct);
        var now = DateTimeOffset.UtcNow;
        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = status,
            EndedAt = status == InterviewStatuses.Ended ? endedAt ?? Base : endedAt,
            CareerProfileKey = profile.ProfileKey,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = version.Id,
            ProfileVersionNumber = version.VersionNumber,
            RubricVersion = rubricVersion ?? version.RubricVersion,
            Mode = mode,
            Channel = InterviewChannels.Text,
            TargetLevel = targetLevel,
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

    private async Task<Guid> SeedTurnAsync(
        Guid interviewId,
        int sequence = 1,
        string competencyKey = "dotnet.async-concurrency")
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = sequence,
            Question = "A question?",
            Answer = "An answer.",
            CompetencyKey = competencyKey,
            QuestionType = "concept",
            CreatedAt = now,
            AnsweredAt = now,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return turn.Id;
    }

    private async Task SeedReportAsync(
        Guid interviewId,
        int version,
        string status,
        decimal? overall,
        IReadOnlyList<ReportDimensionView>? dimensions = null,
        IReadOnlyList<string>? weaknesses = null,
        IReadOnlyDictionary<string, object?>? extra = null)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        string? report = null;
        if (status == ReportStatuses.Completed)
        {
            var payload = new Dictionary<string, object?>
            {
                ["overall"] = overall,
                ["assessedLevel"] = "mid",
                ["dimensions"] = dimensions ?? [],
                ["strengths"] = Array.Empty<string>(),
                ["weaknesses"] = weaknesses ?? [],
                ["improvedAnswers"] = Array.Empty<object>(),
                ["recommendedPractice"] = "Practice.",
                ["coverage"] = new
                {
                    coveredCompetencies = Array.Empty<string>(),
                    missedCompetencies = Array.Empty<string>(),
                },
            };
            if (extra is not null)
            {
                foreach (var pair in extra)
                {
                    payload[pair.Key] = pair.Value;
                }
            }

            report = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }

        db.InterviewReports.Add(new InterviewReport
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Version = version,
            Status = status,
            Report = report,
            CoveragePartial = false,
            AssessedLevel = status == ReportStatuses.Completed ? InterviewTargetLevels.Mid : null,
            ModelId = "test-economy",
            PromptVersion = "report-3",
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<Guid> SeedAiAssessmentAsync(
        Guid profileId,
        Guid skillId,
        Guid interviewId,
        Guid turnId,
        string proficiency,
        string confidence,
        string evidence,
        DateTimeOffset assessedAt)
    {
        await using var db = Factory.CreateDbContext();
        var row = new SkillAssessment
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            TurnId = turnId,
            CareerProfileId = profileId,
            SkillId = skillId,
            CompetencyKey = "dotnet.async-concurrency",
            Source = "ai",
            Proficiency = proficiency,
            Confidence = confidence,
            Evidence = evidence,
            Explanation = null,
            AssessedAt = assessedAt,
            CreatedAt = assessedAt,
        };
        db.SkillAssessments.Add(row);
        await db.SaveChangesAsync(Ct);
        return row.Id;
    }

    private async Task<Guid> SeedManualAssessmentAsync(
        Guid profileId,
        Guid skillId,
        string proficiency,
        string explanation,
        DateTimeOffset assessedAt)
    {
        await using var db = Factory.CreateDbContext();
        var row = new SkillAssessment
        {
            Id = Guid.NewGuid(),
            CareerProfileId = profileId,
            SkillId = skillId,
            Source = "manual",
            Proficiency = proficiency,
            Explanation = explanation,
            AssessedAt = assessedAt,
            CreatedAt = assessedAt,
        };
        db.SkillAssessments.Add(row);
        await db.SaveChangesAsync(Ct);
        return row.Id;
    }

    private async Task<Guid> SeedRecommendationAsync(
        ProfileRow profile,
        string competencyKey,
        Guid? skillId,
        string title,
        string activity = "Activity",
        string rationale = "Rationale",
        int recurrenceCount = 1,
        string status = "active",
        DateTimeOffset? createdAt = null,
        DateTimeOffset? updatedAt = null,
        DateTimeOffset? completedAt = null,
        Guid? sourceInterviewId = null,
        Guid? lastSourceInterviewId = null)
    {
        await using var db = Factory.CreateDbContext();
        var row = new LearningRecommendation
        {
            Id = Guid.NewGuid(),
            CareerProfileId = profile.ProfileId,
            CompetencyKey = competencyKey,
            SkillId = skillId,
            DedupeKey = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
            Title = title,
            Activity = activity,
            Rationale = rationale,
            RecurrenceCount = recurrenceCount,
            Status = status,
            SourceInterviewId = sourceInterviewId,
            LastSourceInterviewId = lastSourceInterviewId,
            CreatedAt = createdAt ?? Base,
            UpdatedAt = updatedAt ?? createdAt ?? Base,
            CompletedAt = completedAt,
        };
        db.LearningRecommendations.Add(row);
        await db.SaveChangesAsync(Ct);
        return row.Id;
    }

    private async Task<Guid> CreateInterviewAsync(HttpClient client, string token)
    {
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/interviews",
            token,
            new
            {
                careerProfileKey = Dotnet,
                targetLevel = InterviewTargetLevels.Mid,
                mode = InterviewModes.Interview,
                channel = InterviewChannels.Text,
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response))
            .GetProperty("interview").GetProperty("id").GetGuid();
    }

    private async Task<(string CompetencyKey, string SkillKey)> PlannedCompetencyAndSkillAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == interviewId, Ct);
        using var plan = JsonDocument.Parse(interview.Plan);
        var competencyKey = plan.RootElement.GetProperty("competencies")[0].GetProperty("key").GetString()!;
        var skillKey = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == interview.CareerProfileVersionId
                && profileCompetency.Competency.CompetencyKey == competencyKey
            orderby skill.SkillKey
            select skill.SkillKey).FirstAsync(Ct);
        return (competencyKey, skillKey);
    }

    private static ReportModel ReportWithRecommendation(
        string competencyKey,
        string? skillKey,
        string title,
        string activity,
        string rationale) =>
        new(
            7m,
            InterviewTargetLevels.Mid,
            [
                new ReportDimensionModel(
                    "technical_accuracy",
                    "Technical Accuracy",
                    8m,
                    true,
                    0.35m,
                    "Evidence from the transcript."),
            ],
            ["A strength."],
            ["A weakness."],
            "Practice more.",
            null,
            [new ReportRecommendationModel(competencyKey, skillKey, title, activity, rationale)]);

    private static EvaluationModel EvaluationWithAssessment(
        string proficiency,
        string confidence,
        string evidence) =>
        new(
            [new EvaluationDimensionModel("technical_accuracy", "Technical Accuracy", 8m, true, "Evidence.")],
            ["A strength."],
            ["A weakness."],
            "A better answer.",
            null,
            [new SkillAssessmentModel("async-await", proficiency, confidence, evidence)]);

    private async Task InsertVersionCopyAsync(
        AppDbContext db,
        CareerProfileVersion source,
        int versionNumber,
        Guid versionId,
        Guid removedSkillId,
        bool includeRemoved)
    {
        var now = DateTimeOffset.UtcNow;
        db.CareerProfileVersions.Add(new CareerProfileVersion
        {
            Id = versionId,
            CareerProfileId = source.CareerProfileId,
            VersionNumber = versionNumber,
            Status = "published",
            DisplayName = source.DisplayName,
            Description = source.Description,
            QuestionBlueprint = source.QuestionBlueprint,
            RubricDefinition = source.RubricDefinition,
            RubricVersion = source.RubricVersion,
            CodingCapabilities = source.CodingCapabilities,
            ChangeNotes = source.ChangeNotes,
            ContentHash = $"test-version-{versionNumber}-{Guid.NewGuid():N}",
            PublishedAt = now,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(Ct);

        var sourceCompetencies = await db.ProfileCompetencies.AsNoTracking()
            .Include(competency => competency.Skills)
            .Where(competency => competency.CareerProfileVersionId == source.Id)
            .OrderBy(competency => competency.SortOrder)
            .ToListAsync(Ct);
        var newCompetencies = new List<ProfileCompetency>();
        foreach (var sourceCompetency in sourceCompetencies)
        {
            var copy = new ProfileCompetency
            {
                Id = Guid.NewGuid(),
                CareerProfileVersionId = versionId,
                CompetencyId = sourceCompetency.CompetencyId,
                SortOrder = sourceCompetency.SortOrder,
                CoverageWeight = sourceCompetency.CoverageWeight,
                LevelExpectations = sourceCompetency.LevelExpectations,
                ScenarioSeeds = sourceCompetency.ScenarioSeeds,
            };
            db.ProfileCompetencies.Add(copy);
            newCompetencies.Add(copy);
        }

        await db.SaveChangesAsync(Ct);
        foreach (var (sourceCompetency, copy) in sourceCompetencies.Zip(newCompetencies))
        {
            foreach (var mapping in sourceCompetency.Skills)
            {
                if (!includeRemoved && mapping.SkillId == removedSkillId)
                {
                    continue;
                }

                db.ProfileCompetencySkills.Add(new ProfileCompetencySkill
                {
                    ProfileCompetencyId = copy.Id,
                    SkillId = mapping.SkillId,
                    RelevanceWeight = mapping.RelevanceWeight,
                });
            }
        }

        await db.SaveChangesAsync(Ct);
    }

    private async Task SetLifecycleAsync(string profileKey, string status)
    {
        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
        profile.LifecycleStatus = status;
        await db.SaveChangesAsync(Ct);
    }

    private async Task AssertSingleManualRowAsync(
        Guid profileId,
        Guid skillId,
        string proficiency,
        string explanation)
    {
        await using var db = Factory.CreateDbContext();
        var row = await db.SkillAssessments.AsNoTracking()
            .SingleAsync(item => item.CareerProfileId == profileId && item.SkillId == skillId, Ct);
        Assert.Equal("manual", row.Source);
        Assert.Equal(proficiency, row.Proficiency);
        Assert.Equal(explanation, row.Explanation);
        Assert.Null(row.InterviewId);
        Assert.Null(row.TurnId);
        Assert.Null(row.CompetencyKey);
        Assert.Null(row.Confidence);
        Assert.Null(row.Evidence);
        Assert.Equal(row.CreatedAt, row.AssessedAt);
    }

    private static async Task<HttpResponseMessage> PutManualAsync(
        HttpClient client,
        string token,
        Guid skillId,
        string careerProfileKey,
        string proficiency,
        string explanation) =>
        await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/progress/skills/{skillId}/manual-level",
            token,
            new { careerProfileKey, proficiency, explanation });

    private static async Task<JsonElement> GetOverviewAsync(HttpClient client, string profileKey)
    {
        var response = await client.GetAsync(
            $"/api/v1/progress/overview?careerProfileKey={Uri.EscapeDataString(profileKey)}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> GetSkillsAsync(HttpClient client, string profileKey)
    {
        var response = await client.GetAsync(
            $"/api/v1/progress/skills?careerProfileKey={Uri.EscapeDataString(profileKey)}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> GetSkillAsync(
        HttpClient client,
        string profileKey,
        string skillKey)
    {
        var body = await GetSkillsAsync(client, profileKey);
        return body.GetProperty("skills").EnumerateArray()
            .Single(skill => skill.GetProperty("skillKey").GetString() == skillKey)
            .Clone();
    }

    private static async Task<JsonElement> GetRecommendationsAsync(HttpClient client, string profileKey)
    {
        var response = await client.GetAsync(
            $"/api/v1/learning-recommendations?careerProfileKey={Uri.EscapeDataString(profileKey)}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertValidationAsync(
        HttpResponseMessage response,
        string field,
        string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(
            message,
            body.GetProperty("errors").GetProperty(field).EnumerateArray().First().GetString());
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string detail)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(detail, body.GetProperty("detail").GetString());
    }

    private sealed record ProfileRow(
        Guid ProfileId,
        string ProfileKey,
        string DisplayName,
        int VersionNumber,
        Guid VersionId,
        string RubricVersion);

    private sealed record SkillRow(
        Guid Id,
        string SkillKey,
        string DisplayName,
        string Category,
        string CompetencyKey,
        string CompetencyDisplayName);
}
