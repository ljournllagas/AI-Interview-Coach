using System.Net;
using System.Text.Json;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.IntegrationTests.Certificates;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.KnowledgeChecks;

[Collection("api-progress")]
public sealed class KnowledgeCheckAnswerTests(ApiFactory factory) : IAsyncLifetime
{
    private const string DotNet = "dotnet-backend-engineer";
    private const string Setting = "Features:KnowledgeChecks";
    private const string Path = "/api/v1/knowledge-check-attempts";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await ClearAsync();

    public async ValueTask DisposeAsync() => await ClearAsync();

    [Fact]
    public async Task A_save_is_stored_and_a_later_save_replaces_it()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var question = (await PaperAsync(userId, id)).Questions[0];

        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(client, token, id, question.Id, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SaveAsync(client, token, id, question.Id, 2)).StatusCode);

        var view = await ReadAsync(client, id);
        Assert.Equal(2, view.GetProperty("answers").GetProperty(question.Id).GetInt32());
        var status = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/knowledge-checks/{DotNet}", Ct));
        Assert.Equal(1, status.GetProperty("openAttempt").GetProperty("answered").GetInt32());
    }

    [Fact]
    public async Task Two_saves_at_once_keep_both_answers()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var questions = (await PaperAsync(userId, id)).Questions;

        await using var holder = factory.CreateDbContext();
        await using var held = await holder.Database.BeginTransactionAsync(Ct);
        await ScoreEventWriter.LockAsync(holder, userId, Ct);
        var first = SaveAsync(client, token, id, questions[0].Id, 1);
        var second = SaveAsync(client, token, id, questions[1].Id, 2);
        await CertificateEndpointTests.WaitForBlockedAsync(factory);
        Assert.False(first.IsCompleted);
        await held.CommitAsync(Ct);

        Assert.All(await Task.WhenAll(first, second), response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        var answers = (await ReadAsync(client, id)).GetProperty("answers");
        Assert.Equal(1, answers.GetProperty(questions[0].Id).GetInt32());
        Assert.Equal(2, answers.GetProperty(questions[1].Id).GetInt32());
    }

    [Fact]
    public async Task An_open_attempt_shows_questions_and_no_answers()
    {
        using var host = Host();
        var (client, token, _) = await SignInAsync(host);
        var id = await StartAsync(client, token);

        var response = await client.GetAsync($"{Path}/{id}", Ct);
        var raw = await response.Content.ReadAsStringAsync(Ct);
        var view = JsonDocument.Parse(raw).RootElement;

        Assert.Equal(30, view.GetProperty("questions").GetArrayLength());
        Assert.True(view.GetProperty("offered").GetBoolean());
        Assert.Equal(JsonValueKind.Null, view.GetProperty("result").ValueKind);
        Assert.Equal(JsonValueKind.Null, view.GetProperty("submittedAt").ValueKind);
        Assert.DoesNotContain("correctIndex", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("explanation", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Submit_grades_the_sent_answers()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var paper = await PaperAsync(userId, id);

        // A stored answer does not count when the submit sends another one.
        var question = paper.Questions[0];
        await SaveAsync(client, token, id, question.Id, Wrong(question));
        var response = await SubmitAsync(client, token, id, Answers(paper, correct: 24));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var view = await ApiClient.ReadJson(response);
        Assert.NotEqual(JsonValueKind.Null, view.GetProperty("submittedAt").ValueKind);
        Assert.Empty(view.GetProperty("questions").EnumerateArray());
        Assert.Empty(view.GetProperty("answers").EnumerateObject());
        var result = view.GetProperty("result");
        Assert.True(result.GetProperty("passed").GetBoolean());
        Assert.Equal(24, result.GetProperty("correctCount").GetInt32());
        Assert.Equal(30, result.GetProperty("questionCount").GetInt32());
        var wrong = result.GetProperty("wrong").EnumerateArray().ToList();
        Assert.Equal(6, wrong.Count);
        Assert.All(wrong, entry =>
        {
            var asked = paper.Questions.Single(item => item.Id == entry.GetProperty("questionId").GetString());
            Assert.Equal(Wrong(asked), entry.GetProperty("chosen").GetInt32());
            Assert.Equal(asked.CorrectIndex, entry.GetProperty("correct").GetInt32());
            Assert.Equal(asked.Explanation, entry.GetProperty("explanation").GetString());
            Assert.Equal(asked.Source.Url, entry.GetProperty("source").GetProperty("url").GetString());
        });
        var competencies = result.GetProperty("competencies").EnumerateArray().ToList();
        Assert.Equal(30, competencies.Sum(item => item.GetProperty("total").GetInt32()));
        Assert.Equal(24, competencies.Sum(item => item.GetProperty("correct").GetInt32()));
        Assert.All(competencies, item => Assert.True(item.GetProperty("inLatestProfile").GetBoolean()));

        var (other, otherToken, otherId) = await SignInAsync(host);
        var otherAttempt = await StartAsync(other, otherToken);
        var failed = await ApiClient.ReadJson(
            await SubmitAsync(other, otherToken, otherAttempt, Answers(await PaperAsync(otherId, otherAttempt), correct: 23)));
        Assert.False(failed.GetProperty("result").GetProperty("passed").GetBoolean());
    }

    [Fact]
    public async Task Submit_refuses_bad_input_and_missing_answers()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var paper = await PaperAsync(userId, id);
        var good = Answers(paper, correct: 30);

        var short29 = await SubmitAsync(client, token, id, good.Take(29).ToList());
        Assert.Equal(HttpStatusCode.Conflict, short29.StatusCode);
        Assert.Equal("KNOWLEDGE_CHECK_INCOMPLETE", (await ApiClient.ReadJson(short29)).GetProperty("code").GetString());

        foreach (var bad in new object?[]
        {
            good[0], // repeated
            new { questionId = "nope", option = 0 },
            new { questionId = good[1].QuestionId, option = 4 },
            new { questionId = good[1].QuestionId, option = -1 },
            new { questionId = good[1].QuestionId, option = (int?)null },
            new { option = 0 },
            null,
        })
        {
            var list = good.Cast<object?>().ToList();
            list[1] = bad;
            var refused = await ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, new { answers = list });
            await AssertInvalidAsync(refused, "answers");
        }

        await AssertInvalidAsync(
            await ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, new { }), "answers");
        foreach (var (question, option) in new[] { (paper.Questions[0].Id, (int?)4), (paper.Questions[0].Id, -1), ("nope", 0) })
        {
            await AssertInvalidAsync(await SaveAsync(client, token, id, question, option), "option");
        }

        await AssertInvalidAsync(await SaveAsync(client, token, id, paper.Questions[0].Id, null), "option");

        var view = await ReadAsync(client, id);
        Assert.Equal(JsonValueKind.Null, view.GetProperty("submittedAt").ValueKind);
        Assert.Empty(view.GetProperty("answers").EnumerateObject());
    }

    [Fact]
    public async Task After_the_submit_the_result_stays()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var paper = await PaperAsync(userId, id);
        var first = await (await SubmitAsync(client, token, id, Answers(paper, correct: 24))).Content.ReadAsStringAsync(Ct);

        async Task AssertKeptAsync()
        {
            foreach (var option in new[] { 0, 9 })
            {
                var save = await SaveAsync(client, token, id, paper.Questions[0].Id, option);
                Assert.Equal(HttpStatusCode.Conflict, save.StatusCode);
                Assert.Equal("KNOWLEDGE_CHECK_SUBMITTED", (await ApiClient.ReadJson(save)).GetProperty("code").GetString());
            }

            var again = await ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, new { });
            Assert.Equal(HttpStatusCode.OK, again.StatusCode);
            Assert.Equal(first, await again.Content.ReadAsStringAsync(Ct));
            Assert.Equal(24, (await ReadAsync(client, id)).GetProperty("result").GetProperty("correctCount").GetInt32());
        }

        await AssertKeptAsync();

        // A stored result needs no setting. Only "offered" changes.
        host.Services.GetRequiredService<IConfiguration>()[Setting] = "false";
        first = first.Replace("\"offered\":true", "\"offered\":false", StringComparison.Ordinal);
        await AssertKeptAsync();
    }

    [Fact]
    public async Task While_not_offered_an_open_attempt_can_only_be_read()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var question = (await PaperAsync(userId, id)).Questions[0];
        host.Services.GetRequiredService<IConfiguration>()[Setting] = "false";

        foreach (var response in new[]
        {
            await SaveAsync(client, token, id, question.Id, 9),
            await ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, new { answers = Array.Empty<object>() }),
        })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("KNOWLEDGE_CHECK_NOT_OFFERED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }

        Assert.False((await ReadAsync(client, id)).GetProperty("offered").GetBoolean());
    }

    [Fact]
    public async Task Another_learner_gets_404()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var paper = await PaperAsync(userId, id);
        var (other, otherToken, _) = await SignInAsync(host);

        foreach (var response in new[]
        {
            await other.GetAsync($"{Path}/{id}", Ct),
            await SaveAsync(other, otherToken, id, paper.Questions[0].Id, 1),
            await SubmitAsync(other, otherToken, id, Answers(paper, correct: 30)),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("KNOWLEDGE_CHECK_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }

        var view = await ReadAsync(client, id);
        Assert.Empty(view.GetProperty("answers").EnumerateObject());
        Assert.Equal(JsonValueKind.Null, view.GetProperty("submittedAt").ValueKind);
    }

    [Fact]
    public async Task The_attempt_routes_need_sign_in_and_onboarding()
    {
        using var host = Host();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var one = $"{Path}/{Guid.NewGuid()}";
        var routes = new[]
        {
            (HttpMethod.Get, one), (HttpMethod.Put, one + "/answers/x"), (HttpMethod.Post, one + "/submit"),
        };
        var (early, token) = await ApiClient.SignedInAsync(
            host, email: $"knowledge-{Guid.NewGuid():N}@example.test", completeOnboarding: false);

        foreach (var (method, path) in routes)
        {
            var body = method == HttpMethod.Get ? null : new { };
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await ApiClient.SendAsync(anonymous, method, path, null, body)).StatusCode);
            var gated = await ApiClient.SendAsync(early, method, path, token, body);
            Assert.Equal(HttpStatusCode.Forbidden, gated.StatusCode);
            Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(gated)).GetProperty("code").GetString());
        }
    }

    // The result page links a competency only when the latest profile has it.
    [Fact]
    public async Task A_competency_that_the_profile_no_longer_has_is_marked()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var paper = await PaperAsync(userId, id);
        var gone = paper.Questions[0].CompetencyKey;
        var changed = paper with
        {
            Questions = paper.Questions
                .Select(question => question.CompetencyKey == gone
                    ? question with { CompetencyKey = "gone-competency" }
                    : question)
                .ToList(),
        };
        using (ApiFactory.UserScope(userId))
        {
            await using var db = factory.CreateDbContextForUser(userId);
            var json = JsonSerializer.Serialize(changed, Web);
            await db.KnowledgeCheckAttempts.Where(row => row.Id == id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Questions, json), Ct);
        }

        var view = await ApiClient.ReadJson(await SubmitAsync(client, token, id, Answers(changed, correct: 30)));

        var competencies = view.GetProperty("result").GetProperty("competencies").EnumerateArray().ToList();
        Assert.All(competencies, item => Assert.Equal(
            item.GetProperty("key").GetString() != "gone-competency",
            item.GetProperty("inLatestProfile").GetBoolean()));
        Assert.Contains(competencies, item => item.GetProperty("key").GetString() == "gone-competency");
    }

    [Fact]
    public async Task Writes_need_antiforgery_and_are_never_cached()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = await StartAsync(client, token);
        var paper = await PaperAsync(userId, id);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ApiClient.SendAsync(client, HttpMethod.Put, $"{Path}/{id}/answers/{paper.Questions[0].Id}", null, new { option = 1 })).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", null, new { answers = Answers(paper, 30) })).StatusCode);
        var view = await ReadAsync(client, id);
        Assert.Empty(view.GetProperty("answers").EnumerateObject());
        Assert.Equal(JsonValueKind.Null, view.GetProperty("submittedAt").ValueKind);

        foreach (var response in new[]
        {
            await client.GetAsync($"{Path}/{id}", Ct),
            await SaveAsync(client, token, id, paper.Questions[0].Id, 1),
            await SubmitAsync(client, token, id, Answers(paper, 30)),
            await client.GetAsync($"{Path}/{Guid.NewGuid()}", Ct),
        })
        {
            Assert.True(response.Headers.CacheControl?.NoStore, response.RequestMessage!.RequestUri!.ToString());
        }
    }

    private WebApplicationFactory<Program> Host() =>
        factory.WithConfig((Setting, "true"), ("Features:DraftKnowledgeChecks", "true"));

    private static async Task<Guid> StartAsync(HttpClient client, string token)
    {
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/knowledge-checks/{DotNet}/attempts", token, null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, string token, Guid id, string questionId, int? option) =>
        ApiClient.SendAsync(client, HttpMethod.Put, $"{Path}/{id}/answers/{questionId}", token, new { option });

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, string token, Guid id, List<Answer> answers) =>
        ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, new { answers });

    private static int Wrong(AttemptQuestion question) => (question.CorrectIndex + 1) % 4;

    private static List<Answer> Answers(AttemptPaper paper, int correct) => paper.Questions
        .Select((question, index) => new Answer(question.Id, index < correct ? question.CorrectIndex : Wrong(question)))
        .ToList();

    private static async Task<JsonElement> ReadAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Path}/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ApiClient.ReadJson(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(property => property.Name));
    }

    private async Task<AttemptPaper> PaperAsync(Guid userId, Guid id)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var json = await db.KnowledgeCheckAttempts.Where(row => row.Id == id).Select(row => row.Questions).SingleAsync(Ct);
        return JsonSerializer.Deserialize<AttemptPaper>(json, Web)!;
    }

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(WebApplicationFactory<Program> host)
    {
        var email = $"knowledge-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task ClearAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM knowledge_check_attempts;", Ct);
    }

    private sealed record Answer(string QuestionId, int Option);
}
