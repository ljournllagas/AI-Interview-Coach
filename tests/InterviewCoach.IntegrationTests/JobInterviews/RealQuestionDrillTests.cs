using System.Globalization;
using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Domain.Documents;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.JobInterviews;

[Collection("api-progress")]
public sealed class RealQuestionDrillTests(ApiFactory factory)
{
    private const string BasePath = "/api/v1/job-interviews";
    private const string Profile = "dotnet-backend-engineer";
    private const string Real = "Real interview question";

    private static readonly DateTimeOffset Now = new(2026, 12, 28, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 29);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly MutableTimeProvider clock = new(Now);
    private readonly FakeAiProvider ai = new() { ModelId = "test-reasoning" };

    [Fact]
    public async Task A_drill_copies_the_question_and_calls_no_ai()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var key = await CompetencyKeyAsync();
        var saved = await SaveAsync(learner, rowId, new
        {
            recordedAt = (DateTimeOffset?)null,
            questions = new[]
            {
                Item("Tell me about a conflict.", type: "behavioral", key: "behavioral.conflict"),
                Item("Tell me about yourself.", type: "behavioral"),
                Item("Design it?", type: "design", key: key),
                Item("Why?", type: "coding"),
                Item("How so?"),
            },
        });
        var expected = new (string Type, string Key, string? Name)[]
        {
            ("behavioral", "behavioral.conflict", "Behavioral: conflict"),
            ("behavioral", "behavioral", "Behavioral"),
            ("scenarioDesign", key, null),
            ("concept", "prep-brief", Real),
            ("concept", "prep-brief", Real),
        };

        foreach (var (question, want) in Questions(saved).Zip(expected))
        {
            var questionId = question.GetProperty("id").GetGuid();
            var response = await DrillAsync(learner, rowId, questionId);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var drill = await ApiClient.ReadJson(response);
            Assert.Equal(
                $"/api/v1/practice-drills/{drill.GetProperty("id").GetGuid()}",
                response.Headers.Location?.OriginalString);
            Assert.Equal("ready", drill.GetProperty("status").GetString());
            Assert.Equal(question.GetProperty("question").GetString(), drill.GetProperty("question").GetString());
            Assert.Equal(want.Type, drill.GetProperty("questionType").GetString());
            Assert.Equal(want.Key, drill.GetProperty("competencyKey").GetString());
            if (want.Name is not null)
            {
                Assert.Equal(want.Name, drill.GetProperty("competencyDisplayName").GetString());
            }

            Assert.Equal(Profile, drill.GetProperty("careerProfileKey").GetString());
            Assert.Equal("senior", drill.GetProperty("targetLevel").GetString());
            Assert.Equal("senior", drill.GetProperty("judgedLevel").GetString());
            Assert.Equal(JsonValueKind.Null, drill.GetProperty("answer").ValueKind);
            Assert.Equal(JsonValueKind.Null, drill.GetProperty("original").ValueKind);
            Assert.Equal("job_interview", drill.GetProperty("sourceKind").GetString());
            Assert.Equal(Real, drill.GetProperty("sourceInterviewTitle").GetString());
            Assert.Equal(rowId, drill.GetProperty("sourceJobInterviewId").GetGuid());
            Assert.Equal(questionId, drill.GetProperty("sourceJobInterviewQuestionId").GetGuid());
            Assert.Equal(JsonValueKind.Null, drill.GetProperty("sourceInterviewId").ValueKind);
            Assert.Equal(JsonValueKind.Null, drill.GetProperty("sourcePrepBriefId").ValueKind);
        }

        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task An_unchanged_unevaluated_drill_is_reused()
    {
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Weak();
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var key = await CompetencyKeyAsync();
        var saved = await SaveAsync(learner, rowId, Record(null, Item("Why?")));
        var questionId = Questions(saved)[0].GetProperty("id").GetGuid();
        var recordedAt = saved.GetProperty("recordedAt").GetDateTimeOffset();

        var first = await DrillIdAsync(learner, rowId, questionId);
        Assert.Equal(first, await DrillIdAsync(learner, rowId, questionId));
        var seen = new List<Guid> { first };
        foreach (var changed in new[]
        {
            Item("Why though?", id: questionId),
            Item("Why though?", id: questionId, type: "design"),
            Item("Why though?", id: questionId, type: "design", key: key),
        })
        {
            clock.Now = clock.Now.AddMinutes(1);
            var next = await SaveAsync(learner, rowId, Record(recordedAt, changed));
            recordedAt = next.GetProperty("recordedAt").GetDateTimeOffset();
            var id = await DrillIdAsync(learner, rowId, questionId);
            Assert.DoesNotContain(id, seen);
            seen.Add(id);
        }

        await AnswerAsync(learner, seen[^1]);
        clock.Now = clock.Now.AddMinutes(1);
        Assert.DoesNotContain(await DrillIdAsync(learner, rowId, questionId), seen);
    }

    [Fact]
    public async Task Two_clicks_at_once_make_one_drill()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var saved = await SaveAsync(learner, rowId, Record(
            null, [.. Enumerable.Range(0, 5).Select(index => Item($"Question {index}?"))]));

        foreach (var question in Questions(saved))
        {
            var questionId = question.GetProperty("id").GetGuid();
            var ids = await Task.WhenAll(
                DrillIdAsync(learner, rowId, questionId), DrillIdAsync(learner, rowId, questionId));
            Assert.Equal(ids[0], ids[1]);
        }

        Assert.Equal(5, await DrillCountAsync(learner.UserId));
    }

    [Fact]
    public async Task A_drill_that_races_a_delete_never_fails()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        for (var round = 0; round < 10; round++)
        {
            var rowId = await CreateRowAsync(learner, Today);
            var saved = await SaveAsync(learner, rowId, Record(null, Item("Gone?")));
            var drill = DrillAsync(learner, rowId, Questions(saved)[0].GetProperty("id").GetGuid());
            var delete = ApiClient.SendAsync(
                learner.Client, HttpMethod.Delete, $"/api/v1/job-interviews/{rowId}", learner.Token, null);

            Assert.Equal(HttpStatusCode.NoContent, (await delete).StatusCode);
            Assert.Contains((await drill).StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.NotFound });
        }
    }

    [Fact]
    public async Task A_drill_needs_consent_a_published_profile_sign_in_and_the_owner()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var otherRow = await CreateRowAsync(learner, Today);
        var saved = await SaveAsync(learner, rowId, Record(null, Item("Why?")));
        var questionId = Questions(saved)[0].GetProperty("id").GetGuid();
        var path = DrillPath(rowId, questionId);

        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.SendAsync(anonymous, HttpMethod.Post, path, null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(learner.Client, HttpMethod.Post, path, null, null)).StatusCode);

        var other = await LearnerAsync(host);
        await AssertFailedAsync(await DrillAsync(other, rowId, questionId), HttpStatusCode.NotFound, "JOB_INTERVIEW_QUESTION_NOT_FOUND");
        await AssertFailedAsync(await DrillAsync(learner, otherRow, questionId), HttpStatusCode.NotFound, "JOB_INTERVIEW_QUESTION_NOT_FOUND");
        await AssertFailedAsync(await DrillAsync(learner, rowId, Guid.NewGuid()), HttpStatusCode.NotFound, "JOB_INTERVIEW_QUESTION_NOT_FOUND");

        await SetConsentAsync(learner.UserId, given: false);
        await AssertFailedAsync(await DrillAsync(learner, rowId, questionId), HttpStatusCode.Forbidden, "CONSENT_REQUIRED");
        await SetConsentAsync(learner.UserId, given: true);
        Assert.Equal(0, await DrillCountAsync(learner.UserId));

        // A cancelled interview can still be practised.
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE job_interviews SET status = 'cancelled' WHERE id = {rowId}", Ct);
        }

        Assert.Equal(HttpStatusCode.Created, (await DrillAsync(learner, rowId, questionId)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_profile_with_no_published_version_gives_not_found(bool withRetiredVersion)
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var saved = await SaveAsync(learner, rowId, Record(null, Item("Why?")));
        var questionId = Questions(saved)[0].GetProperty("id").GetGuid();
        var profileId = Guid.NewGuid();
        var profileKey = $"temp-{profileId:N}";
        try
        {
            await using (var db = factory.CreateDbContext())
            {
                await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO career_profiles (
                        id, profile_key, display_name, description, lifecycle_status,
                        current_version_number, created_at, updated_at)
                    VALUES ({profileId}, {profileKey}, 'Temp Profile', '', 'planned', NULL, {Now}, {Now});
                    UPDATE job_interviews SET career_profile_key = {profileKey} WHERE id = {rowId};
                    """,
                    Ct);
                if (withRetiredVersion)
                {
                    await db.Database.ExecuteSqlAsync(
                        $"""
                        INSERT INTO career_profile_versions (
                            id, career_profile_id, version_number, status, display_name, description,
                            question_blueprint, rubric_definition, rubric_version, coding_capabilities,
                            change_notes, content_hash, published_at, created_at)
                        VALUES ({Guid.NewGuid()}, {profileId}, 1, 'retired', 'Old', '', {"{}"}::jsonb,
                            {"{}"}::jsonb, 'r1', '[]'::jsonb, NULL, {new string('a', 64)}, {Now}, {Now});
                        UPDATE career_profiles SET current_version_number = 1 WHERE id = {profileId};
                        """,
                        Ct);
                }
            }

            await AssertFailedAsync(await DrillAsync(learner, rowId, questionId), HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND");
        }
        finally
        {
            await using var cleanup = factory.CreateDbContext();
            await cleanup.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM career_profile_versions WHERE career_profile_id = {profileId};
                DELETE FROM career_profiles WHERE id = {profileId};
                """,
                Ct);
        }
    }

    [Fact]
    public async Task The_answer_note_and_result_never_reach_a_prompt()
    {
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Weak();
        ai.Respond = _ => new PrepBriefModel(
            "Strong backend fit.",
            [new PrepRequirementModel("C# and .NET", "required", "strong", "Six years.", "No evidence yet.", "Keep an example ready.")],
            [new PrepGapModel("Distributed systems", "high", "No report evidence yet.", "Study queues.")],
            [new PrepQuestionModel("How do you handle retries?", "technical", "Reliability")],
            ["Practise retry and idempotency."]);
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var saved = await SaveAsync(learner, rowId, new
        {
            result = "withdrew",
            notes = "MARKER-NOTE",
            recordedAt = (DateTimeOffset?)null,
            questions = new[] { new { question = "What is MARKER-QUESTION?", myAnswer = "MARKER-ANSWER", selfRating = "went_badly" } },
        });
        var drillId = await DrillIdAsync(learner, rowId, Questions(saved)[0].GetProperty("id").GetGuid());
        await AnswerAsync(learner, drillId);
        // The row belongs to the job of the brief, so a brief that read its rows would show a marker.
        var jobId = await SeedJobVersionAsync(learner.UserId);
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE job_interviews SET job_description_id = {jobId} WHERE id = {rowId}", Ct);
        }

        var brief = await ApiClient.SendAsync(
            learner.Client, HttpMethod.Post, $"/api/v1/job-descriptions/{jobId}/prep-briefs", learner.Token,
            new { careerProfileKey = Profile });

        Assert.Equal(HttpStatusCode.Created, brief.StatusCode);
        Assert.Equal(2, ai.CallCount);
        Assert.Contains("MARKER-QUESTION", ai.Calls[1].UserContent);
        Assert.All(ai.Calls, call =>
        {
            foreach (var secret in new[] { "MARKER-ANSWER", "MARKER-NOTE", "withdrew" })
            {
                Assert.DoesNotContain(secret, call.UserContent);
                Assert.DoesNotContain(secret, call.SystemInstruction);
            }
        });
    }

    [Fact]
    public async Task Review_library_and_activity_show_real_question_drills()
    {
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Weak();
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var saved = await SaveAsync(learner, rowId, Record(
            null,
            Item("Why?"),
            Item("Tell me about yourself.", type: "behavioral"),
            Item("Tell me about a conflict.", type: "behavioral", key: "behavioral.conflict")));
        var questionIds = Questions(saved).Select(item => item.GetProperty("id").GetGuid()).ToList();

        var older = await DrillIdAsync(learner, rowId, questionIds[0]);
        await AnswerAsync(learner, older);
        clock.Now = clock.Now.AddMinutes(1);
        var newest = await DrillIdAsync(learner, rowId, questionIds[0]);
        await AnswerAsync(learner, newest);
        var bare = await DrillIdAsync(learner, rowId, questionIds[1]);
        await AnswerAsync(learner, bare);
        var theme = await DrillIdAsync(learner, rowId, questionIds[2]);
        await AnswerAsync(learner, theme);

        var review = (await GetAsync(learner, "/api/v1/review")).GetProperty("items").EnumerateArray()
            .ToDictionary(item => item.GetProperty("practiceDrillId").GetGuid());
        Assert.Equal(new[] { newest, bare, theme }.Order(), review.Keys.Order());
        Assert.Equal(JsonValueKind.Null, review[newest].GetProperty("competencyKey").ValueKind);
        Assert.Equal("behavioral", review[bare].GetProperty("competencyKey").GetString());
        var names = new Dictionary<Guid, string> { [newest] = Real, [bare] = "Behavioral", [theme] = "Behavioral: conflict" };
        Assert.All(names, name => Assert.Equal(name.Value, review[name.Key].GetProperty("competencyDisplayName").GetString()));

        var library = (await GetAsync(learner, "/api/v1/answer-library")).GetProperty("practiceDrills").EnumerateArray()
            .ToDictionary(item => item.GetProperty("drillId").GetGuid());
        Assert.Equal(4, library.Count);
        Assert.All(library.Values, item =>
        {
            Assert.Equal("job_interview", item.GetProperty("sourceKind").GetString());
            Assert.Equal($"/job-interviews/{rowId}/record", item.GetProperty("sourceDeepLink").GetString());
        });
        Assert.All(names, name => Assert.Equal(name.Value, library[name.Key].GetProperty("competencyDisplayName").GetString()));

        var activity = await GetAsync(learner, "/api/v1/progress/activity");
        Assert.Equal(4, activity.GetProperty("counts").GetProperty("practiceDrills").GetInt32());
    }

    [Fact]
    public async Task Only_an_evaluated_drill_changes_mastery()
    {
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Weak();
        using var host = Host();
        var learner = await LearnerAsync(host);
        var rowId = await CreateRowAsync(learner, Today);
        var planRow = await CreateRowAsync(learner, Today.AddDays(14));
        var key = await CompetencyKeyAsync();
        var before = await MasteryAsync(learner, planRow, key);

        var saved = await SaveAsync(learner, rowId, new
        {
            result = "rejected",
            recordedAt = (DateTimeOffset?)null,
            questions = new[] { new { question = "Why?", competencyKey = key, selfRating = "went_badly" } },
        });

        Assert.Equal(before, await MasteryAsync(learner, planRow, key));
        await AnswerAsync(learner, await DrillIdAsync(learner, rowId, Questions(saved)[0].GetProperty("id").GetGuid()));
        Assert.NotEqual(before, await MasteryAsync(learner, planRow, key));
    }

    private sealed record Learner(HttpClient Client, string Token, Guid UserId);

    private static object Item(string question, Guid? id = null, string? type = null, string? key = null) =>
        new { id, question, questionType = type, competencyKey = key };

    private static object Record(DateTimeOffset? recordedAt, params object[] questions) => new { recordedAt, questions };

    private static string DrillPath(Guid rowId, Guid questionId) =>
        $"{BasePath}/{rowId}/questions/{questionId}/practice-drills";

    private static List<JsonElement> Questions(JsonElement record) =>
        [.. record.GetProperty("questions").EnumerateArray()];

    private static EvaluationModel Weak() => new(
        [new EvaluationDimensionModel("technical_accuracy", null, 4m, true, "Thin.")],
        [],
        ["Add detail."],
        "Better.",
        null,
        [])
    {
        Star = new StarModel(
            new StarPartModel("weak", "a"), new StarPartModel("weak", "b"),
            new StarPartModel("weak", "c"), new StarPartModel("weak", "d"), "own", false),
    };

    private WebApplicationFactory<Program> Host() =>
        factory.WithDocumentFakes(ai, new InMemoryDocumentStorage()).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));

    private async Task<Learner> LearnerAsync(WebApplicationFactory<Program> host)
    {
        var email = $"real-question-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        var selected = await ApiClient.SendAsync(
            client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
            new { profileKeys = new[] { Profile }, primaryProfileKey = Profile });
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        await SetConsentAsync(userId, given: true);
        return new Learner(client, token, userId);
    }

    private async Task SetConsentAsync(Guid userId, bool given)
    {
        await using var db = factory.CreateDbContext();
        DateTimeOffset? at = given ? Now : null;
        var changed = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE app_settings SET ai_consent_at = {at}, ai_consent_version = '2026-12-24-leaderboards',
                ai_consent_withdrawn_at = NULL WHERE user_id = {userId}
            """,
            Ct);
        Assert.Equal(1, changed);
    }

    private static async Task<Guid> CreateRowAsync(Learner learner, DateOnly date)
    {
        var response = await ApiClient.SendAsync(learner.Client, HttpMethod.Post, BasePath, learner.Token, new
        {
            careerProfileKey = Profile,
            targetLevel = "senior",
            label = "Technical interview",
            roundType = "technical",
            interviewDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> SaveAsync(Learner learner, Guid id, object body)
    {
        var response = await ApiClient.SendAsync(
            learner.Client, HttpMethod.Put, $"{BasePath}/{id}/record", learner.Token, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static Task<HttpResponseMessage> DrillAsync(Learner learner, Guid rowId, Guid questionId) =>
        ApiClient.SendAsync(learner.Client, HttpMethod.Post, DrillPath(rowId, questionId), learner.Token, null);

    private static async Task<Guid> DrillIdAsync(Learner learner, Guid rowId, Guid questionId)
    {
        var response = await DrillAsync(learner, rowId, questionId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("id").GetGuid();
    }

    private static async Task AnswerAsync(Learner learner, Guid drillId)
    {
        var response = await ApiClient.SendAsync(
            learner.Client, HttpMethod.Post, $"/api/v1/practice-drills/{drillId}/answers", learner.Token,
            new { answerId = Guid.NewGuid().ToString(), text = "I would measure first." });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("evaluated", (await ApiClient.ReadJson(response)).GetProperty("status").GetString());
    }

    private static async Task<JsonElement> GetAsync(Learner learner, string path)
    {
        var response = await learner.Client.GetAsync(path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertFailedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    // The mastery score that the plan of a future row shows for the competency; -1 while there is none.
    private static async Task<int> MasteryAsync(Learner learner, Guid planRow, string key)
    {
        var scores = new List<int>();
        Find(await GetAsync(learner, $"{BasePath}/{planRow}/plan"));
        Assert.NotEmpty(scores);
        return scores[0];

        void Find(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    Find(item);
                }
            }
            else if (element.ValueKind == JsonValueKind.Object)
            {
                if (element.TryGetProperty("key", out var found) && found.GetString() == key
                    && element.TryGetProperty("masteryScore", out var score))
                {
                    scores.Add(score.ValueKind == JsonValueKind.Null ? -1 : score.GetInt32());
                }

                foreach (var property in element.EnumerateObject())
                {
                    Find(property.Value);
                }
            }
        }
    }

    private async Task<string> CompetencyKeyAsync()
    {
        await using var db = factory.CreateDbContext();
        var versionId = await db.CareerProfileVersions.AsNoTracking()
            .Where(version => version.CareerProfile.ProfileKey == Profile
                && version.CareerProfile.CurrentVersionNumber == version.VersionNumber)
            .Select(version => version.Id)
            .SingleAsync(Ct);
        return await db.ProfileCompetencies.AsNoTracking()
            .Where(row => row.CareerProfileVersionId == versionId)
            .OrderBy(row => row.SortOrder)
            .Select(row => row.Competency.CompetencyKey)
            .FirstAsync(Ct);
    }

    private async Task<int> DrillCountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.PracticeDrills.CountAsync(Ct);
    }

    private async Task<Guid> SeedJobVersionAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var jobId = Guid.NewGuid();
        db.JobDescriptions.Add(new JobDescription
        {
            Id = jobId,
            Title = "Backend Engineer",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        db.JobDescriptionVersions.Add(new JobDescriptionVersion
        {
            Id = Guid.NewGuid(),
            JobDescriptionId = jobId,
            VersionNumber = 1,
            RawText = "Build APIs.",
            Analysis = """{"title":"Backend Engineer"}""",
            AnalysisStatus = "completed",
            ParserVersion = "paste-1",
            PromptVersion = "jd-analysis-1",
            ModelId = "test-economy",
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        await db.SaveChangesAsync(Ct);
        return jobId;
    }
}
