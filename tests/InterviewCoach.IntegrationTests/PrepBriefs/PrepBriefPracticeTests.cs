using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.PrepBriefs;

[Collection("api-progress")]
public sealed class PrepBriefPracticeTests(ApiFactory factory) : IAsyncLifetime
{
    private const string ProfileKey = "dotnet-backend-engineer";
    private const string DefaultContent = """
        {"summary":"fit","requirements":[],"gaps":[],"likelyQuestions":[{"question":"How do you handle retries?","kind":"technical","focus":"Reliability"},{"question":"  Tell me about a conflict.  ","kind":" Behavioral ","focus":"Collaboration"}],"studyActions":["Practise."]}
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM study_workspaces;
            DELETE FROM prep_briefs;
            DELETE FROM coding_attempts;
            DELETE FROM practice_drills;
            DELETE FROM skill_assessments;
            DELETE FROM learning_recommendation_sources;
            DELETE FROM learning_recommendations;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM job_description_versions;
            DELETE FROM job_descriptions;
            DELETE FROM resume_versions;
            DELETE FROM resumes;
            DELETE FROM document_analysis_cache;
            DELETE FROM deletion_tombstones;
            DELETE FROM ai_usage_ledger;
            DELETE FROM audit_events;
            UPDATE app_settings SET theme_preference = 'system', monthly_budget_php = 1000,
                default_duration_minutes = 30, ai_consent_at = now(), ai_consent_version = '2026-12-24-leaderboards',
                ai_consent_withdrawn_at = NULL, voice_consent_at = NULL,
                voice_consent_version = NULL, voice_consent_withdrawn_at = NULL;
            UPDATE developer_profile SET display_name = NULL, "current_role" = NULL, years_experience = NULL,
                default_target_level = NULL;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Create_from_prep_brief_question_returns_ready_snapshot_without_ai_or_side_effects()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededBrief seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedBriefAsync(db);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/prep-briefs/{seeded.BriefId}/practice-drills",
            token,
            new { questionIndex = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/practice-drills/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("ready", body.GetProperty("status").GetString());
        Assert.Equal("prep_brief", body.GetProperty("sourceKind").GetString());
        Assert.Equal(seeded.BriefId, body.GetProperty("sourcePrepBriefId").GetGuid());
        Assert.Equal(1, body.GetProperty("sourceQuestionIndex").GetInt32());
        Assert.Equal(seeded.JobId, body.GetProperty("sourceJobDescriptionId").GetGuid());
        Assert.Equal("Backend Engineer", body.GetProperty("sourceInterviewTitle").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("sourceInterviewId").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("sourceTurnId").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("original").ValueKind);
        Assert.Equal(ProfileKey, body.GetProperty("careerProfileKey").GetString());
        Assert.Equal(seeded.ProfileDisplayName, body.GetProperty("careerProfileDisplayName").GetString());
        Assert.Equal(seeded.ProfileVersionNumber, body.GetProperty("profileVersionNumber").GetInt32());
        Assert.Equal("prep-brief", body.GetProperty("competencyKey").GetString());
        Assert.Equal("Prep brief question", body.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("Tell me about a conflict.", body.GetProperty("question").GetString());
        Assert.Equal("behavioral", body.GetProperty("questionType").GetString());
        Assert.Equal("ai_assessed", body.GetProperty("targetLevel").GetString());
        Assert.Equal("mid", body.GetProperty("judgedLevel").GetString());
        Assert.Equal(0, ai.CallCount);

        var read = await client.GetAsync($"/api/v1/practice-drills/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var readBody = await ApiClient.ReadJson(read);
        Assert.Equal(id, readBody.GetProperty("id").GetGuid());
        Assert.Equal("prep_brief", readBody.GetProperty("sourceKind").GetString());
        Assert.Equal(seeded.JobId, readBody.GetProperty("sourceJobDescriptionId").GetGuid());
        Assert.Equal(seeded.ProfileVersionNumber, readBody.GetProperty("profileVersionNumber").GetInt32());
        Assert.Equal("Tell me about a conflict.", readBody.GetProperty("question").GetString());

        await using var check = factory.CreateDbContext();
        var row = await check.PracticeDrills.AsNoTracking().SingleAsync(item => item.Id == id, Ct);
        Assert.Equal(seeded.BriefId, row.SourcePrepBriefId);
        Assert.Equal(seeded.VersionId, row.CareerProfileVersionId);
        Assert.Equal(1, row.SourceQuestionIndex);
        Assert.Null(row.SourceInterviewId);
        Assert.Null(row.SourceTurnId);
        Assert.Equal("prep-brief", row.CompetencyKey);
        Assert.Equal("ai_assessed", row.TargetLevel);
        Assert.Equal("mid", row.JudgedLevel);
        Assert.Equal(0, await check.Interviews.CountAsync(Ct));
        Assert.Equal(0, await check.SkillAssessments.CountAsync(Ct));
        Assert.Equal(0, await check.AiUsageLedger.CountAsync(Ct));
        var brief = await check.PrepBriefs.AsNoTracking().SingleAsync(item => item.Id == seeded.BriefId, Ct);
        using var before = JsonDocument.Parse(seeded.Content);
        using var after = JsonDocument.Parse(brief.Content);
        Assert.True(JsonElement.DeepEquals(before.RootElement, after.RootElement));
    }

    [Fact]
    public async Task Create_validation_order_and_unreadable_content_errors()
    {
        var ai = new FakeAiProvider();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededBrief seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedBriefAsync(db);
        }

        async Task AssertNoWritesAsync()
        {
            await using var db = factory.CreateDbContext();
            Assert.Equal(0, await db.PracticeDrills.CountAsync(Ct));
            Assert.Equal(0, ai.CallCount);
        }

        var path = $"/api/v1/prep-briefs/{seeded.BriefId}/practice-drills";
        var missingIndex = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{Guid.NewGuid()}/practice-drills", token, new { });
        await AssertValidationAsync(missingIndex, "questionIndex", "Choose a likely question to practise.");
        await AssertNoWritesAsync();
        var negative = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, new { questionIndex = -1 });
        await AssertValidationAsync(negative, "questionIndex", "Choose a likely question to practise.");
        await AssertNoWritesAsync();

        var unknownBrief = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{Guid.NewGuid()}/practice-drills", token, new { questionIndex = 0 });
        await AssertProblem(unknownBrief, HttpStatusCode.NotFound, "PREP_BRIEF_NOT_FOUND", "Prep brief not found.");
        await AssertNoWritesAsync();

        var outOfRange = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, new { questionIndex = 2 });
        await AssertValidationAsync(outOfRange, "questionIndex", "Choose a likely question from this prep brief.");
        await AssertNoWritesAsync();

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE app_settings SET ai_consent_at = NULL", Ct);
        }
        var unknownBriefNoConsent = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{Guid.NewGuid()}/practice-drills", token, new { questionIndex = 0 });
        await AssertProblem(unknownBriefNoConsent, HttpStatusCode.NotFound, "PREP_BRIEF_NOT_FOUND", "Prep brief not found.");
        await AssertNoWritesAsync();
        var noConsent = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, new { questionIndex = 0 });
        await AssertProblem(noConsent, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
        await AssertNoWritesAsync();

        Guid unreadableBriefId;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == ProfileKey, Ct);
            unreadableBriefId = await AddBriefAsync(db, seeded.JobVersionId, profile.Id, """{"summary":"x"}""", null);
        }
        var unreadableNoConsent = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/prep-briefs/{unreadableBriefId}/practice-drills",
            token,
            new { questionIndex = 0 });
        await AssertProblem(unreadableNoConsent, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
        await AssertNoWritesAsync();

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-24-leaderboards', ai_consent_withdrawn_at = NULL",
                Ct);
        }

        var contents = new[]
        {
            "null",
            """{"summary":"x"}""",
            """{"summary":"x","likelyQuestions":null}""",
            """{"summary":"x","likelyQuestions":[null]}""",
            """{"summary":"x","likelyQuestions":[{"question":"  ","kind":"technical"}]}""",
            """{"summary":"x","likelyQuestions":[{"question":"Q","kind":"coding"}]}""",
        };
        foreach (var content in contents)
        {
            Guid badBriefId;
            await using (var db = factory.CreateDbContext())
            {
                var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == ProfileKey, Ct);
                badBriefId = await AddBriefAsync(db, seeded.JobVersionId, profile.Id, content, null);
            }
            var bad = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/prep-briefs/{badBriefId}/practice-drills",
                token,
                new { questionIndex = 0 });
            await AssertValidationAsync(bad, "questionIndex", "Choose a likely question from this prep brief.");
            await AssertNoWritesAsync();
        }

        using var rawRequest = new HttpRequestMessage(HttpMethod.Post, path);
        rawRequest.Headers.Add("X-CSRF-TOKEN", token);
        rawRequest.Content = new StringContent("not-json", Encoding.UTF8, "application/json");
        var rawResponse = await client.SendAsync(rawRequest, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, rawResponse.StatusCode);

        var missingAntiforgery = await ApiClient.SendAsync(client, HttpMethod.Post, path, null, new { questionIndex = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, missingAntiforgery.StatusCode);

        using var anonymous = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var anonymousResponse = await anonymous.PostAsync(path, content: null, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        await AssertNoWritesAsync();
    }

    [Fact]
    public async Task Create_missing_profile_version_returns_404_and_cleans_fixture()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededBrief seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedBriefAsync(db);
        }
        var profileId = Guid.NewGuid();
        Guid unreadableBriefId;
        Guid briefId;
        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var now = DateTimeOffset.UtcNow;
                await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO career_profiles (
                        id, profile_key, display_name, description, lifecycle_status,
                        current_version_number, created_at, updated_at)
                    VALUES ({profileId}, {($"temp-{profileId:N}")}, 'Temp Profile', '', 'planned', NULL, {now}, {now})
                    """,
                    Ct);
                unreadableBriefId = await AddBriefAsync(db, seeded.JobVersionId, profileId, """{"summary":"x"}""", null);
                briefId = await AddBriefAsync(db, seeded.JobVersionId, profileId, DefaultContent, null);
            }

            var unreadable = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/prep-briefs/{unreadableBriefId}/practice-drills",
                token,
                new { questionIndex = 0 });
            await AssertValidationAsync(unreadable, "questionIndex", "Choose a likely question from this prep brief.");

            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/prep-briefs/{briefId}/practice-drills",
                token,
                new { questionIndex = 0 });
            await AssertProblem(response, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
        }
        finally
        {
            await using var cleanup = factory.CreateDbContext();
            await cleanup.PracticeDrills.Where(row => row.CareerProfileId == profileId).ExecuteDeleteAsync(Ct);
            await cleanup.PrepBriefs.Where(row => row.CareerProfileId == profileId).ExecuteDeleteAsync(Ct);
            await cleanup.Database.ExecuteSqlAsync($"DELETE FROM career_profiles WHERE id = {profileId}", Ct);
        }
    }

    [Fact]
    public async Task Create_uses_newest_profile_version_when_no_current_published_version_exists()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededBrief seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedBriefAsync(db);
        }
        var profileId = Guid.NewGuid();
        var olderNumberVersionId = Guid.NewGuid();
        var newerNumberVersionId = Guid.NewGuid();
        Guid briefId;
        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
                var emptyJson = "{}";
                var emptyArray = "[]";
                await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO career_profiles (
                        id, profile_key, display_name, description, lifecycle_status,
                        current_version_number, created_at, updated_at)
                    VALUES ({profileId}, {($"temp-{profileId:N}")}, 'Temp Profile', '', 'planned', NULL, {now}, {now});
                    INSERT INTO career_profile_versions (
                        id, career_profile_id, version_number, status, display_name, description,
                        question_blueprint, rubric_definition, rubric_version, coding_capabilities,
                        change_notes, content_hash, published_at, created_at)
                    VALUES
                        ({olderNumberVersionId}, {profileId}, 1, 'published', 'Version One', '',
                            {emptyJson}::jsonb, {emptyJson}::jsonb, 'r1', {emptyArray}::jsonb, NULL, {new string('a', 64)}, {now.AddDays(1)}, {now}),
                        ({newerNumberVersionId}, {profileId}, 2, 'retired', 'Version Two', '',
                            {emptyJson}::jsonb, {emptyJson}::jsonb, 'r1', {emptyArray}::jsonb, NULL, {new string('b', 64)}, {now}, {now});
                    """,
                    Ct);
                briefId = await AddBriefAsync(db, seeded.JobVersionId, profileId, DefaultContent, null);
            }

            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/prep-briefs/{briefId}/practice-drills",
                token,
                new { questionIndex = 0 });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("Version Two", body.GetProperty("careerProfileDisplayName").GetString());
            Assert.Equal(2, body.GetProperty("profileVersionNumber").GetInt32());
            var id = body.GetProperty("id").GetGuid();
            await using var check = factory.CreateDbContext();
            var row = await check.PracticeDrills.AsNoTracking().SingleAsync(item => item.Id == id, Ct);
            Assert.Equal(newerNumberVersionId, row.CareerProfileVersionId);
        }
        finally
        {
            await using var cleanup = factory.CreateDbContext();
            await cleanup.PracticeDrills.Where(row => row.CareerProfileId == profileId).ExecuteDeleteAsync(Ct);
            await cleanup.PrepBriefs.Where(row => row.CareerProfileId == profileId).ExecuteDeleteAsync(Ct);
            await cleanup.Database.ExecuteSqlAsync($"DELETE FROM career_profile_versions WHERE career_profile_id = {profileId}", Ct);
            await cleanup.Database.ExecuteSqlAsync($"DELETE FROM career_profiles WHERE id = {profileId}", Ct);
        }
    }

    [Fact]
    public async Task Answer_and_evaluate_brief_drill_uses_behavioral_prompt_and_no_original()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("technical_accuracy", null, 8m, true, "Clear example.")],
            ["Specific example"],
            ["Add the result"],
            "Situation, Task, Action, Result answer.",
            null,
            [])
        {
            Star = new StarModel(
                new StarPartModel("clear", "Context."),
                new StarPartModel("clear", "Goal."),
                new StarPartModel("clear", "Steps."),
                new StarPartModel("weak", "Outcome."),
                "own",
                false),
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededBrief seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedBriefAsync(db);
        }
        var created = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/prep-briefs/{seeded.BriefId}/practice-drills",
            token,
            new { questionIndex = 1 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var drillId = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
        var answerId = Guid.NewGuid();

        var answered = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = answerId.ToString(), text = "I resolved a disagreement." });

        Assert.Equal(HttpStatusCode.OK, answered.StatusCode);
        var body = await ApiClient.ReadJson(answered);
        Assert.Equal("evaluated", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("original").ValueKind);
        Assert.Equal("prep_brief", body.GetProperty("sourceKind").GetString());
        Assert.Equal("prep-brief", body.GetProperty("competencyKey").GetString());
        Assert.Equal("Clear example.", body.GetProperty("evaluation").GetProperty("dimensions")[0].GetProperty("evidence").GetString());
        Assert.Equal(3.5m, body.GetProperty("evaluation").GetProperty("star").GetProperty("completeness").GetDecimal());
        var call = Assert.Single(ai.Calls);
        Assert.Contains("This is a behavioral interview question.", call.UserContent);
        Assert.Contains("Situation, Task, Action, Result (STAR)", call.UserContent);
        Assert.Contains("No mapped skills are defined for this competency", call.UserContent);
        Assert.DoesNotContain("Competency description:", call.UserContent);
        Assert.DoesNotContain("Expected at ", call.UserContent);
        await using var check = factory.CreateDbContext();
        var row = await check.PracticeDrills.AsNoTracking().SingleAsync(item => item.Id == drillId, Ct);
        Assert.Equal("answer-eval-8", row.PromptVersion);
        Assert.Null(row.SourceInterviewId);
        Assert.Null(row.SourceTurnId);
        Assert.Equal(0, await check.SkillAssessments.CountAsync(Ct));
        Assert.Equal(0, await check.Interviews.CountAsync(Ct));
        var read = await client.GetAsync($"/api/v1/practice-drills/{drillId}", Ct);
        var readBody = await ApiClient.ReadJson(read);
        Assert.Equal(JsonValueKind.Null, readBody.GetProperty("original").ValueKind);
        Assert.Equal("behavioral", readBody.GetProperty("questionType").GetString());
    }

    [Fact]
    public async Task Prep_brief_drill_maps_matching_question_to_profile_competency()
    {
        const string content = """{"summary":"fit","requirements":[],"gaps":[],"likelyQuestions":[{"question":"How do you handle async retries and cancellation?","kind":"technical","focus":"Async"}],"studyActions":["Practise."]}""";
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("technical_accuracy", null, 8m, true, "Clear.")],
            ["Strength"],
            ["Gap"],
            "Improved.",
            null,
            []);
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededBrief seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedBriefAsync(db, content: content);
        }
        var created = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/prep-briefs/{seeded.BriefId}/practice-drills",
            token,
            new { questionIndex = 0 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var drillId = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
        var answered = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "Use bounded async concurrency and cancellation tokens." });
        Assert.Equal(HttpStatusCode.OK, answered.StatusCode);
        var call = Assert.Single(ai.Calls);
        Assert.Contains("Competency description: async/await, Task, thread pool behaviour, cancellation", call.UserContent);
        Assert.Contains("Expected at mid:", call.UserContent);
        Assert.DoesNotContain("C# type system and language features:", call.UserContent);
    }

    [Fact]
    public async Task Try_again_and_cascades_remove_brief_drills()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededBrief seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedBriefAsync(db);
        }

        var first = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{seeded.BriefId}/practice-drills", token, new { questionIndex = 0 });
        var second = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{seeded.BriefId}/practice-drills", token, new { questionIndex = 0 });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.NotEqual(
            (await ApiClient.ReadJson(first)).GetProperty("id").GetGuid(),
            (await ApiClient.ReadJson(second)).GetProperty("id").GetGuid());

        await using (var db = factory.CreateDbContext())
        {
            await db.PrepBriefs.Where(row => row.Id == seeded.BriefId).ExecuteDeleteAsync(Ct);
            Assert.Equal(0, await db.PracticeDrills.CountAsync(Ct));
        }

        SeededBrief jobCascade;
        await using (var db = factory.CreateDbContext())
        {
            jobCascade = await SeedBriefAsync(db);
        }
        var jobDrill = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{jobCascade.BriefId}/practice-drills", token, new { questionIndex = 0 });
        Assert.Equal(HttpStatusCode.Created, jobDrill.StatusCode);
        var jobDrillId = (await ApiClient.ReadJson(jobDrill)).GetProperty("id").GetGuid();
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(1, await db.PracticeDrills.CountAsync(row => row.Id == jobDrillId, Ct));
            await db.JobDescriptionVersions.Where(row => row.Id == jobCascade.JobVersionId).ExecuteDeleteAsync(Ct);
            Assert.Equal(0, await db.PrepBriefs.CountAsync(row => row.Id == jobCascade.BriefId, Ct));
            Assert.Equal(0, await db.PracticeDrills.CountAsync(Ct));
        }

        SeededBrief resumeCascade;
        Guid resumeVersionId;
        await using (var db = factory.CreateDbContext())
        {
            resumeCascade = await SeedBriefAsync(db, withResume: true);
            resumeVersionId = (await db.PrepBriefs.AsNoTracking().SingleAsync(row => row.Id == resumeCascade.BriefId, Ct)).ResumeVersionId!.Value;
        }
        var resumeDrill = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{resumeCascade.BriefId}/practice-drills", token, new { questionIndex = 0 });
        Assert.Equal(HttpStatusCode.Created, resumeDrill.StatusCode);
        var resumeDrillId = (await ApiClient.ReadJson(resumeDrill)).GetProperty("id").GetGuid();
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(1, await db.PracticeDrills.CountAsync(row => row.Id == resumeDrillId, Ct));
            await db.ResumeVersions.Where(row => row.Id == resumeVersionId).ExecuteDeleteAsync(Ct);
            Assert.Equal(0, await db.PrepBriefs.CountAsync(row => row.Id == resumeCascade.BriefId, Ct));
            Assert.Equal(0, await db.PracticeDrills.CountAsync(Ct));
        }

        SeededBrief deleteAll;
        await using (var db = factory.CreateDbContext())
        {
            deleteAll = await SeedBriefAsync(db);
        }
        var deleteAllDrill = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/prep-briefs/{deleteAll.BriefId}/practice-drills", token, new { questionIndex = 0 });
        Assert.Equal(HttpStatusCode.Created, deleteAllDrill.StatusCode);
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(1, await db.PracticeDrills.CountAsync(Ct));
        }
        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await using (var check = factory.CreateDbContext())
        {
            Assert.Equal(0, await check.PrepBriefs.CountAsync(Ct));
            Assert.Equal(0, await check.PracticeDrills.CountAsync(Ct));
        }
    }

    private static async Task<SeededBrief> SeedBriefAsync(
        AppDbContext db,
        bool withResume = false,
        string content = DefaultContent)
    {
        var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
        var profile = await db.CareerProfiles
            .Include(row => row.Versions)
            .OrderBy(row => row.ProfileKey)
            .FirstAsync(row => row.ProfileKey == ProfileKey, Ct);
        var version = profile.Versions.Single(row => row.VersionNumber == profile.CurrentVersionNumber);
        var jobId = Guid.NewGuid();
        var jobVersionId = Guid.NewGuid();
        db.JobDescriptions.Add(new JobDescription
        {
            Id = jobId,
            Title = "Backend Engineer",
            Company = "Acme",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.JobDescriptionVersions.Add(new JobDescriptionVersion
        {
            Id = jobVersionId,
            JobDescriptionId = jobId,
            VersionNumber = 1,
            RawText = "Build APIs.",
            Analysis = """{"title":"Backend Engineer"}""",
            AnalysisStatus = "completed",
            ParserVersion = "paste-1",
            PromptVersion = "jd-analysis-1",
            ModelId = "test-economy",
            CreatedAt = now,
            UpdatedAt = now,
        });
        Guid? resumeVersionId = null;
        if (withResume)
        {
            var resumeId = Guid.NewGuid();
            var versionId = Guid.NewGuid();
            resumeVersionId = versionId;
            db.Resumes.Add(new Resume
            {
                Id = resumeId,
                DisplayName = "Backend CV",
                Status = "active",
                LatestVersionNumber = 1,
                CreatedAt = now,
                UpdatedAt = now,
            });
            db.ResumeVersions.Add(new ResumeVersion
            {
                Id = versionId,
                ResumeId = resumeId,
                VersionNumber = 1,
                R2ObjectKey = $"resumes/{resumeId}/{versionId}.pdf",
                OriginalFileName = "cv.pdf",
                ContentType = "application/pdf",
                FileSizeBytes = 1,
                FileHash = new string('a', 64),
                ExtractedText = "Six years of C#.",
                ExtractionStatus = "completed",
                Analysis = """{"summary":"Backend"}""",
                AnalysisStatus = "completed",
                ParserVersion = "parser",
                PromptVersion = "resume-analysis-1",
                ModelId = "test-economy",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }
        var briefId = Guid.NewGuid();
        db.PrepBriefs.Add(new PrepBrief
        {
            Id = briefId,
            JobDescriptionVersionId = jobVersionId,
            ResumeVersionId = resumeVersionId,
            CareerProfileId = profile.Id,
            InputHash = new string('b', 64),
            PromptVersion = "prep-brief-4",
            ModelId = "test-reasoning",
            Content = content,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
        return new SeededBrief(
            jobId,
            jobVersionId,
            briefId,
            profile.Id,
            version.Id,
            ProfileKey,
            version.DisplayName,
            version.VersionNumber,
            content);
    }

    private static async Task<Guid> AddBriefAsync(
        AppDbContext db,
        Guid jobVersionId,
        Guid profileId,
        string content,
        Guid? resumeVersionId)
    {
        var now = DateTimeOffset.UtcNow;
        var brief = new PrepBrief
        {
            Id = Guid.NewGuid(),
            JobDescriptionVersionId = jobVersionId,
            ResumeVersionId = resumeVersionId,
            CareerProfileId = profileId,
            InputHash = new string('c', 64),
            PromptVersion = "prep-brief-4",
            ModelId = "test-reasoning",
            Content = content,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PrepBriefs.Add(brief);
        await db.SaveChangesAsync(Ct);
        return brief.Id;
    }

    private static async Task AssertProblem(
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

    private static async Task AssertValidationAsync(
        HttpResponseMessage response,
        string field,
        string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var messages = body.GetProperty("errors").GetProperty(field)
            .EnumerateArray()
            .Select(value => value.GetString() ?? string.Empty)
            .ToList();
        Assert.Contains(message, messages);
    }

    private sealed record SeededBrief(
        Guid JobId,
        Guid JobVersionId,
        Guid BriefId,
        Guid ProfileId,
        Guid VersionId,
        string ProfileKey,
        string ProfileDisplayName,
        int ProfileVersionNumber,
        string Content);
}

