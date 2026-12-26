using System.Globalization;
using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.JobInterviews;

[Collection("api-progress")]
public sealed class InterviewRecordApiTests(ApiFactory factory)
{
    private const string BasePath = "/api/v1/job-interviews";
    private const string Profile = "dotnet-backend-engineer";
    private const string DateLocked = "This interview has a record, so its date cannot change. Add the next round instead.";

    // 00:30 on 2026-12-29 in Manila, still 2026-12-28 in UTC.
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 29);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly MutableTimeProvider clock = new(Now);

    [Fact]
    public async Task A_new_row_reads_an_empty_record_and_a_save_fills_it()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);

        var empty = await ReadAsync(learner, id);
        Assert.Equal(id, empty.GetProperty("id").GetGuid());
        Assert.Equal("Technical interview", empty.GetProperty("label").GetString());
        Assert.Equal(Profile, empty.GetProperty("careerProfileKey").GetString());
        Assert.Equal("mid", empty.GetProperty("targetLevel").GetString());
        Assert.Equal(Day(Today), empty.GetProperty("interviewDate").GetString());
        Assert.Equal("planned", empty.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("jobDescriptionId").ValueKind);
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("recordedAt").ValueKind);
        Assert.Empty(Questions(empty));

        var saved = await SaveAsync(learner, id, new
        {
            result = "waiting",
            notes = "Two rounds left.",
            recordedAt = (DateTimeOffset?)null,
            questions = new[]
            {
                Item("  How do you tune a slow query?  ", myAnswer: "", selfRating: "went_badly"),
                Item("Design a rate limiter.", questionType: "design", myAnswer: "Token bucket."),
            },
        });

        Assert.Equal("done", saved.GetProperty("status").GetString());
        Assert.Equal("waiting", saved.GetProperty("result").GetString());
        Assert.Equal("Two rounds left.", saved.GetProperty("notes").GetString());
        Assert.Equal(Now, saved.GetProperty("recordedAt").GetDateTimeOffset());
        var questions = Questions(saved);
        Assert.Equal(
            ["How do you tune a slow query?", "Design a rate limiter."],
            questions.Select(item => item.GetProperty("question").GetString()));
        Assert.Equal(JsonValueKind.Null, questions[0].GetProperty("myAnswer").ValueKind);
        Assert.Equal("went_badly", questions[0].GetProperty("selfRating").GetString());
        Assert.Equal("technical", questions[0].GetProperty("questionType").GetString());
        Assert.Equal("Token bucket.", questions[1].GetProperty("myAnswer").GetString());
        Assert.Equal("design", questions[1].GetProperty("questionType").GetString());
        Assert.False(questions[0].GetProperty("hasPracticeDrill").GetBoolean());

        var read = await ReadAsync(learner, id);
        Assert.Equal(saved.GetRawText(), read.GetRawText());
        var list = await ApiClient.ReadJson(await learner.Client.GetAsync(BasePath, Ct));
        Assert.Equal(Now, Assert.Single(list.EnumerateArray()).GetProperty("recordedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Two_saves_in_a_row_work_and_an_old_version_changes_nothing()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);
        clock.Now = Now.AddTicks(7);

        var first = await SaveAsync(learner, id, Record(null, Item("First question?")));
        var firstAt = first.GetProperty("recordedAt").GetDateTimeOffset();
        var questionId = Questions(first)[0].GetProperty("id").GetGuid();
        var second = await SaveAsync(learner, id, Record(firstAt, Item("First question?", id: questionId)));
        var secondAt = second.GetProperty("recordedAt").GetDateTimeOffset();
        Assert.True(secondAt > firstAt);
        await SaveAsync(learner, id, Record(secondAt, Item("First question?", id: questionId)));
        var current = (await ReadAsync(learner, id)).GetRawText();

        // An old tab and an old "Skip".
        foreach (var stale in new[] { Record(firstAt), Record(null) })
        {
            await AssertFailedAsync(await PutAsync(learner, id, stale), HttpStatusCode.Conflict, "JOB_INTERVIEW_RECORD_CHANGED");
        }

        Assert.Equal(current, (await ReadAsync(learner, id)).GetRawText());
    }

    [Fact]
    public async Task A_save_updates_by_id_and_deletes_a_missing_question_with_its_drill()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);
        var first = await SaveAsync(learner, id, Record(null, Item("Keep me?"), Item("Drop me?")));
        var kept = Questions(first)[0].GetProperty("id").GetGuid();
        var dropped = Questions(first)[1].GetProperty("id").GetGuid();
        await SeedDrillAsync(learner.UserId, kept);
        await SeedDrillAsync(learner.UserId, dropped);
        var recordedAt = first.GetProperty("recordedAt").GetDateTimeOffset();
        Assert.All(Questions(await ReadAsync(learner, id)), item => Assert.True(item.GetProperty("hasPracticeDrill").GetBoolean()));

        foreach (var (items, field) in new (object[], string)[]
        {
            ([Item("Keep me?", id: kept), Item("Unknown?", id: Guid.NewGuid())], "questions[1].id"),
            ([Item("Keep me?", id: kept), Item("Twice?", id: kept)], "questions[1].id"),
        })
        {
            await AssertInvalidAsync(await PutAsync(learner, id, Record(recordedAt, items)), field);
        }

        Assert.Equal(2, Questions(await ReadAsync(learner, id)).Count);

        var saved = await SaveAsync(learner, id, Record(recordedAt, Item("New one?"), Item("Keep me, edited?", id: kept)));

        var questions = Questions(saved);
        Assert.Equal(
            ["New one?", "Keep me, edited?"],
            questions.Select(item => item.GetProperty("question").GetString()));
        Assert.Equal(kept, questions[1].GetProperty("id").GetGuid());
        Assert.True(questions[1].GetProperty("hasPracticeDrill").GetBoolean());
        Assert.Equal([(Guid?)kept], await DrillSourcesAsync(learner.UserId));
    }

    public static TheoryData<string, object> InvalidRecords() => new()
    {
        { "result", new { result = "ghosted", recordedAt = (DateTimeOffset?)null, questions = Array.Empty<object>() } },
        { "notes", new { notes = new string('n', 2001), recordedAt = (DateTimeOffset?)null, questions = Array.Empty<object>() } },
        { "questions", new { recordedAt = (DateTimeOffset?)null } },
        { "questions", new { recordedAt = (DateTimeOffset?)null, questions = (object[]?)null } },
        { "questions", Record(null, [.. Enumerable.Range(0, 31).Select(index => Item($"Question {index}?"))]) },
        { "questions[0].question", Record(null, Item("   ")) },
        { "questions[0].question", Record(null, Item(new string('q', 1001))) },
        { "questions[0].question", Record(null, [null!]) },
        { "questions[0].myAnswer", Record(null, Item("Why?", myAnswer: new string('a', 2001))) },
        { "questions[0].selfRating", Record(null, Item("Why?", selfRating: "meh")) },
        { "questions[0].questionType", Record(null, Item("Why?", questionType: "trivia")) },
        { "questions[0].competencyKey", Record(null, Item("Why?", competencyKey: "not-a-competency")) },
    };

    [Theory]
    [MemberData(nameof(InvalidRecords))]
    public async Task Each_invalid_value_is_named_and_writes_nothing(string field, object body)
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);

        await AssertInvalidAsync(await PutAsync(learner, id, body), field);

        var record = await ReadAsync(learner, id);
        Assert.Equal(JsonValueKind.Null, record.GetProperty("recordedAt").ValueKind);
        Assert.Empty(Questions(record));
    }

    [Fact]
    public async Task The_limits_of_a_record_pass()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);

        var saved = await SaveAsync(learner, id, new
        {
            notes = new string('n', 2000),
            recordedAt = (DateTimeOffset?)null,
            questions = Enumerable.Range(0, 30)
                .Select(_ => Item(new string('q', 1000), myAnswer: new string('a', 2000))).ToArray(),
        });

        Assert.Equal(30, Questions(saved).Count);
    }

    [Fact]
    public async Task A_future_or_cancelled_row_reads_but_does_not_save()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var future = await CreateAsync(learner, Today.AddDays(1));
        var cancelled = await CreateAsync(learner, Today);
        Assert.Equal(HttpStatusCode.OK, (await UpdateRowAsync(learner, cancelled, Today, "cancelled")).StatusCode);

        await AssertFailedAsync(await PutAsync(learner, future, Record(null)), HttpStatusCode.Conflict, "JOB_INTERVIEW_NOT_YET");
        await AssertFailedAsync(await PutAsync(learner, cancelled, Record(null)), HttpStatusCode.Conflict, "JOB_INTERVIEW_CANCELLED");

        Assert.Equal("planned", (await ReadAsync(learner, future)).GetProperty("status").GetString());
        Assert.Equal("cancelled", (await ReadAsync(learner, cancelled)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_server_sets_the_competency_of_each_question()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);
        var options = await CompetencyOptionsAsync();
        var target = options[^1];
        var asked = $"{target.DisplayName} {target.Description}";
        var matched = PrepBriefCompetencyMatcher.Match(asked, options)!.Key;
        var other = options.First(option => option.Key != matched).Key;

        var saved = await SaveAsync(learner, id, Record(
            null,
            Item(asked, questionType: "behavioral", competencyKey: "behavioral.conflict"),
            Item(asked, questionType: "behavioral"),
            Item(asked, questionType: "behavioral", competencyKey: "behavioral.nope"),
            Item(asked, questionType: "behavioral", competencyKey: target.Key),
            Item(asked, competencyKey: "behavioral.conflict"),
            Item(asked),
            Item("Why?"),
            Item(asked, questionType: "coding", competencyKey: other),
            Item("Why?", competencyKey: "behavioral")));

        Assert.Equal(
            ["behavioral.conflict", "behavioral", "behavioral", "behavioral", matched, matched, null, other, null],
            Questions(saved).Select(item => item.GetProperty("competencyKey").GetString()));
    }

    [Fact]
    public async Task A_stored_key_stays_accepted_after_the_profile_is_retired()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);
        var options = await CompetencyOptionsAsync();
        var first = await SaveAsync(learner, id, Record(null, Item("Why?", competencyKey: options[0].Key)));
        var questionId = Questions(first)[0].GetProperty("id").GetGuid();
        var recordedAt = first.GetProperty("recordedAt").GetDateTimeOffset();

        await SetLifecycleAsync("retired");
        try
        {
            await AssertInvalidAsync(
                await PutAsync(learner, id, Record(recordedAt, Item("Why?", id: questionId, competencyKey: options[1].Key))),
                "questions[0].competencyKey");

            var saved = await SaveAsync(learner, id, Record(
                recordedAt,
                Item("Why?", id: questionId, competencyKey: options[0].Key),
                Item($"{options[0].DisplayName}")));

            Assert.Equal(
                [options[0].Key, null],
                Questions(saved).Select(item => item.GetProperty("competencyKey").GetString()));
        }
        finally
        {
            await SetLifecycleAsync("active");
        }
    }

    [Fact]
    public async Task Record_routes_need_sign_in_the_antiforgery_token_and_the_owner()
    {
        using var host = Host();
        var owner = await LearnerAsync(host);
        var id = await CreateAsync(owner, Today);
        var path = $"{BasePath}/{id}/record";
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(path, Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(anonymous, HttpMethod.Put, path, null, Record(null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ApiClient.SendAsync(owner.Client, HttpMethod.Put, path, null, Record(null))).StatusCode);

        var other = await LearnerAsync(host);
        await AssertFailedAsync(await other.Client.GetAsync(path, Ct), HttpStatusCode.NotFound, "JOB_INTERVIEW_NOT_FOUND");
        await AssertFailedAsync(await PutAsync(other, id, Record(null)), HttpStatusCode.NotFound, "JOB_INTERVIEW_NOT_FOUND");
        Assert.Equal(JsonValueKind.Null, (await ReadAsync(owner, id)).GetProperty("recordedAt").ValueKind);
    }

    [Fact]
    public async Task The_date_of_a_recorded_row_cannot_change()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);
        await SaveAsync(learner, id, Record(null));

        var moved = await UpdateRowAsync(learner, id, Today.AddDays(3), "planned");
        Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
        var problem = await ApiClient.ReadJson(moved);
        Assert.Equal("JOB_INTERVIEW_RECORDED", problem.GetProperty("code").GetString());
        Assert.Equal(DateLocked, problem.GetProperty("detail").GetString());

        Assert.Equal(HttpStatusCode.OK, (await UpdateRowAsync(learner, id, Today, "done", label: "Panel")).StatusCode);
        Assert.Equal(Day(Today), (await ReadAsync(learner, id)).GetProperty("interviewDate").GetString());

        // An old tab that still asks "How did it go?" cannot plan a recorded row again.
        Assert.Equal(HttpStatusCode.OK, (await UpdateRowAsync(learner, id, Today, "planned")).StatusCode);
        Assert.Equal("done", (await ReadAsync(learner, id)).GetProperty("status").GetString());
    }

    [Theory]
    [InlineData(0, "done")]
    [InlineData(0, "cancelled")]
    [InlineData(3, "done")]
    public async Task A_new_date_on_a_done_row_without_a_record_plans_it_again_from_today(
        int days, string sent)
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today.AddDays(2));
        Assert.Equal(HttpStatusCode.OK, (await UpdateRowAsync(learner, id, Today.AddDays(2), "done")).StatusCode);
        Assert.Equal("done", (await ReadAsync(learner, id)).GetProperty("status").GetString());

        var moved = await UpdateRowAsync(learner, id, Today.AddDays(days), sent);

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal("planned", (await ApiClient.ReadJson(moved)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Writes_of_one_row_at_the_same_time_wait_for_each_other()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);

        for (var round = 0; round < 5; round++)
        {
            var id = await CreateAsync(learner, Today);
            var saves = await Task.WhenAll(
                PutAsync(learner, id, Record(null, Item("One?"))),
                PutAsync(learner, id, Record(null, Item("Two?"))));
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], saves.Select(item => item.StatusCode).Order());

            // The save wins and locks the date, or the move wins and the record is not open yet.
            var moving = await CreateAsync(learner, Today);
            var crossed = await Task.WhenAll(
                PutAsync(learner, moving, Record(null)),
                UpdateRowAsync(learner, moving, Today.AddDays(3), "planned"));
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], crossed.Select(item => item.StatusCode).Order());

            // The save finds the row, or finds nothing; it never fails on a row that is deleted under it.
            var deleting = await CreateAsync(learner, Today);
            var save = PutAsync(learner, deleting, Record(null, Item("Gone?")));
            var delete = ApiClient.SendAsync(learner.Client, HttpMethod.Delete, $"{BasePath}/{deleting}", learner.Token, null);
            Assert.Equal(HttpStatusCode.NoContent, (await delete).StatusCode);
            Assert.Contains((await save).StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.NotFound });
        }
    }

    [Fact]
    public async Task A_stored_theme_key_is_no_key_for_another_type()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);
        var first = await SaveAsync(learner, id, Record(
            null, Item("Why?", questionType: "behavioral", competencyKey: "behavioral.conflict")));
        var questionId = Questions(first)[0].GetProperty("id").GetGuid();

        var saved = await SaveAsync(learner, id, Record(
            first.GetProperty("recordedAt").GetDateTimeOffset(),
            Item("Why?", id: questionId, questionType: "technical", competencyKey: "behavioral.conflict")));

        Assert.Equal(JsonValueKind.Null, Questions(saved)[0].GetProperty("competencyKey").ValueKind);
    }

    [Fact]
    public async Task A_nul_character_is_removed_from_every_text()
    {
        using var host = Host();
        var learner = await LearnerAsync(host);
        var id = await CreateAsync(learner, Today);

        var saved = await SaveAsync(learner, id, new
        {
            notes = "no\0te",
            recordedAt = (DateTimeOffset?)null,
            questions = new[] { Item("Wh\0y?", myAnswer: "a\0b") },
        });

        Assert.Equal("note", saved.GetProperty("notes").GetString());
        Assert.Equal("Why?", Questions(saved)[0].GetProperty("question").GetString());
        Assert.Equal("ab", Questions(saved)[0].GetProperty("myAnswer").GetString());
    }

    private sealed record Learner(HttpClient Client, string Token, Guid UserId);

    private static object Item(
        string question,
        Guid? id = null,
        string? myAnswer = null,
        string? selfRating = null,
        string? competencyKey = null,
        string? questionType = null) => new { id, question, myAnswer, selfRating, competencyKey, questionType };

    private static object Record(DateTimeOffset? recordedAt, params object[] questions) => new { recordedAt, questions };

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static List<JsonElement> Questions(JsonElement record) =>
        [.. record.GetProperty("questions").EnumerateArray()];

    private WebApplicationFactory<Program> Host() =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<TimeProvider>(clock)));

    private async Task<Learner> LearnerAsync(WebApplicationFactory<Program> host)
    {
        var email = $"interview-record-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        var selected = await ApiClient.SendAsync(
            client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
            new { profileKeys = new[] { Profile }, primaryProfileKey = Profile });
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        return new Learner(client, token, userId);
    }

    private static object Row(DateOnly date, string status, string label) => new
    {
        careerProfileKey = Profile,
        targetLevel = "mid",
        label,
        roundType = "technical",
        interviewDate = Day(date),
        status,
    };

    private static async Task<Guid> CreateAsync(Learner learner, DateOnly date)
    {
        var response = await ApiClient.SendAsync(
            learner.Client, HttpMethod.Post, BasePath, learner.Token, Row(date, "planned", "Technical interview"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> UpdateRowAsync(
        Learner learner, Guid id, DateOnly date, string status, string label = "Technical interview") =>
        ApiClient.SendAsync(learner.Client, HttpMethod.Put, $"{BasePath}/{id}", learner.Token, Row(date, status, label));

    private static async Task<JsonElement> ReadAsync(Learner learner, Guid id)
    {
        var response = await learner.Client.GetAsync($"{BasePath}/{id}/record", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static Task<HttpResponseMessage> PutAsync(Learner learner, Guid id, object body) =>
        ApiClient.SendAsync(learner.Client, HttpMethod.Put, $"{BasePath}/{id}/record", learner.Token, body);

    private static async Task<JsonElement> SaveAsync(Learner learner, Guid id, object body)
    {
        var response = await PutAsync(learner, id, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertFailedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ApiClient.ReadJson(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(property => property.Name));
    }

    private async Task<List<PrepBriefCompetencyOption>> CompetencyOptionsAsync()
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
            .Select(row => new PrepBriefCompetencyOption(
                row.Competency.CompetencyKey, row.Competency.DisplayName, row.Competency.Description,
                row.LevelExpectations, row.SortOrder))
            .ToListAsync(Ct);
    }

    private async Task SetLifecycleAsync(string status)
    {
        await using var db = factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == Profile, Ct);
        profile.LifecycleStatus = status;
        await db.SaveChangesAsync(Ct);
    }

    private async Task SeedDrillAsync(Guid userId, Guid questionId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var version = await db.CareerProfileVersions.AsNoTracking()
            .FirstAsync(item => item.CareerProfile.ProfileKey == Profile, Ct);
        db.PracticeDrills.Add(new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceJobInterviewQuestionId = questionId,
            CareerProfileId = version.CareerProfileId,
            CareerProfileVersionId = version.Id,
            Question = "Seeded",
            CompetencyKey = "prep-brief",
            QuestionType = "concept",
            TargetLevel = "mid",
            JudgedLevel = "mid",
            CreatedAt = Now,
            UpdatedAt = Now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<List<Guid?>> DrillSourcesAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.PracticeDrills.Select(drill => drill.SourceJobInterviewQuestionId).ToListAsync(Ct);
    }
}
