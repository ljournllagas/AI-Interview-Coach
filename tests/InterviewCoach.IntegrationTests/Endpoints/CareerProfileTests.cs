using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class CareerProfileTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    private static readonly string[] HiddenFields =
        ["anchors", "evidenceRequirement", "scenarioSeeds", "questionTypeMix"];

    [Fact]
    public async Task List_returns_active_profiles_by_display_name()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        var response = await client.GetAsync("/api/v1/career-profiles", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal(2, body.GetArrayLength());
        Assert.Equal("dotnet-backend-engineer", body[0].GetProperty("key").GetString());
        Assert.Equal("ai-engineer", body[1].GetProperty("key").GetString());
        Assert.Equal("AI Engineer", body[1].GetProperty("displayName").GetString());
        foreach (var profile in body.EnumerateArray())
        {
            Assert.False(string.IsNullOrWhiteSpace(profile.GetProperty("description").GetString()));
            Assert.Equal(1, profile.GetProperty("currentVersion").GetInt32());
            Assert.Equal(4, profile.EnumerateObject().Count());
        }
    }

    [Fact]
    public async Task Detail_returns_profile()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        var response = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal(1, body.GetProperty("currentVersion").GetInt32());
        Assert.Equal("1", body.GetProperty("rubricVersion").GetString());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("publishedAt").ValueKind);
        var capability = body.GetProperty("codingCapabilities")[0];
        Assert.Equal("csharp", capability.GetProperty("language").GetString());
        Assert.False(capability.GetProperty("execution").GetBoolean());
    }

    [Fact]
    public async Task Competencies_are_in_sort_order_with_stable_skill_order()
    {
        var file = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent).Files
            .Single(loaded => loaded.Content.ProfileKey == "dotnet-backend-engineer")
            .Content;
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        var response = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer/competencies", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal("dotnet-backend-engineer", body.GetProperty("key").GetString());
        Assert.Equal(1, body.GetProperty("version").GetInt32());
        Assert.Equal("1", body.GetProperty("rubricVersion").GetString());

        var competencies = body.GetProperty("competencies");
        Assert.Equal(file.Competencies.Count, competencies.GetArrayLength());
        for (var index = 0; index < file.Competencies.Count; index++)
        {
            var expected = file.Competencies[index];
            var actual = competencies[index];
            Assert.Equal(expected.Key, actual.GetProperty("key").GetString());

            var expectedSkills = expected.Skills
                .OrderByDescending(skill => skill.Relevance)
                .ThenBy(skill => skill.Key, StringComparer.Ordinal)
                .Select(skill => skill.Key);
            var actualSkills = actual.GetProperty("skills").EnumerateArray()
                .Select(skill => skill.GetProperty("key").GetString());
            Assert.Equal(expectedSkills, actualSkills);
        }

        var dimensions = body.GetProperty("rubricDimensions");
        Assert.Equal(
            ["technical_accuracy", "depth_of_knowledge", "communication_clarity", "confidence_delivery", "practical_application"],
            dimensions.EnumerateArray().Select(dimension => dimension.GetProperty("key").GetString()));
        Assert.Equal(
            [0.35m, 0.25m, 0.20m, 0.10m, 0.10m],
            dimensions.EnumerateArray().Select(dimension => dimension.GetProperty("weight").GetDecimal()));
        Assert.All(dimensions.EnumerateArray(), dimension =>
        {
            Assert.Equal(3, dimension.EnumerateObject().Count());
            Assert.False(string.IsNullOrWhiteSpace(dimension.GetProperty("displayName").GetString()));
        });
    }

    [Fact]
    public async Task Competencies_never_leak_hidden_fields()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        foreach (var key in new[] { "dotnet-backend-engineer", "ai-engineer" })
        {
            var response = await client.GetAsync($"/api/v1/career-profiles/{key}/competencies", Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var text = await response.Content.ReadAsStringAsync(Ct);
            foreach (var field in HiddenFields)
            {
                Assert.DoesNotContain(field, text);
            }
        }
    }

    [Fact]
    public async Task Unknown_key_is_404()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        foreach (var path in new[] { "/api/v1/career-profiles/no-such-profile", "/api/v1/career-profiles/no-such-profile/competencies" })
        {
            var response = await client.GetAsync(path, Ct);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var body = await ReadJson(response);
            Assert.Equal("CAREER_PROFILE_NOT_FOUND", body.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Non_active_profile_is_404()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        await SetLifecycleStatusAsync("ai-engineer", "retired");

        try
        {
            var detail = await client.GetAsync("/api/v1/career-profiles/ai-engineer", Ct);
            Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

            var list = await ReadJson(await client.GetAsync("/api/v1/career-profiles", Ct));
            Assert.DoesNotContain(
                list.EnumerateArray(),
                profile => profile.GetProperty("key").GetString() == "ai-engineer");
        }
        finally
        {
            await SetLifecycleStatusAsync("ai-engineer", "active");
        }
    }

    [Fact]
    public async Task Signed_out_is_401()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);

        foreach (var path in new[] { "/api/v1/career-profiles", "/api/v1/career-profiles/ai-engineer", "/api/v1/career-profiles/ai-engineer/competencies" })
        {
            var response = await client.GetAsync(path, Ct);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private async Task SetLifecycleStatusAsync(string profileKey, string status)
    {
        await using var db = factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(item => item.ProfileKey == profileKey, Ct);
        profile.LifecycleStatus = status;
        await db.SaveChangesAsync(Ct);
    }

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

    private static async Task SignInAsync(HttpClient client) =>
        await client.GetAsync("/auth/login", Ct);

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
}
