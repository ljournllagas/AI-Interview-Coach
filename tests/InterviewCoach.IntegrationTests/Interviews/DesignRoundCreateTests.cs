using System.Net;
using System.Text.Json;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

public sealed class DesignRoundCreateTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string ProfileKey = "dotnet-backend-engineer";

    private WebApplicationFactory<Program> Host(FakeAiProvider? ai = null, bool drafts = false) =>
        Factory.WithDocumentFakes(ai ?? new FakeAiProvider(), new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.UseSetting("Features:DraftDesignProblems", drafts ? "true" : "false"));

    private static object Body(
        string? format = "design_round",
        string channel = "text",
        int? duration = null,
        string level = "senior",
        string? targetCompetencyKey = null,
        string profileKey = ProfileKey) => new
    {
        careerProfileKey = profileKey,
        targetLevel = level,
        mode = "interview",
        channel,
        durationLimitMinutes = duration,
        targetCompetencyKey,
        format,
    };

    [Theory]
    [InlineData("other", "text", null, "senior", "format", "Choose Standard or Design round.")]
    [InlineData("design_round", "voice", null, "senior", "channel", "A design round is text only.")]
    [InlineData("design_round", "text", 15, "senior", "durationLimitMinutes", "Choose 30, 45 or 60 minutes for a design round.")]
    [InlineData("design_round", "text", 90, "senior", "durationLimitMinutes", "Choose 30, 45 or 60 minutes for a design round.")]
    [InlineData("design_round", "text", null, "junior", "targetLevel", "A design round needs Mid-level, Senior or Architect.")]
    [InlineData("design_round", "text", null, "ai_assessed", "targetLevel", "A design round needs Mid-level, Senior or Architect.")]
    public async Task A_bad_design_round_request_is_400_on_its_field(
        string format, string channel, int? duration, string level, string field, string message)
    {
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body(format, channel, duration, level));

        await AssertFieldErrorAsync(response, field, message);
    }

    [Fact]
    public async Task A_profile_without_a_problem_is_refused_and_not_listed()
    {
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body(profileKey: "data-engineer"));

        await AssertFieldErrorAsync(
            response, "format", "There is no design problem for this Career Profile and level yet.");
        var list = await client.GetAsync("/api/v1/design-availability", Ct);
        Assert.DoesNotContain(
            (await ApiClient.ReadJson(list)).EnumerateArray(),
            item => item.GetProperty("careerProfileKey").GetString() == "data-engineer");
    }

    // Production runs with the draft setting off, and the released problems must still show.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Availability_names_profiles_and_levels_only_and_needs_a_sign_in(bool drafts)
    {
        using var host = Host(drafts: drafts);
        var (client, _) = await ApiClient.SignedInAsync(host);

        var list = (await ApiClient.ReadJson(await client.GetAsync("/api/v1/design-availability", Ct)))
            .EnumerateArray().ToList();

        Assert.Equal(
            ["ai-engineer", ProfileKey],
            list.Select(item => item.GetProperty("careerProfileKey").GetString()).Order());
        foreach (var item in list)
        {
            Assert.Equal(["careerProfileKey", "levels"], item.EnumerateObject().Select(property => property.Name));
            Assert.Equal(
                ["mid", "senior", "architect"],
                item.GetProperty("levels").EnumerateArray().Select(level => level.GetString()));
        }

        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/v1/design-availability", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_design_round_is_created_and_started_without_an_AI_call_or_hidden_content()
    {
        var ai = new FakeAiProvider { Respond = _ => throw new InvalidOperationException("No AI call expected.") };
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var created = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token,
            Body(targetCompetencyKey: "dotnet.observability-operations"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var interview = (await ApiClient.ReadJson(created)).GetProperty("interview");
        var id = interview.GetProperty("id").GetGuid();
        Assert.Equal("design_round", interview.GetProperty("format").GetString());
        Assert.Equal(45, interview.GetProperty("durationLimitMinutes").GetInt32());

        var started = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var turn = (await ApiClient.ReadJson(started)).GetProperty("latestTurn");

        string planJson;
        await using (var db = Factory.CreateDbContext())
        {
            var row = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
            Assert.Equal("design_round", row.Format);
            planJson = row.Plan;
        }

        using var plan = JsonDocument.Parse(planJson);
        var problem = DesignProblemCatalog.Find(plan.RootElement.GetProperty("designProblemId").GetString())!;
        Assert.Contains("senior", problem.Levels);
        Assert.Equal(
            [problem.LeadCompetencyKey, .. problem.SupportCompetencyKeys],
            plan.RootElement.GetProperty("competencies").EnumerateArray()
                .Select(competency => competency.GetProperty("key").GetString()!));
        Assert.Equal(
            $"{problem.Title}\n\n{problem.Goal}\n\n{problem.Context}\n\nWhat do you want to know before you start?",
            turn.GetProperty("question").GetString());
        Assert.Equal("requirements", turn.GetProperty("stage").GetString());
        Assert.Equal(problem.LeadCompetencyKey, turn.GetProperty("competencyKey").GetString());
        Assert.Equal("scenarioDesign", turn.GetProperty("questionType").GetString());
        Assert.False(turn.GetProperty("isFollowUp").GetBoolean());
        Assert.Equal(0, ai.CallCount);

        var detail = await client.GetStringAsync($"/api/v1/interviews/{id}", Ct);
        var transcript = await client.GetStringAsync($"/api/v1/interviews/{id}/transcript", Ct);
        var round = JsonDocument.Parse(detail).RootElement.GetProperty("designRound");
        Assert.Equal(problem.Title, round.GetProperty("title").GetString());
        Assert.Equal(problem.Goal, round.GetProperty("goal").GetString());
        Assert.Equal(problem.Context, round.GetProperty("context").GetString());
        Assert.Equal(
            ["requirements:302", "high_level:932", "deep_dive:1764", "failure:2268", "summary:"],
            round.GetProperty("stages").EnumerateArray().Select(stage =>
                $"{stage.GetProperty("key").GetString()}:{stage.GetProperty("endsAtSecond")}"));
        foreach (var body in new[] { detail, transcript })
        {
            Assert.DoesNotContain("reviewStatus", body, StringComparison.OrdinalIgnoreCase);
            foreach (var hidden in problem.Constraints.Concat(problem.Checklist.Select(item => item.Text)))
            {
                // Apostrophes and quotes are escaped in JSON, so compare the encoded form.
                Assert.DoesNotContain(JsonSerializer.Serialize(hidden)[1..^1], body, StringComparison.Ordinal);
            }
        }

        var history = (await ApiClient.ReadJson(await client.GetAsync("/api/v1/interviews", Ct))).EnumerateArray();
        Assert.Equal("design_round", Assert.Single(history).GetProperty("format").GetString());
    }

    [Fact]
    public async Task A_started_round_makes_its_problem_done_and_an_abandoned_one_does_not()
    {
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var (abandoned, first) = await CreatedAsync(client, token);
        await PostOkAsync(client, token, $"/api/v1/interviews/{abandoned}/abandon");
        var (ended, again) = await CreatedAsync(client, token);
        await PostOkAsync(client, token, $"/api/v1/interviews/{ended}/start");
        await PostOkAsync(client, token, $"/api/v1/interviews/{ended}/complete");
        var (_, next) = await CreatedAsync(client, token);

        Assert.Equal(first, again);
        Assert.NotEqual(first, next);
    }

    private async Task<(Guid Id, string Problem)> CreatedAsync(HttpClient client, string token)
    {
        var response = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await ApiClient.ReadJson(response)).GetProperty("interview").GetProperty("id").GetGuid();
        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
        using var plan = JsonDocument.Parse(row.Plan);
        return (id, plan.RootElement.GetProperty("designProblemId").GetString()!);
    }

    private static async Task PostOkAsync(HttpClient client, string token, string url)
    {
        var response = await ApiClient.SendAsync(client, HttpMethod.Post, url, token, null);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {response.StatusCode}");
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ApiClient.ReadJson(response)).GetProperty("errors");
        Assert.Equal(message, errors.GetProperty(field)[0].GetString());
    }
}
