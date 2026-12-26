using System.Net;
using System.Text.Json;
using InterviewCoach.Api.Testing;
using InterviewCoach.Application.Ai;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Interviews;

public sealed class DesignRoundReportTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Check = "design-check";

    private readonly FakeAiProvider ai = new() { Respond = _ => new TurnModel("Next question?", false, "") };

    private WebApplicationFactory<Program> Host(TimeProvider? clock = null) =>
        Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Features:DraftDesignProblems", "true");
                if (clock is not null)
                {
                    builder.ConfigureTestServices(services => services.AddSingleton(clock));
                }
            });

    [Fact]
    public async Task A_completed_report_has_one_entry_for_each_level_item()
    {
        ai.RespondByOperation[Check] = request =>
        {
            var first = LevelItemIds(request.UserContent)[0];
            return new DesignCheckModel(
                [new(first, "met", "You asked about the order volume."), new("invented", "met", "No.")]);
        };
        using var host = Host();
        var (client, token, id) = await AnsweredAsync(host, "How many orders a day?");

        Assert.Equal("completed", await CompleteAsync(client, token, id));

        var (problem, items) = await ProblemAsync(id);
        var call = Assert.Single(CheckCalls());
        Assert.Equal($"design-check-{id}-1", call.OperationId);
        Assert.Equal(TaskAliases.TextReasoning, call.TaskAlias);
        Assert.Equal(DesignCheckPrompts.SystemInstruction, call.SystemInstruction);
        Assert.Equal(id, call.InterviewId);
        Assert.Contains("How many orders a day?", call.UserContent);
        Assert.Contains(problem.Constraints[0], call.UserContent);
        Assert.Single(ai.Calls, item => item.OperationId.Contains(":report:", StringComparison.Ordinal));

        var view = await ReportAsync(client, token, id);
        Assert.Equal("design_round", view.GetProperty("format").GetString());
        Assert.Equal("requirements", view.GetProperty("evaluations")[0].GetProperty("stage").GetString());
        var check = view.GetProperty("report").GetProperty("designCheck");
        Assert.True(check.GetProperty("ran").GetBoolean());
        var entries = check.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(items.Select(item => item.Id), entries.Select(entry => entry.GetProperty("id").GetString()));
        for (var index = 0; index < items.Count; index++)
        {
            var (item, entry) = (items[index], entries[index]);
            Assert.Equal(item.Text, entry.GetProperty("text").GetString());
            Assert.Equal(item.Stage, entry.GetProperty("stage").GetString());
            Assert.Equal(item.CompetencyKey, entry.GetProperty("competencyKey").GetString());
            var expected = item.Stage != DesignStages.Requirements ? ("missing", "You ended before this stage.")
                : index == 0 ? ("met", "You asked about the order volume.")
                : ("missing", "Not checked");
            Assert.Equal(
                expected,
                (entry.GetProperty("status").GetString()!, entry.GetProperty("evidence").GetString()!));
        }
    }

    [Fact]
    public async Task The_report_and_the_design_check_get_only_the_newest_board()
    {
        ai.RespondByOperation[Check] = _ => new DesignCheckModel([]);
        using var host = Host();
        var (client, token, id) = await StartedAsync(host, "design_round");
        await AnswerAsync(client, token, id, "First.", Board("Legacy monolith"));
        await AnswerAsync(client, token, id, "Second.", Board("Orders gateway"));

        Assert.Equal("completed", await CompleteAsync(client, token, id));

        var report = Assert.Single(ai.Calls, call => call.OperationId.Contains(":report:", StringComparison.Ordinal));
        foreach (var call in new[] { report, Assert.Single(CheckCalls()) })
        {
            Assert.Contains("Orders gateway", call.UserContent);
            Assert.DoesNotContain("Legacy monolith", call.UserContent);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_check_that_fails_leaves_a_completed_report_with_the_same_scores(bool aiError)
    {
        ai.RespondByOperation[Check] = _ => aiError
            ? throw new AiProviderException()
            : throw new InvalidOperationException("Not an AI error.");
        using var host = Host();
        var (client, token, failedId) = await AnsweredAsync(host, "An answer.");
        Assert.Equal("completed", await CompleteAsync(client, token, failedId));

        ai.RespondByOperation[Check] = request => new DesignCheckModel(
            LevelItemIds(request.UserContent).Select(itemId => new DesignCheckModelItem(itemId, "met", "Yes."))
                .ToList());
        var (other, otherToken, ranId) = await AnsweredAsync(host, "An answer.");
        Assert.Equal("completed", await CompleteAsync(other, otherToken, ranId));

        var failed = (await ReportAsync(client, token, failedId)).GetProperty("report");
        var ran = (await ReportAsync(other, otherToken, ranId)).GetProperty("report");
        Assert.False(failed.GetProperty("designCheck").GetProperty("ran").GetBoolean());
        Assert.Empty(failed.GetProperty("designCheck").GetProperty("items").EnumerateArray());
        Assert.True(ran.GetProperty("designCheck").GetProperty("ran").GetBoolean());
        Assert.Equal(failed.GetProperty("overall").GetRawText(), ran.GetProperty("overall").GetRawText());
        Assert.Equal(failed.GetProperty("dimensions").GetRawText(), ran.GetProperty("dimensions").GetRawText());
    }

    [Fact]
    public async Task A_check_that_takes_more_than_60_seconds_did_not_run()
    {
        var clock = new ShortCheckTimeout();
        ai.BeforeOperation = operation =>
            operation == Check ? Task.Delay(Timeout.InfiniteTimeSpan, Ct) : Task.CompletedTask;
        using var host = Host(clock);
        var (client, token, id) = await AnsweredAsync(host, "An answer.");

        Assert.Equal("completed", await CompleteAsync(client, token, id));

        Assert.True(clock.Asked);
        var check = (await ReportAsync(client, token, id)).GetProperty("report").GetProperty("designCheck");
        Assert.False(check.GetProperty("ran").GetBoolean());
    }

    [Fact]
    public async Task A_report_retry_runs_the_check_again_and_no_report_shows_the_checklist_before_it()
    {
        ai.FailByOperation[FakeAiProvider.Operations.Report] = new AiProviderException();
        ai.RespondByOperation[Check] = _ => new DesignCheckModel([]);
        using var host = Host();
        var (client, token, id) = await AnsweredAsync(host, "An answer.");
        Assert.Equal("failed", await CompleteAsync(client, token, id));
        var (problem, items) = await ProblemAsync(id);

        foreach (var path in new[] { "report", "", "transcript" })
        {
            var url = path.Length == 0 ? $"/api/v1/interviews/{id}" : $"/api/v1/interviews/{id}/{path}";
            var response = await ApiClient.SendAsync(client, HttpMethod.Get, url, token, null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("designCheck", body);
            Assert.DoesNotContain("reviewStatus", body);
            Assert.All(items, item => Assert.DoesNotContain(item.Text, body));
            Assert.All(problem.Constraints, constraint => Assert.DoesNotContain(constraint, body));
        }

        ai.FailByOperation.Clear();
        var retried = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/report/retry", token, null);

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal(
            [$"design-check-{id}-1", $"design-check-{id}-2"],
            CheckCalls().Select(call => call.OperationId));
        var report = (await ApiClient.ReadJson(retried)).GetProperty("report");
        Assert.True(report.GetProperty("designCheck").GetProperty("ran").GetBoolean());
    }

    [Fact]
    public async Task A_round_with_no_answer_has_a_failed_report_and_no_check_call()
    {
        using var host = Host();
        var (client, token, id) = await StartedAsync(host, "design_round");

        Assert.Equal("failed", await CompleteAsync(client, token, id));

        Assert.Empty(CheckCalls());
    }

    [Fact]
    public async Task A_standard_report_has_no_design_check()
    {
        using var host = Host();
        var (client, token, id) = await StartedAsync(host, "standard");
        await AnswerAsync(client, token, id, "An answer.");

        Assert.Equal("completed", await CompleteAsync(client, token, id));

        Assert.Empty(CheckCalls());
        var view = await ReportAsync(client, token, id);
        Assert.Equal("standard", view.GetProperty("format").GetString());
        Assert.False(view.GetProperty("report").TryGetProperty("designCheck", out _));
        await using var db = Factory.CreateDbContext();
        var stored = await db.InterviewReports.AsNoTracking().SingleAsync(row => row.InterviewId == id, Ct);
        Assert.DoesNotContain("designCheck", stored.Report);
    }

    // The e2e design round runs on the Testing-only provider, so no request of it may leave for the real one.
    [Fact]
    public async Task With_the_test_ai_setting_a_marked_design_round_gets_a_report_and_a_design_check()
    {
        using var host = Factory.WithConfig(("TestAi:Enabled", "true"), ("Features:DraftDesignProblems", "true"));
        var (client, token, id) = await StartedAsync(host, "design_round");
        for (var turn = 0; turn < 5; turn++)
        {
            await AnswerAsync(client, token, id, $"[e2e-fake-ai] answer {turn}");
        }

        Assert.Equal("completed", await CompleteAsync(client, token, id));

        var view = await ReportAsync(client, token, id);
        Assert.Equal(5, view.GetProperty("evaluations").GetArrayLength());
        var report = view.GetProperty("report");
        Assert.True(report.GetProperty("designCheck").GetProperty("ran").GetBoolean());
        Assert.Contains(
            report.GetProperty("designCheck").GetProperty("items").EnumerateArray(),
            item => item.GetProperty("status").GetString() == "met");
        Assert.NotEmpty(report.GetProperty("dimensions").EnumerateArray());
    }

    [Theory]
    [InlineData("Testing", "true", true)]
    [InlineData("Testing", "false", false)]
    [InlineData("Development", "true", false)]
    public void The_test_ai_provider_needs_the_testing_environment_and_the_setting(
        string environment, string enabled, bool fake)
    {
        using var host = Factory.WithConfig(("TestAi:Enabled", enabled))
            .WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        using var scope = host.Services.CreateScope();

        var provider = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();

        Assert.Equal(fake ? typeof(TestAiProvider) : typeof(GeminiProvider), provider.GetType());
    }

    [Fact]
    public async Task The_test_ai_provider_passes_an_unmarked_request_on()
    {
        var request = new StructuredRequest(
            "op", TaskAliases.TextReasoning, "system", "An answer.", InterviewPrompts.SchemaJson);

        await new TestAiProvider(ai).GenerateStructuredAsync<TurnModel>(request, Ct);

        Assert.Same(request, Assert.Single(ai.Calls));
    }

    private List<StructuredRequest> CheckCalls() =>
        ai.Calls.Where(call => call.OperationId.StartsWith("design-check-", StringComparison.Ordinal)).ToList();

    private static List<string> LevelItemIds(string content) =>
        content.Split('\n')
            .SkipWhile(line => !line.StartsWith("Checklist:", StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(line => line.StartsWith("- ", StringComparison.Ordinal))
            .Select(line => line[2..line.IndexOf(" (", StringComparison.Ordinal)])
            .ToList();

    private async Task<(DesignProblem Problem, List<DesignChecklistItem> Items)> ProblemAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
        var problem = DesignProblemCatalog.Find(new InterviewPlanner().Parse(interview.Plan).DesignProblemId)!;
        return (problem, problem.Checklist.Where(item => item.Levels.Contains("senior")).ToList());
    }

    private static async Task<(HttpClient Client, string Token, Guid Id)> StartedAsync(
        WebApplicationFactory<Program> host, string format)
    {
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = "dotnet-backend-engineer",
            targetLevel = "senior",
            mode = "interview",
            channel = "text",
            durationLimitMinutes = 30,
            format,
        });
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        var started = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return (client, token, id);
    }

    private static async Task<(HttpClient Client, string Token, Guid Id)> AnsweredAsync(
        WebApplicationFactory<Program> host, string answer)
    {
        var started = await StartedAsync(host, "design_round");
        await AnswerAsync(started.Client, started.Token, started.Id, answer);
        return started;
    }

    private static object Board(string label) => new
    {
        version = 1,
        nodes = new[] { new { id = "n1", label, kind = "service" } },
        links = Array.Empty<object>(),
    };

    private static async Task AnswerAsync(HttpClient client, string token, Guid id, string text, object? board = null)
    {
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/answers", token,
            new { answerId = Guid.NewGuid(), text, board });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<string?> CompleteAsync(HttpClient client, string token, Guid id)
    {
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/complete", token, null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString();
    }

    private static async Task<JsonElement> ReportAsync(HttpClient client, string token, Guid id)
    {
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Get, $"/api/v1/interviews/{id}/report", token, null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    // Fires the 60 second timeout of the check after 100 ms, so the test does not wait for it.
    private sealed class ShortCheckTimeout : TimeProvider
    {
        public bool Asked { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime != TimeSpan.FromSeconds(60))
            {
                return base.CreateTimer(callback, state, dueTime, period);
            }

            Asked = true;
            return base.CreateTimer(callback, state, TimeSpan.FromMilliseconds(100), period);
        }
    }
}
