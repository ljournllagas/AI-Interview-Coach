using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Progress;

[Collection("api-progress")]
public sealed class ReadinessTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Dotnet = "dotnet-backend-engineer";

    // Coverage weight .07 each.
    private const string Async = "dotnet.async-concurrency";

    private const string Messaging = "dotnet.messaging-async-workflows";

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task The_route_is_404_while_the_setting_is_off()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await client.GetAsync(Path(Dotnet, "senior"), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_route_requires_a_signed_in_user()
    {
        using var host = Factory.WithConfig(("Features:InterviewReadiness", "true"));
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        var response = await anonymous.GetAsync(Path(Dotnet, "senior"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Level_and_profile_are_validated()
    {
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        foreach (var (query, field) in new[]
        {
            ($"careerProfileKey={Dotnet}&targetLevel=principal", "targetLevel"),
            ($"careerProfileKey={Dotnet}&targetLevel=ai_assessed", "targetLevel"),
            ($"careerProfileKey={Dotnet}", "targetLevel"),
            ("targetLevel=senior", "careerProfileKey"),
        })
        {
            var response = await client.GetAsync($"/api/v1/progress/readiness?{query}", Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var errors = (await ApiClient.ReadJson(response)).GetProperty("errors");
            Assert.True(errors.TryGetProperty(field, out _), query);
        }

        var unknown = await client.GetAsync(Path("no-such-profile", "senior"), Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            "CAREER_PROFILE_NOT_FOUND",
            (await ApiClient.ReadJson(unknown)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Without_data_each_requirement_has_no_data()
    {
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var requested = DateTimeOffset.UtcNow;
        var body = await GetAsync(client);

        Assert.Equal(Dotnet, body.GetProperty("careerProfileKey").GetString());
        Assert.Equal("senior", body.GetProperty("targetLevel").GetString());
        Assert.Equal("2", body.GetProperty("rubricVersion").GetString());
        Assert.Equal("not_enough_evidence", body.GetProperty("state").GetString());
        Assert.Equal(0, body.GetProperty("met").GetInt32());
        Assert.Equal(5, body.GetProperty("total").GetInt32());
        Assert.Equal(120, body.GetProperty("windowDays").GetInt32());
        Assert.False(body.GetProperty("rubricChanged").GetBoolean());
        Assert.True(body.GetProperty("computedAt").GetDateTimeOffset() >= requested);
        Assert.All(
            body.GetProperty("requirements").EnumerateArray(),
            row => Assert.Equal("no_data", row.GetProperty("state").GetString()));
    }

    [Fact]
    public async Task A_profile_with_behavioral_questions_has_no_behavioral_requirement()
    {
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await client.GetAsync(Path("engineering-manager", "senior"), Ct);

        var body = await ApiClient.ReadJson(response);
        Assert.Equal(4, body.GetProperty("total").GetInt32());
        Assert.DoesNotContain(
            body.GetProperty("requirements").EnumerateArray(),
            row => row.GetProperty("key").GetString() == "behavioral");
    }

    [Fact]
    public async Task Assessed_evidence_gives_states_values_and_actions()
    {
        var interviews = await SeedReadyEvidenceAsync();
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetAsync(client);

        Assert.Equal("some_open", body.GetProperty("state").GetString());
        Assert.Equal(2, body.GetProperty("met").GetInt32());
        Assert.Equal(5, body.GetProperty("total").GetInt32());

        var rows = body.GetProperty("requirements").EnumerateArray().ToDictionary(
            row => row.GetProperty("key").GetString()!);
        Assert.Equal(["interviews", "score", "coverage", "weak_skills", "behavioral"], rows.Keys);

        AssertRow(rows["interviews"], "met", 3, 3);
        Assert.Equal(JsonValueKind.Null, rows["interviews"].GetProperty("action").ValueKind);

        // The mean of 7, 6 and 8 against the senior target.
        AssertRow(rows["score"], "not_met", 7m, 7.5m);
        var score = rows["score"].GetProperty("action");
        Assert.Equal("practice_dimension", score.GetProperty("type").GetString());
        Assert.Equal("depth_of_knowledge", score.GetProperty("dimensionKey").GetString());
        Assert.Equal("Depth of Knowledge", score.GetProperty("dimensionName").GetString());
        Assert.Equal(interviews[0], score.GetProperty("interviewId").GetGuid());

        // Two competencies of weight .07 are under 60 percent.
        AssertRow(rows["coverage"], "not_met", 14m, 60m);
        var coverage = rows["coverage"].GetProperty("action");
        Assert.Equal("competency_evidence", coverage.GetProperty("type").GetString());
        Assert.Equal("dotnet.consistency-idempotency", coverage.GetProperty("competencyKey").GetString());
        Assert.False(string.IsNullOrEmpty(coverage.GetProperty("competencyName").GetString()));

        // Messaging: the turn scores 4 and the drill 2.
        AssertRow(rows["weak_skills"], "not_met", 1m, 0m);
        Assert.Equal(
            Messaging,
            rows["weak_skills"].GetProperty("action").GetProperty("competencyKey").GetString());

        // One theme answer of a turn and one of a drill; the drill is newer and has 3 clear parts.
        AssertRow(rows["behavioral"], "met", 2m, 2m);
        Assert.Equal(3, rows["behavioral"].GetProperty("clearParts").GetInt32());
    }

    [Fact]
    public async Task Excluded_evidence_changes_no_requirement()
    {
        await SeedReadyEvidenceAsync();
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var before = await RequirementsAsync(client);

        // Each excluded row would add coverage, change the score and add a theme answer.
        await SeedExcludedInterviewAsync(mode: InterviewModes.Learning);
        await SeedExcludedInterviewAsync(level: InterviewTargetLevels.Mid);
        await SeedExcludedInterviewAsync(level: InterviewTargetLevels.AiAssessed);
        await SeedExcludedInterviewAsync(endedAt: Now.AddDays(-121));
        await SeedExcludedInterviewAsync(rubricVersion: "1");
        await SeedExcludedInterviewAsync(status: InterviewStatuses.Abandoned);
        await SeedExcludedInterviewAsync(profileKey: "ai-engineer");

        var learning = await SeedInterviewAsync(mode: InterviewModes.Learning);
        await SeedDrillAsync(learning, await SeedTurnAsync(learning), Excluded);
        var source = await SeedInterviewAsync(level: InterviewTargetLevels.Mid);
        var sourceTurn = await SeedTurnAsync(source);
        await SeedDrillAsync(source, sourceTurn, Excluded, level: InterviewTargetLevels.Mid);
        await SeedDrillAsync(source, sourceTurn, Excluded, evaluatedAt: Now.AddDays(-121));
        await SeedDrillAsync(source, sourceTurn, Excluded, rubricVersion: 1);
        await SeedDrillAsync(source, sourceTurn, Excluded, status: PracticeDrillStatuses.Answered);
        await SeedDrillAsync(null, null, Excluded);
        await SeedDrillAsync(
            source, sourceTurn, Excluded, competencyKey: "behavioral.conflict", profileKey: "ai-engineer");

        var otherUser = await SeedUserAsync();
        await SeedExcludedInterviewAsync(userId: otherUser);
        var otherSource = await SeedInterviewAsync(userId: otherUser);
        await SeedDrillAsync(otherSource, await SeedTurnAsync(otherSource, userId: otherUser), Excluded,
            userId: otherUser);

        await SeedSelfRatingAndCodingAttemptAsync();

        Assert.Equal(before, await RequirementsAsync(client));
    }

    [Fact]
    public async Task A_failed_newest_report_version_hides_an_older_completed_one()
    {
        var interview = await SeedInterviewAsync();
        await SeedReportAsync(interview, Report(9m), version: 1);
        await SeedReportAsync(interview, null, version: 2, status: ReportStatuses.Failed);
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetAsync(client);

        Assert.Equal(0m, body.GetProperty("requirements")[0].GetProperty("current").GetDecimal());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("""{"dimensions":"x"}""")]
    public async Task A_stored_row_with_the_wrong_shape_is_skipped(string json)
    {
        var interview = await SeedInterviewAsync();
        await SeedReportAsync(interview, json);
        var turn = await SeedTurnAsync(interview, competencyKey: "behavioral.conflict");
        await SeedEvaluationAsync(interview, turn, json);
        await SeedDrillAsync(interview, turn, json);
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetAsync(client);

        Assert.All(
            body.GetProperty("requirements").EnumerateArray(),
            row => Assert.Equal("no_data", row.GetProperty("state").GetString()));
    }

    [Fact]
    public async Task Only_an_old_rubric_report_says_that_the_rubric_changed()
    {
        var interview = await SeedInterviewAsync(rubricVersion: "1");
        await SeedReportAsync(interview, Report(9m));
        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetAsync(client);

        Assert.True(body.GetProperty("rubricChanged").GetBoolean());
        Assert.Equal(0m, body.GetProperty("requirements")[0].GetProperty("current").GetDecimal());
    }

    [Fact]
    public async Task Enough_current_evidence_does_not_report_a_rubric_change()
    {
        foreach (var rubric in new[] { "1", null, null })
        {
            await SeedReportAsync(await SeedInterviewAsync(rubricVersion: rubric), Report(9m));
        }

        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetAsync(client);

        Assert.False(body.GetProperty("rubricChanged").GetBoolean());
    }

    [Fact]
    public async Task A_design_round_is_no_counted_report_but_its_answers_stay_competency_evidence()
    {
        var current = await SeedInterviewAsync();
        var old = await SeedInterviewAsync(rubricVersion: "1");
        foreach (var interview in new[] { current, old })
        {
            await SeedReportAsync(interview, Report(9m));
        }

        await SeedEvaluationAsync(current, await SeedTurnAsync(current), Scores([8, 8]));
        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE interviews SET format = 'design_round'", Ct);
        }

        using var host = EnabledHost();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await GetAsync(client);

        Assert.False(body.GetProperty("rubricChanged").GetBoolean());
        var rows = body.GetProperty("requirements").EnumerateArray().ToDictionary(
            row => row.GetProperty("key").GetString()!);
        AssertRow(rows["interviews"], "no_data", 0m, 3m);
        Assert.Equal("no_data", rows["score"].GetProperty("state").GetString());
        Assert.Equal(7m, rows["coverage"].GetProperty("current").GetDecimal());
    }

    [Fact]
    public async Task The_request_writes_no_row_and_calls_no_provider()
    {
        await SeedReadyEvidenceAsync();
        var ai = new FakeAiProvider();
        // No key and no consent: a read must not need either.
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Features:InterviewReadiness", "true");
                builder.UseSetting("Gemini:ApiKey", "");
            });
        var (client, _) = await ApiClient.SignedInAsync(host);
        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE app_settings SET ai_consent_at = NULL, ai_consent_version = NULL;", Ct);
        }

        var before = await DatabaseFingerprintAsync();
        await GetAsync(client);

        Assert.Equal(before, await DatabaseFingerprintAsync());
        Assert.Equal(0, ai.CallCount);
    }

    private static string Excluded => Scores([9, 9], clearParts: 4);

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> EnabledHost() =>
        Factory.WithConfig(("Features:InterviewReadiness", "true"));

    private static string Path(string profileKey, string level) =>
        $"/api/v1/progress/readiness?careerProfileKey={profileKey}&targetLevel={level}";

    private static async Task<JsonElement> GetAsync(HttpClient client)
    {
        var response = await client.GetAsync(Path(Dotnet, "senior"), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<string> RequirementsAsync(HttpClient client) =>
        (await GetAsync(client)).GetProperty("requirements").GetRawText();

    private static void AssertRow(JsonElement row, string state, decimal current, decimal target)
    {
        Assert.Equal(state, row.GetProperty("state").GetString());
        Assert.Equal(current, row.GetProperty("current").GetDecimal());
        Assert.Equal(target, row.GetProperty("target").GetDecimal());
    }

    // Three reports, two theme answers, one strong and one weak competency. Returns the newest first.
    private async Task<IReadOnlyList<Guid>> SeedReadyEvidenceAsync()
    {
        var newest = await SeedInterviewAsync(endedAt: Now.AddDays(-1));
        var middle = await SeedInterviewAsync(endedAt: Now.AddDays(-2));
        var oldest = await SeedInterviewAsync(endedAt: Now.AddDays(-3));
        await SeedReportAsync(newest, Report(7m));
        await SeedReportAsync(middle, Report(6m));
        await SeedReportAsync(oldest, Report(8m));

        await SeedEvaluationAsync(newest, await SeedTurnAsync(newest, 1, Async), Scores([8, 8]));
        var messaging = await SeedTurnAsync(newest, 2, Messaging);
        await SeedEvaluationAsync(newest, messaging, Scores([4, null]));
        await SeedDrillAsync(newest, messaging, Scores([2]), competencyKey: Messaging);

        var theme = await SeedTurnAsync(middle, 1, "behavioral.conflict");
        await SeedEvaluationAsync(middle, theme, Scores([], clearParts: 1));
        await SeedDrillAsync(
            middle, theme, Scores([], clearParts: 3), competencyKey: "behavioral.conflict");
        return [newest, middle, oldest];
    }

    private async Task SeedExcludedInterviewAsync(
        string mode = InterviewModes.Interview,
        string level = InterviewTargetLevels.Senior,
        string status = InterviewStatuses.Ended,
        string profileKey = Dotnet,
        DateTimeOffset? endedAt = null,
        string? rubricVersion = null,
        Guid? userId = null)
    {
        var interview = await SeedInterviewAsync(
            mode, level, status, profileKey, endedAt, rubricVersion, userId);
        await SeedReportAsync(interview, Report(10m), userId: userId);
        var turn = await SeedTurnAsync(
            interview, competencyKey: "dotnet.consistency-idempotency", userId: userId);
        await SeedEvaluationAsync(interview, turn, Excluded, userId);
        await SeedEvaluationAsync(
            interview,
            await SeedTurnAsync(interview, 2, "behavioral.failure", userId),
            Excluded,
            userId);
    }

    private AppDbContext Db(Guid? userId) =>
        userId is { } id ? Factory.CreateDbContextForUser(id) : Factory.CreateDbContext();

    private async Task<Guid> SeedInterviewAsync(
        string mode = InterviewModes.Interview,
        string level = InterviewTargetLevels.Senior,
        string status = InterviewStatuses.Ended,
        string profileKey = Dotnet,
        DateTimeOffset? endedAt = null,
        string? rubricVersion = null,
        Guid? userId = null)
    {
        await using var db = Db(userId);
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var version = await db.CareerProfileVersions.SingleAsync(
            row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber, Ct);
        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = status,
            EndedAt = endedAt ?? Now.AddDays(-1),
            CareerProfileKey = profile.ProfileKey,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = version.Id,
            ProfileVersionNumber = version.VersionNumber,
            RubricVersion = rubricVersion ?? version.RubricVersion,
            Mode = mode,
            Channel = InterviewChannels.Text,
            TargetLevel = level,
            StartingLevel = InterviewTargetLevels.Mid,
            TargetRoleTitle = "Engineer",
            DurationLimitMinutes = 30,
            Plan = "{}",
            LastCheckpointAt = Now,
            CreatedAt = Now,
            UpdatedAt = Now,
        };
        db.Interviews.Add(interview);
        await db.SaveChangesAsync(Ct);
        return interview.Id;
    }

    private async Task<Guid> SeedTurnAsync(
        Guid interviewId, int sequence = 1, string competencyKey = Async, Guid? userId = null)
    {
        await using var db = Db(userId);
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = sequence,
            Question = "A question?",
            Answer = "An answer.",
            CompetencyKey = competencyKey,
            QuestionType = "concept",
            CreatedAt = Now,
            AnsweredAt = Now,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return turn.Id;
    }

    private async Task SeedReportAsync(
        Guid interviewId,
        string? report,
        int version = 1,
        string status = ReportStatuses.Completed,
        Guid? userId = null)
    {
        await using var db = Db(userId);
        db.InterviewReports.Add(new InterviewReport
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Version = version,
            Status = status,
            Report = report,
            ModelId = "test-economy",
            PromptVersion = "report-3",
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task SeedEvaluationAsync(Guid interviewId, Guid turnId, string scores, Guid? userId = null)
    {
        await using var db = Db(userId);
        db.AnswerEvaluations.Add(new AnswerEvaluation
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            TurnId = turnId,
            JudgedLevel = InterviewTargetLevels.Senior,
            RubricVersion = "2",
            Scores = scores,
            ModelId = "test-economy",
            PromptVersion = "evaluation-1",
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        await db.SaveChangesAsync(Ct);
    }

    // A drill without a source Interview comes from a Prep Brief question.
    private async Task SeedDrillAsync(
        Guid? interviewId,
        Guid? turnId,
        string evaluation,
        string level = InterviewTargetLevels.Senior,
        string competencyKey = "dotnet.consistency-idempotency",
        DateTimeOffset? evaluatedAt = null,
        int? rubricVersion = null,
        string status = PracticeDrillStatuses.Evaluated,
        Guid? userId = null,
        string profileKey = Dotnet)
    {
        await using var db = Db(userId);
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var number = rubricVersion ?? profile.CurrentVersionNumber!.Value;
        var version = await db.CareerProfileVersions.SingleAsync(
            row => row.CareerProfileId == profile.Id && row.VersionNumber == number, Ct);
        Guid? briefId = null;
        if (interviewId is null)
        {
            var job = new JobDescription
            {
                Id = Guid.NewGuid(),
                Title = "Backend Engineer",
                Company = "Acme",
                Status = "active",
                LatestVersionNumber = 1,
                CreatedAt = Now,
                UpdatedAt = Now,
            };
            var jobVersion = new JobDescriptionVersion
            {
                Id = Guid.NewGuid(),
                JobDescriptionId = job.Id,
                VersionNumber = 1,
                RawText = "Build APIs.",
                Analysis = "{}",
                AnalysisStatus = "completed",
                CreatedAt = Now,
                UpdatedAt = Now,
            };
            var brief = new PrepBrief
            {
                Id = Guid.NewGuid(),
                JobDescriptionVersionId = jobVersion.Id,
                CareerProfileId = profile.Id,
                InputHash = Guid.NewGuid().ToString("N"),
                PromptVersion = "prep-brief-4",
                ModelId = "test-reasoning",
                Content = "{}",
                CreatedAt = Now,
                UpdatedAt = Now,
            };
            db.JobDescriptions.Add(job);
            db.JobDescriptionVersions.Add(jobVersion);
            db.PrepBriefs.Add(brief);
            briefId = brief.Id;
        }

        db.PracticeDrills.Add(new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceInterviewId = interviewId,
            SourceTurnId = turnId,
            SourcePrepBriefId = briefId,
            SourceQuestionIndex = briefId is null ? null : 0,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = version.Id,
            Question = "A question?",
            CompetencyKey = competencyKey,
            QuestionType = "concept",
            TargetLevel = level,
            JudgedLevel = InterviewTargetLevels.Senior,
            Status = status,
            Evaluation = evaluation,
            EvaluatedAt = evaluatedAt ?? Now,
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<Guid> SeedUserAsync()
    {
        await using var db = Factory.CreateDbContext();
        var id = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = id,
            Email = $"{id:N}@example.test",
            OnboardingCompletedAt = Now,
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        await db.SaveChangesAsync(Ct);
        return id;
    }

    private async Task SeedSelfRatingAndCodingAttemptAsync()
    {
        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == Dotnet, Ct);
        var skillId = await db.SkillCatalog.Select(row => row.Id).FirstAsync(Ct);
        db.SkillAssessments.Add(new SkillAssessment
        {
            Id = Guid.NewGuid(),
            CareerProfileId = profile.Id,
            SkillId = skillId,
            Source = "manual",
            Proficiency = "expert",
            Explanation = "Self rating.",
            AssessedAt = Now,
            CreatedAt = Now,
        });
        db.CodingAttempts.Add(new CodingAttempt
        {
            Id = Guid.NewGuid(),
            ChallengeKey = "readiness-test",
            Language = "csharp",
            CareerProfileKey = Dotnet,
            Code = "code",
            Status = "passed",
            PassedTests = 1,
            TotalTests = 1,
            Result = "{}",
            CreatedAt = Now,
        });
        await db.SaveChangesAsync(Ct);
    }

    // Row count and newest row version of each table: an insert, update or delete changes it.
    private async Task<string> DatabaseFingerprintAsync()
    {
        await using var db = Factory.CreateDbContext();
        var tables = await db.Database
            .SqlQueryRaw<string>(
                "SELECT tablename AS \"Value\" FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename")
            .ToListAsync(Ct);
        var parts = new List<string>();
        foreach (var table in tables)
        {
#pragma warning disable EF1002 // The table names come from the catalog.
            parts.Add(await db.Database
                .SqlQueryRaw<string>(
                    $"SELECT '{table}:' || count(*) || ':' || coalesce(max(xmin::text::bigint), 0) AS \"Value\" FROM \"{table}\"")
                .SingleAsync(Ct));
#pragma warning restore EF1002
        }

        return string.Join('\n', parts);
    }

    private static string Report(decimal overall) => JsonSerializer.Serialize(new
    {
        overall,
        dimensions = new[]
        {
            new { key = "technical_accuracy", displayName = "Technical Accuracy", score = 8, assessed = true },
            new { key = "depth_of_knowledge", displayName = "Depth of Knowledge", score = 4, assessed = true },
            new { key = "communication_clarity", displayName = "Communication", score = 1, assessed = false },
        },
    });

    private static string Scores(int?[] scores, int? clearParts = null)
    {
        object Part(int index) => new { rating = index < clearParts ? "clear" : "weak", evidence = "" };
        return JsonSerializer.Serialize(new
        {
            dimensions = scores.Select(score => new { key = "technical_accuracy", score, assessed = score is not null }),
            star = clearParts is null
                ? null
                : new { situation = Part(0), task = Part(1), action = Part(2), result = Part(3) },
        });
    }
}
