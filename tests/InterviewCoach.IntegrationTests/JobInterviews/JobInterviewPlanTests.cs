using System.Globalization;
using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Domain.Progress;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.JobInterviews;

[Collection("api-progress")]
public sealed class JobInterviewPlanTests(ApiFactory factory)
{
    private const string BasePath = "/api/v1/job-interviews";
    private const string Dotnet = "dotnet-backend-engineer";
    private const string EfCore = "dotnet.efcore-data-access";
    private const string Sql = "dotnet.sql-query-performance";

    // Tuesday 2026-12-29 00:30 in Manila; its week starts Monday 2026-12-28.
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 29);
    private static readonly DateOnly ThisWeek = new(2026, 12, 28);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly MutableTimeProvider clock = new(Now);
    private readonly FakeAiProvider ai = new();

    [Fact]
    public async Task Unknown_or_foreign_row_is_404_and_the_plan_makes_no_ai_call()
    {
        using var host = Host();
        var owner = await LearnerAsync(host);
        var other = await LearnerAsync(host);
        var id = await CreateAsync(owner, Today.AddDays(30));

        var plan = await PlanAsync(owner, id);
        Assert.Equal(id, plan.GetProperty("interview").GetProperty("id").GetGuid());
        Assert.Equal("2026-12-29", plan.GetProperty("today").GetString());
        Assert.True(plan.GetProperty("profileActive").GetBoolean());
        Assert.True(plan.GetProperty("profileSelected").GetBoolean());
        Assert.Equal("long", plan.GetProperty("plan").GetProperty("state").GetString());
        Assert.Equal(30, plan.GetProperty("plan").GetProperty("daysUntil").GetInt32());

        foreach (var (learner, row) in new[] { (other, id), (owner, Guid.NewGuid()) })
        {
            var response = await learner.Client.GetAsync($"{BasePath}/{row}/plan", Ct);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("JOB_INTERVIEW_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }

        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{BasePath}/{id}/plan", Ct)).StatusCode);
        Assert.Equal(0, ai.CallCount);
    }

    [Theory]
    [InlineData("mid", "design_round")]
    [InlineData("junior", null)]
    public async Task A_design_interview_practices_with_a_design_round_only_when_a_problem_is_available(
        string level, string? format)
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today.AddDays(30), roundType: "design", level: level);

        var weeks = (await PlanAsync(learner, id)).GetProperty("plan").GetProperty("weeks");

        var practice = weeks[0].GetProperty("practice")[0];
        Assert.Equal(format, practice.TryGetProperty("format", out var value) ? value.GetString() : null);
    }

    [Fact]
    public async Task Mastery_and_review_date_follow_the_competency_hub()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var jobId = await SeedJobAsync(learner.UserId);
        var versionId = await SeedJobVersionAsync(learner.UserId, jobId, 1);
        var efCore = await HubAsync(learner, EfCore);
        await SeedBriefAsync(
            learner.UserId, versionId, Dotnet, Now.AddDays(-1),
            gaps: [efCore.GetProperty("competency").GetProperty("displayName").GetString()!]);
        await SeedInterviewAsync(learner.UserId, EfCore, 8, Now.AddDays(-40));
        var id = await CreateAsync(learner, Today.AddDays(30), jobId);

        var due = (await HubAsync(learner, EfCore)).GetProperty("mastery");
        Assert.True(due.GetProperty("reviewDue").GetBoolean());
        var first = Week(await PlanAsync(learner, id), 0)[0];
        Assert.Equal(EfCore, first.GetProperty("key").GetString());
        Assert.Equal(due.GetProperty("masteryScore").GetInt32(), first.GetProperty("masteryScore").GetInt32());

        // A review on the active Learning Plan item moves the date, so the hub and the plan both drop it.
        await SeedReviewedPlanItemAsync(learner.UserId, EfCore, Now.AddHours(-3));
        Assert.False((await HubAsync(learner, EfCore)).GetProperty("mastery").GetProperty("reviewDue").GetBoolean());
        Assert.DoesNotContain(EfCore, Keys(Week(await PlanAsync(learner, id), 0)));
    }

    [Fact]
    public async Task Group_2_is_the_newest_brief_of_the_same_profile_with_gaps_before_requirements()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var jobId = await SeedJobAsync(learner.UserId);
        var oldVersionId = await SeedJobVersionAsync(learner.UserId, jobId, 1);
        var newVersionId = await SeedJobVersionAsync(learner.UserId, jobId, 2);
        var names = new Dictionary<string, string>();
        foreach (var key in new[] { EfCore, Sql, "dotnet.consistency-idempotency" })
        {
            names[key] = (await HubAsync(learner, key)).GetProperty("competency").GetProperty("displayName").GetString()!;
        }

        await SeedBriefAsync(
            learner.UserId, newVersionId, Dotnet, Now.AddDays(-3), gaps: [names["dotnet.consistency-idempotency"]]);
        // Newest of the profile, although it belongs to the older job version.
        await SeedBriefAsync(
            learner.UserId, oldVersionId, Dotnet, Now.AddDays(-2), gaps: [names[Sql]], requirements: [names[EfCore]]);
        await SeedBriefAsync(
            learner.UserId, newVersionId, "ai-engineer", Now.AddDays(-1), gaps: [names["dotnet.consistency-idempotency"]]);
        var id = await CreateAsync(learner, Today.AddDays(30), jobId);

        var week = Keys(Week(await PlanAsync(learner, id), 0));
        Assert.Equal([Sql, EfCore], week.Take(2));
        Assert.NotEqual("dotnet.consistency-idempotency", week[2]);
    }

    [Fact]
    public async Task A_competency_that_reaches_60_leaves_the_current_week_and_the_next_takes_its_place()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        await SeedInterviewAsync(learner.UserId, EfCore, 4, Now.AddDays(-2));
        var id = await CreateAsync(learner, Today.AddDays(30));

        var before = await PlanAsync(learner, id);
        Assert.Equal(EfCore, Keys(Week(before, 0))[0]);
        Assert.Equal(40, Week(before, 0)[0].GetProperty("masteryScore").GetInt32());

        await SeedInterviewAsync(learner.UserId, EfCore, 10, Now.AddHours(-2));
        await SeedInterviewAsync(learner.UserId, EfCore, 10, Now.AddHours(-1));

        Assert.Equal(
            [.. Keys(Week(before, 0)).Skip(1), Keys(Week(before, 1))[0]],
            Keys(Week(await PlanAsync(learner, id), 0)));
    }

    [Fact]
    public async Task Past_weeks_equal_the_activity_totals_and_show_at_most_the_latest_8()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var longRow = await CreateAsync(learner, Today.AddDays(100));
        var shortRow = await CreateAsync(learner, Today.AddDays(1));
        Assert.Empty((await PlanAsync(learner, longRow)).GetProperty("pastWeeks").EnumerateArray());

        clock.Now = Now.AddDays(2);
        await SeedInterviewAsync(learner.UserId, EfCore, 4, Now.AddDays(1));
        await SeedCodingAttemptAsync(learner.UserId, Now.AddDays(1));
        var counts = (await ApiClient.ReadJson(await learner.Client.GetAsync("/api/v1/progress/activity", Ct)))
            .GetProperty("counts");
        Assert.Equal(2, counts.GetProperty("total").GetInt32());

        clock.Now = Now.AddDays(7);
        learner = await SignInAgainAsync(host, learner);
        var week = Assert.Single((await PlanAsync(learner, longRow)).GetProperty("pastWeeks").EnumerateArray());
        Assert.Equal(Day(ThisWeek), week.GetProperty("weekStart").GetString());
        Assert.Equal(counts.GetProperty("total").GetInt32(), week.GetProperty("activityTotal").GetInt32());
        Assert.Equal(counts.GetProperty("interviews").GetInt32(), week.GetProperty("interviewsEnded").GetInt32());

        clock.Now = Now.AddDays(70);
        learner = await SignInAgainAsync(host, learner);
        var past = (await PlanAsync(learner, longRow)).GetProperty("pastWeeks").EnumerateArray()
            .Select(row => row.GetProperty("weekStart").GetString()).ToList();
        Assert.Equal(Enumerable.Range(2, 8).Select(index => Day(ThisWeek.AddDays(index * 7))), past);

        // The interview week is the creation week, so no later week counts; the date has passed.
        var passed = await PlanAsync(learner, shortRow);
        Assert.Equal("passed", passed.GetProperty("plan").GetProperty("state").GetString());
        Assert.Empty(passed.GetProperty("plan").GetProperty("days").EnumerateArray());
        Assert.Empty(passed.GetProperty("plan").GetProperty("weeks").EnumerateArray());
        Assert.Equal(
            Day(ThisWeek),
            Assert.Single(passed.GetProperty("pastWeeks").EnumerateArray()).GetProperty("weekStart").GetString());
    }

    [Fact]
    public async Task Archived_job_unselected_profile_and_retired_profile_shrink_the_plan()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var jobId = await SeedJobAsync(learner.UserId);
        var id = await CreateAsync(learner, Today.AddDays(3), jobId);

        var open = await PlanAsync(learner, id);
        Assert.Equal("short", open.GetProperty("plan").GetProperty("state").GetString());
        Assert.True(Days(open)[0].GetProperty("prepBrief").GetBoolean());
        Assert.Contains(Days(open), day => day.GetProperty("practice").GetArrayLength() > 0);

        await using (var db = factory.CreateDbContextForUser(learner.UserId))
        {
            using var scope = ApiFactory.UserScope(learner.UserId);
            var job = await db.JobDescriptions.SingleAsync(row => row.Id == jobId, Ct);
            job.Status = "archived";
            await db.SaveChangesAsync(Ct);
        }

        var archived = await PlanAsync(learner, id);
        Assert.True(archived.GetProperty("interview").GetProperty("jobArchived").GetBoolean());
        Assert.All(Days(archived), day => Assert.False(day.GetProperty("prepBrief").GetBoolean()));

        await SelectAsync(learner, "ai-engineer");
        var unselected = await PlanAsync(learner, id);
        Assert.False(unselected.GetProperty("profileSelected").GetBoolean());
        Assert.All(Days(unselected), day => Assert.Equal(0, day.GetProperty("practice").GetArrayLength()));

        await SetLifecycleAsync("retired");
        try
        {
            var retired = await PlanAsync(learner, id);
            Assert.False(retired.GetProperty("profileActive").GetBoolean());
            Assert.Equal("profileUnavailable", retired.GetProperty("plan").GetProperty("state").GetString());
        }
        finally
        {
            await SetLifecycleAsync("active");
        }
    }

    [Fact]
    public async Task Went_badly_questions_of_earlier_rounds_lead_the_queue()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var jobId = await SeedJobAsync(learner.UserId);
        var id = await CreateAsync(learner, Today.AddDays(30), jobId);
        var plain = Keys(Week(await PlanAsync(learner, id), 0));
        // Three competencies that the queue does not start with, so each move is visible.
        var others = (await CompetencyKeysAsync()).Except(plain).ToList();
        var (first, second, third) = (others[0], others[1], others[2]);
        var ignored = others[3];

        await SeedRoundAsync(learner.UserId, jobId, Today.AddDays(1), "done", (third, "went_badly"), (first, "went_badly"));
        await SeedRoundAsync(
            learner.UserId, jobId, Today.AddDays(2), "done",
            (second, "went_badly"), ("not-a-competency", "went_badly"), (ignored, "went_well"), (ignored, null),
            (first, "went_badly"));
        await SeedRoundAsync(learner.UserId, jobId, Today.AddDays(3), "cancelled", (ignored, "went_badly"));
        await SeedRoundAsync(learner.UserId, jobId, Today.AddDays(30), "done", (ignored, "went_badly"));
        await SeedRoundAsync(learner.UserId, jobId, Today.AddDays(31), "done", (ignored, "went_badly"));
        var otherJob = await SeedJobAsync(learner.UserId);
        await SeedRoundAsync(learner.UserId, otherJob, Today.AddDays(1), "done", (ignored, "went_badly"));

        var queue = Keys(Week(await PlanAsync(learner, id), 0));
        Assert.Equal([second, first, third], queue.Take(3));
        Assert.DoesNotContain(ignored, queue.Take(3));

        // A row with no job has no earlier rounds.
        var noJob = await CreateAsync(learner, Today.AddDays(30));
        Assert.DoesNotContain(second, Keys(Week(await PlanAsync(learner, noJob), 0)).Take(1));
    }

    [Theory]
    [InlineData(10, 1, false)]
    [InlineData(10, 0, true)]
    [InlineData(10, -1, true)]
    [InlineData(4, 1, true)]
    public async Task A_went_badly_competency_leaves_when_it_is_strong_after_that_round(
        int score, int daysAfterRound, bool stays)
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var jobId = await SeedJobAsync(learner.UserId);
        var id = await CreateAsync(learner, Today.AddDays(30), jobId);
        var plain = Keys(Week(await PlanAsync(learner, id), 0));
        var key = (await CompetencyKeysAsync()).Except(plain).First();
        // A heavier weak competency, so the key is first only through the went-badly group.
        await SeedInterviewAsync(learner.UserId, plain[0], 4, Now.AddDays(-30));
        var round = Today.AddDays(-5);
        await SeedRoundAsync(learner.UserId, jobId, round, "done", (key, "went_badly"));
        // 17:00 UTC is already the next day in Manila, so the date must be compared in Manila time.
        var at = new DateTimeOffset(round.AddDays(daysAfterRound - 1).ToDateTime(new TimeOnly(17, 0)), TimeSpan.Zero);
        await SeedInterviewAsync(learner.UserId, key, score, at);

        var queue = Keys(Week(await PlanAsync(learner, id), 0));

        Assert.Equal(stays, queue[0] == key);
    }

    private sealed record Learner(HttpClient Client, string Token, Guid UserId, string Email);

    // The session cookie expires when the test clock moves weeks ahead.
    private static async Task<Learner> SignInAgainAsync(WebApplicationFactory<Program> host, Learner learner)
    {
        var (client, token) = await ApiClient.SignedInAsync(host, email: learner.Email);
        return learner with { Client = client, Token = token };
    }

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static List<JsonElement> Week(JsonElement plan, int index) =>
        [.. plan.GetProperty("plan").GetProperty("weeks")[index].GetProperty("competencies").EnumerateArray()];

    private static List<JsonElement> Days(JsonElement plan) =>
        [.. plan.GetProperty("plan").GetProperty("days").EnumerateArray()];

    private static List<string> Keys(IEnumerable<JsonElement> competencies) =>
        [.. competencies.Select(item => item.GetProperty("key").GetString()!)];

    private WebApplicationFactory<Program> Host() =>
        factory.WithConfig(("Features:DraftDesignProblems", "false")).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton<IGenerativeAIProvider>(ai);
        }));

    private async Task<Learner> LearnerAsync(WebApplicationFactory<Program> host)
    {
        var email = $"job-interview-plan-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        var learner = new Learner(client, token, userId, email);
        await SelectAsync(learner, Dotnet);
        return learner;
    }

    private static async Task SelectAsync(Learner learner, string profileKey)
    {
        var response = await ApiClient.SendAsync(
            learner.Client, HttpMethod.Put, "/api/v1/career-profile-selections", learner.Token,
            new { profileKeys = new[] { profileKey }, primaryProfileKey = profileKey });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<Guid> CreateAsync(
        Learner learner, DateOnly date, Guid? jobId = null, string roundType = "technical", string level = "mid")
    {
        var response = await ApiClient.SendAsync(learner.Client, HttpMethod.Post, BasePath, learner.Token, new
        {
            jobDescriptionId = jobId,
            careerProfileKey = Dotnet,
            targetLevel = level,
            label = "Technical interview",
            roundType,
            interviewDate = Day(date),
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> PlanAsync(Learner learner, Guid id)
    {
        var response = await learner.Client.GetAsync($"{BasePath}/{id}/plan", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> HubAsync(Learner learner, string competencyKey)
    {
        var response = await learner.Client.GetAsync(
            $"/api/v1/career-profiles/{Dotnet}/competencies/{competencyKey}/hub", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private async Task SetLifecycleAsync(string status)
    {
        await using var db = factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == Dotnet, Ct);
        profile.LifecycleStatus = status;
        await db.SaveChangesAsync(Ct);
    }

    private async Task SeedAsync(Guid userId, Func<InterviewCoach.Infrastructure.Persistence.AppDbContext, Task> seed)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        await seed(db);
        await db.SaveChangesAsync(Ct);
    }

    private async Task<Guid> SeedJobAsync(Guid userId)
    {
        var id = Guid.NewGuid();
        await SeedAsync(userId, db =>
        {
            db.JobDescriptions.Add(new JobDescription
            {
                Id = id,
                Title = "Backend Engineer",
                Status = "active",
                CreatedAt = Now,
                UpdatedAt = Now,
            });
            return Task.CompletedTask;
        });
        return id;
    }

    private async Task<Guid> SeedJobVersionAsync(Guid userId, Guid jobId, int number)
    {
        var id = Guid.NewGuid();
        await SeedAsync(userId, db =>
        {
            db.JobDescriptionVersions.Add(new JobDescriptionVersion
            {
                Id = id,
                JobDescriptionId = jobId,
                VersionNumber = number,
                RawText = "Build APIs.",
                Analysis = "{}",
                AnalysisStatus = "completed",
                ParserVersion = "paste-1",
                PromptVersion = "jd-analysis-1",
                ModelId = "test-economy",
                CreatedAt = Now,
                UpdatedAt = Now,
            });
            return Task.CompletedTask;
        });
        return id;
    }

    private Task SeedBriefAsync(
        Guid userId, Guid jobVersionId, string profileKey, DateTimeOffset createdAt,
        string[]? gaps = null, string[]? requirements = null) =>
        SeedAsync(userId, async db =>
        {
            var profileId = await db.CareerProfiles
                .Where(row => row.ProfileKey == profileKey).Select(row => row.Id).SingleAsync(Ct);
            var content = new PrepBriefContent(
                "fit",
                [.. (requirements ?? []).Select(name => new PrepRequirementView(name, "required", "gap", "", "", "Study."))],
                [.. (gaps ?? []).Select(name => new PrepGapView(name, "high", "Why.", "Study."))],
                [],
                []);
            db.PrepBriefs.Add(new PrepBrief
            {
                Id = Guid.NewGuid(),
                JobDescriptionVersionId = jobVersionId,
                CareerProfileId = profileId,
                InputHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                PromptVersion = "prep-brief-4",
                ModelId = "test-reasoning",
                Content = JsonSerializer.Serialize(content, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                CreatedAt = createdAt,
                UpdatedAt = createdAt,
            });
        });

    private Task SeedReviewedPlanItemAsync(Guid userId, string competencyKey, DateTimeOffset completedAt) =>
        SeedAsync(userId, async db =>
        {
            var profileId = await db.CareerProfiles
                .Where(row => row.ProfileKey == Dotnet).Select(row => row.Id).SingleAsync(Ct);
            var itemId = Guid.NewGuid();
            db.LearningPlanItems.Add(new LearningPlanItem
            {
                Id = itemId,
                CareerProfileId = profileId,
                CompetencyKey = competencyKey,
                Status = "active",
                CreatedAt = completedAt,
                UpdatedAt = completedAt,
            });
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = ReviewQueueRules.SourceLearningPlan,
                ItemKey = ReviewQueueRules.LearningPlanKey(itemId),
                CompletedAt = completedAt,
                NextReviewAt = completedAt.AddDays(1),
            });
        });

    // One ended interview with one evaluated answer: mastery evidence and one Learning Activity event.
    private Task SeedInterviewAsync(Guid userId, string competencyKey, int score, DateTimeOffset at) =>
        SeedAsync(userId, async db =>
        {
            var profile = await db.CareerProfiles.AsNoTracking().SingleAsync(row => row.ProfileKey == Dotnet, Ct);
            var version = await db.CareerProfileVersions.AsNoTracking().SingleAsync(
                row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber, Ct);
            var interviewId = Guid.NewGuid();
            var turnId = Guid.NewGuid();
            db.Interviews.Add(new Interview
            {
                Id = interviewId,
                Status = InterviewStatuses.Ended,
                CareerProfileKey = profile.ProfileKey,
                CareerProfileId = profile.Id,
                CareerProfileVersionId = version.Id,
                ProfileVersionNumber = version.VersionNumber,
                RubricVersion = version.RubricVersion,
                Mode = InterviewModes.Interview,
                Channel = InterviewChannels.Text,
                TargetLevel = InterviewTargetLevels.Mid,
                StartingLevel = InterviewTargetLevels.Mid,
                TargetRoleTitle = "Engineer",
                DurationLimitMinutes = 30,
                Plan = "{}",
                EndedAt = at,
                LastCheckpointAt = at,
                CreatedAt = at,
                UpdatedAt = at,
            });
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = interviewId,
                Sequence = 1,
                Question = "Question?",
                Answer = "Answer.",
                CompetencyKey = competencyKey,
                QuestionType = "concept",
                CreatedAt = at,
                AnsweredAt = at,
            });
            await db.SaveChangesAsync(Ct);
            db.AnswerEvaluations.Add(new AnswerEvaluation
            {
                Id = Guid.NewGuid(),
                InterviewId = interviewId,
                TurnId = turnId,
                JudgedLevel = "mid",
                RubricVersion = version.RubricVersion,
                Scores = $$"""{"dimensions":[{"key":"technical_accuracy","score":{{score}}}]}""",
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-5",
                CreatedAt = at,
                UpdatedAt = at,
            });
        });

    private async Task<List<string>> CompetencyKeysAsync()
    {
        await using var db = factory.CreateDbContext();
        var versionId = await db.CareerProfileVersions.AsNoTracking()
            .Where(version => version.CareerProfile.ProfileKey == Dotnet
                && version.CareerProfile.CurrentVersionNumber == version.VersionNumber)
            .Select(version => version.Id)
            .SingleAsync(Ct);
        return await db.ProfileCompetencies.AsNoTracking()
            .Where(row => row.CareerProfileVersionId == versionId)
            .OrderBy(row => row.SortOrder)
            .Select(row => row.Competency.CompetencyKey)
            .ToListAsync(Ct);
    }

    // A recorded round in the database, because the API accepts no new date in the past.
    private Task SeedRoundAsync(
        Guid userId, Guid jobId, DateOnly date, string status, params (string Key, string? Rating)[] questions) =>
        SeedAsync(userId, db =>
        {
            var id = Guid.NewGuid();
            db.JobInterviews.Add(new JobInterview
            {
                Id = id,
                JobDescriptionId = jobId,
                CareerProfileKey = Dotnet,
                TargetLevel = "mid",
                Label = "Round",
                RoundType = "technical",
                InterviewDate = date,
                Status = status,
                CreatedAt = Now,
                UpdatedAt = Now,
            });
            db.JobInterviewQuestions.AddRange(questions.Select((item, index) => new JobInterviewQuestion
            {
                Id = Guid.NewGuid(),
                JobInterviewId = id,
                Sequence = index + 1,
                Question = "Why?",
                SelfRating = item.Rating,
                CompetencyKey = item.Key,
                QuestionType = "technical",
                CreatedAt = Now,
                UpdatedAt = Now,
            }));
            return Task.CompletedTask;
        });

    private Task SeedCodingAttemptAsync(Guid userId, DateTimeOffset at) =>
        SeedAsync(userId, db =>
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = "keyset-page-filter",
                Language = "csharp",
                CareerProfileKey = Dotnet,
                Code = "x = 1",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{}",
                CreatedAt = at,
            });
            return Task.CompletedTask;
        });
}
