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
        var loaded = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Equal(44, loaded.Files.Count);
        var files = LatestByProfile(loaded);
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        var response = await client.GetAsync("/api/v1/career-profiles", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal(11, body.GetArrayLength());
        var profiles = body.EnumerateArray().ToList();
        var expectedOrder = files.Values
            .OrderBy(file => file.DisplayName, StringComparer.Ordinal)
            .Select(file => file.ProfileKey);
        Assert.Equal(expectedOrder, profiles.Select(profile => profile.GetProperty("key").GetString()));
        Assert.Equal("dotnet-backend-engineer", profiles[0].GetProperty("key").GetString());
        Assert.Equal("ai-engineer", profiles[1].GetProperty("key").GetString());
        Assert.Equal(3, profiles[0].GetProperty("currentVersion").GetInt32());
        Assert.Equal(2, profiles[1].GetProperty("currentVersion").GetInt32());
        foreach (var profile in profiles)
        {
            var expected = files[profile.GetProperty("key").GetString()!];
            Assert.Equal(
                ["currentVersion", "description", "displayName", "key"],
                profile.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.Equal(expected.DisplayName, profile.GetProperty("displayName").GetString());
            Assert.Equal(expected.Description, profile.GetProperty("description").GetString());
            Assert.Equal(expected.Version, profile.GetProperty("currentVersion").GetInt32());
        }
    }

    [Fact]
    public async Task Detail_returns_profile()
    {
        var file = LatestByProfile(CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent))["dotnet-backend-engineer"];
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        var response = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal(
            ["codingCapabilities", "currentVersion", "description", "displayName", "key", "publishedAt", "rubricVersion"],
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(file.ProfileKey, body.GetProperty("key").GetString());
        Assert.Equal(file.DisplayName, body.GetProperty("displayName").GetString());
        Assert.Equal(file.Description, body.GetProperty("description").GetString());
        Assert.Equal(file.Version, body.GetProperty("currentVersion").GetInt32());
        Assert.Equal(file.Rubric.RubricVersion, body.GetProperty("rubricVersion").GetString());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("publishedAt").ValueKind);

        var capabilities = body.GetProperty("codingCapabilities");
        Assert.Equal(file.CodingCapabilities.Count, capabilities.GetArrayLength());
        var capability = capabilities[0];
        Assert.Equal(
            ["editorMode", "execution", "language", "staticReview"],
            capability.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        var expectedCapability = file.CodingCapabilities[0];
        Assert.Equal(expectedCapability.Language, capability.GetProperty("language").GetString());
        Assert.Equal(expectedCapability.EditorMode, capability.GetProperty("editorMode").GetString());
        Assert.Equal(expectedCapability.StaticReview, capability.GetProperty("staticReview").GetBoolean());
        Assert.Equal(expectedCapability.Execution, capability.GetProperty("execution").GetBoolean());
    }

    [Fact]
    public async Task Competencies_are_in_sort_order_with_stable_skill_order()
    {
        var file = LatestByProfile(CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent))["dotnet-backend-engineer"];
        CareerProfileValidator.ValidateSkills(
            File.ReadAllText(Path.Combine(RepoPaths.CareerProfileContent, "skills.json")),
            out var skills);
        var skillCatalog = skills.ToDictionary(skill => skill.Key, StringComparer.Ordinal);
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        var response = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer/competencies", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal(
            ["competencies", "key", "rubricDimensions", "rubricVersion", "version"],
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(file.ProfileKey, body.GetProperty("key").GetString());
        Assert.Equal(file.Version, body.GetProperty("version").GetInt32());
        Assert.Equal(file.Rubric.RubricVersion, body.GetProperty("rubricVersion").GetString());

        var competencies = body.GetProperty("competencies");
        Assert.Equal(file.Competencies.Count, competencies.GetArrayLength());
        for (var index = 0; index < file.Competencies.Count; index++)
        {
            var expected = file.Competencies[index];
            var actual = competencies[index];
            Assert.Equal(
                ["category", "coverageWeight", "description", "displayName", "key", "levelExpectations", "skills"],
                actual.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.Equal(expected.Key, actual.GetProperty("key").GetString());
            Assert.Equal(expected.Category, actual.GetProperty("category").GetString());
            Assert.Equal(expected.DisplayName, actual.GetProperty("displayName").GetString());
            Assert.Equal(expected.Description, actual.GetProperty("description").GetString());
            Assert.Equal(expected.CoverageWeight, actual.GetProperty("coverageWeight").GetDecimal());

            var expectedLevels = expected.LevelExpectations.OrderBy(level => level.Key, StringComparer.Ordinal);
            var actualLevels = actual.GetProperty("levelExpectations").EnumerateObject()
                .OrderBy(level => level.Name, StringComparer.Ordinal);
            Assert.Equal(expectedLevels.Select(level => level.Key), actualLevels.Select(level => level.Name));
            Assert.Equal(expectedLevels.Select(level => level.Value), actualLevels.Select(level => level.Value.GetString()));

            var expectedSkills = expected.Skills
                .OrderByDescending(skill => skill.Relevance)
                .ThenBy(skill => skill.Key, StringComparer.Ordinal)
                .Select(skill => skill.Key);
            var actualSkills = actual.GetProperty("skills").EnumerateArray().ToList();
            Assert.Equal(expectedSkills, actualSkills.Select(skill => skill.GetProperty("key").GetString()));
            Assert.All(actualSkills, skill =>
            {
                Assert.Equal(
                    ["category", "displayName", "key"],
                    skill.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
                var definition = skillCatalog[skill.GetProperty("key").GetString()!];
                Assert.Equal(definition.DisplayName, skill.GetProperty("displayName").GetString());
                Assert.Equal(definition.Category, skill.GetProperty("category").GetString());
            });
        }

        var dimensions = body.GetProperty("rubricDimensions");
        Assert.Equal(
            ["technical_accuracy", "depth_of_knowledge", "communication_clarity", "confidence_delivery", "practical_application"],
            dimensions.EnumerateArray().Select(dimension => dimension.GetProperty("key").GetString()));
        Assert.Equal(
            [0.35m, 0.25m, 0.15m, 0.05m, 0.20m],
            dimensions.EnumerateArray().Select(dimension => dimension.GetProperty("weight").GetDecimal()));
        Assert.All(dimensions.EnumerateArray(), dimension =>
        {
            Assert.Equal(
                ["displayName", "key", "weight"],
                dimension.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.False(string.IsNullOrWhiteSpace(dimension.GetProperty("displayName").GetString()));
        });
    }

    [Fact]
    public async Task Competencies_version_query_returns_published_snapshot_and_404_for_unknown()
    {
        var loaded = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        var current = LatestByProfile(loaded)["dotnet-backend-engineer"];
        var v1 = loaded.Files.Single(file =>
            file.Content.ProfileKey == "dotnet-backend-engineer" && file.Content.Version == 1).Content;
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        var historical = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer/competencies?version=1", Ct);
        Assert.Equal(HttpStatusCode.OK, historical.StatusCode);
        var historicalBody = await ReadJson(historical);
        Assert.Equal(1, historicalBody.GetProperty("version").GetInt32());
        Assert.Equal("1", historicalBody.GetProperty("rubricVersion").GetString());
        Assert.Equal(v1.Competencies.Count, historicalBody.GetProperty("competencies").GetArrayLength());

        var latest = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer/competencies", Ct);
        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        var latestBody = await ReadJson(latest);
        Assert.Equal(current.Version, latestBody.GetProperty("version").GetInt32());
        Assert.Equal(current.Competencies.Count, latestBody.GetProperty("competencies").GetArrayLength());

        var unknownVersion = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer/competencies?version=999", Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknownVersion.StatusCode);
        Assert.Equal("CAREER_PROFILE_NOT_FOUND", (await ReadJson(unknownVersion)).GetProperty("code").GetString());

        await using (var db = factory.CreateDbContext())
        {
            var version = await db.CareerProfileVersions
                .Include(row => row.CareerProfile)
                .SingleAsync(row => row.CareerProfile.ProfileKey == "dotnet-backend-engineer" && row.VersionNumber == 2, Ct);
            version.Status = "retired";
            await db.SaveChangesAsync(Ct);
        }
        try
        {
            var retired = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer/competencies?version=2", Ct);
            Assert.Equal(HttpStatusCode.NotFound, retired.StatusCode);
            Assert.Equal("CAREER_PROFILE_NOT_FOUND", (await ReadJson(retired)).GetProperty("code").GetString());
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            var version = await db.CareerProfileVersions
                .Include(row => row.CareerProfile)
                .SingleAsync(row => row.CareerProfile.ProfileKey == "dotnet-backend-engineer" && row.VersionNumber == 2, Ct);
            version.Status = "published";
            await db.SaveChangesAsync(Ct);
        }
    }

    [Fact]
    public async Task Competencies_never_leak_hidden_fields()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        foreach (var key in LatestByProfile(CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent)).Keys.Order(StringComparer.Ordinal))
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
    public async Task Rubric_returns_study_guidance_for_every_published_profile()
    {
        var files = LatestByProfile(CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent));
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        foreach (var (profileKey, file) in files.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var response = await client.GetAsync($"/api/v1/career-profiles/{profileKey}/rubric", Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ReadJson(response);
            Assert.Equal(
                ["dimensions", "key", "rubricVersion", "version"],
                body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            Assert.Equal(file.ProfileKey, body.GetProperty("key").GetString());
            Assert.Equal(file.Version, body.GetProperty("version").GetInt32());
            Assert.Equal(file.Rubric.RubricVersion, body.GetProperty("rubricVersion").GetString());

            var dimensions = body.GetProperty("dimensions").EnumerateArray().ToList();
            Assert.Equal(file.Rubric.Dimensions.Count, dimensions.Count);
            for (var index = 0; index < file.Rubric.Dimensions.Count; index++)
            {
                var expected = file.Rubric.Dimensions[index];
                var actual = dimensions[index];
                Assert.Equal(
                    ["anchors", "displayName", "evidenceRequirement", "key", "weight"],
                    actual.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
                Assert.Equal(expected.Key, actual.GetProperty("key").GetString());
                Assert.Equal(expected.DisplayName, actual.GetProperty("displayName").GetString());
                Assert.Equal(expected.Weight, actual.GetProperty("weight").GetDecimal());
                Assert.Equal(expected.EvidenceRequirement, actual.GetProperty("evidenceRequirement").GetString());

                var expectedBands = new[] { "1-2", "3-4", "5-6", "7-8", "9-10" }
                    .Where(band => expected.Anchors.ContainsKey(band))
                    .ToList();
                var anchors = actual.GetProperty("anchors").EnumerateArray().ToList();
                Assert.Equal(expectedBands.Count, anchors.Count);
                for (var bandIndex = 0; bandIndex < expectedBands.Count; bandIndex++)
                {
                    Assert.Equal(
                        ["band", "description"],
                        anchors[bandIndex].EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
                    Assert.Equal(expectedBands[bandIndex], anchors[bandIndex].GetProperty("band").GetString());
                    Assert.Equal(
                        expected.Anchors[expectedBands[bandIndex]],
                        anchors[bandIndex].GetProperty("description").GetString());
                }
            }
        }
    }

    [Fact]
    public async Task Rubric_supports_optional_published_version_and_reports_missing_versions()
    {
        var loaded = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        var current = LatestByProfile(loaded)["dotnet-backend-engineer"];
        var v1 = loaded.Files.Single(file =>
            file.Content.ProfileKey == "dotnet-backend-engineer" && file.Content.Version == 1).Content;
        using var host = factory.WithConfig();
        using var signedOut = Client(host);
        var signedOutVersioned = await signedOut.GetAsync(
            "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=1",
            Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOutVersioned.StatusCode);

        using var client = Client(host);
        await SignInAsync(client);

        var historical = await client.GetAsync(
            "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=1",
            Ct);
        Assert.Equal(HttpStatusCode.OK, historical.StatusCode);
        var historicalBody = await ReadJson(historical);
        Assert.Equal(1, historicalBody.GetProperty("version").GetInt32());
        Assert.Equal(v1.Rubric.RubricVersion, historicalBody.GetProperty("rubricVersion").GetString());
        var historicalDimensions = historicalBody.GetProperty("dimensions").EnumerateArray().ToList();
        Assert.Equal(v1.Rubric.Dimensions.Count, historicalDimensions.Count);
        for (var index = 0; index < v1.Rubric.Dimensions.Count; index++)
        {
            var expected = v1.Rubric.Dimensions[index];
            var actual = historicalDimensions[index];
            Assert.Equal(expected.Key, actual.GetProperty("key").GetString());
            Assert.Equal(expected.DisplayName, actual.GetProperty("displayName").GetString());
            Assert.Equal(expected.Weight, actual.GetProperty("weight").GetDecimal());
            Assert.Equal(expected.EvidenceRequirement, actual.GetProperty("evidenceRequirement").GetString());
            var expectedBands = new[] { "1-2", "3-4", "5-6", "7-8", "9-10" }
                .Where(band => expected.Anchors.ContainsKey(band))
                .ToList();
            var anchors = actual.GetProperty("anchors").EnumerateArray().ToList();
            Assert.Equal(expectedBands.Count, anchors.Count);
            for (var bandIndex = 0; bandIndex < expectedBands.Count; bandIndex++)
            {
                Assert.Equal(expectedBands[bandIndex], anchors[bandIndex].GetProperty("band").GetString());
                Assert.Equal(
                    expected.Anchors[expectedBands[bandIndex]],
                    anchors[bandIndex].GetProperty("description").GetString());
            }
        }

        var latest = await client.GetAsync("/api/v1/career-profiles/dotnet-backend-engineer/rubric", Ct);
        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        var latestBody = await ReadJson(latest);
        Assert.Equal(current.Version, latestBody.GetProperty("version").GetInt32());
        Assert.Equal(current.Rubric.RubricVersion, latestBody.GetProperty("rubricVersion").GetString());

        var unknownVersion = await client.GetAsync(
            "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=999",
            Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknownVersion.StatusCode);
        var unknownBody = await ReadJson(unknownVersion);
        Assert.Equal("CAREER_PROFILE_NOT_FOUND", unknownBody.GetProperty("code").GetString());
        Assert.Equal("Career Profile not found.", unknownBody.GetProperty("detail").GetString());

        var unknownProfile = await client.GetAsync(
            "/api/v1/career-profiles/no-such-profile/rubric?version=1",
            Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknownProfile.StatusCode);
        Assert.Equal(
            "CAREER_PROFILE_NOT_FOUND",
            (await ReadJson(unknownProfile)).GetProperty("code").GetString());

        var nonInteger = await client.GetAsync(
            "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=abc",
            Ct);
        Assert.Equal(HttpStatusCode.BadRequest, nonInteger.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            var version = await db.CareerProfileVersions
                .Include(row => row.CareerProfile)
                .SingleAsync(
                    row => row.CareerProfile.ProfileKey == "dotnet-backend-engineer"
                        && row.VersionNumber == 2,
                    Ct);
            version.Status = "retired";
            await db.SaveChangesAsync(Ct);
        }
        try
        {
            var retired = await client.GetAsync(
                "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=2",
                Ct);
            Assert.Equal(HttpStatusCode.NotFound, retired.StatusCode);
            Assert.Equal(
                "CAREER_PROFILE_NOT_FOUND",
                (await ReadJson(retired)).GetProperty("code").GetString());
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            var version = await db.CareerProfileVersions
                .Include(row => row.CareerProfile)
                .SingleAsync(
                    row => row.CareerProfile.ProfileKey == "dotnet-backend-engineer"
                        && row.VersionNumber == 2,
                    Ct);
            version.Status = "published";
            await db.SaveChangesAsync(Ct);
        }

        await SetLifecycleStatusAsync("ai-engineer", "retired");
        try
        {
            var inactive = await client.GetAsync(
                "/api/v1/career-profiles/ai-engineer/rubric?version=1",
                Ct);
            Assert.Equal(HttpStatusCode.NotFound, inactive.StatusCode);
            Assert.Equal(
                "CAREER_PROFILE_NOT_FOUND",
                (await ReadJson(inactive)).GetProperty("code").GetString());
        }
        finally
        {
            await SetLifecycleStatusAsync("ai-engineer", "active");
        }
    }

    [Fact]
    public async Task Unknown_key_is_404()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);

        foreach (var path in new[]
        {
            "/api/v1/career-profiles/no-such-profile",
            "/api/v1/career-profiles/no-such-profile/competencies",
            "/api/v1/career-profiles/no-such-profile/rubric",
        })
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

            var rubric = await client.GetAsync("/api/v1/career-profiles/ai-engineer/rubric", Ct);
            Assert.Equal(HttpStatusCode.NotFound, rubric.StatusCode);
            var rubricBody = await ReadJson(rubric);
            Assert.Equal("CAREER_PROFILE_NOT_FOUND", rubricBody.GetProperty("code").GetString());

            var competencies = await client.GetAsync("/api/v1/career-profiles/ai-engineer/competencies?version=1", Ct);
            Assert.Equal(HttpStatusCode.NotFound, competencies.StatusCode);
            Assert.Equal("CAREER_PROFILE_NOT_FOUND", (await ReadJson(competencies)).GetProperty("code").GetString());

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

        foreach (var path in new[]
        {
            "/api/v1/career-profiles",
            "/api/v1/career-profiles/ai-engineer",
            "/api/v1/career-profiles/ai-engineer/competencies",
            "/api/v1/career-profiles/ai-engineer/rubric",
        })
        {
            var response = await client.GetAsync(path, Ct);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private static Dictionary<string, CareerProfileVersionFile> LatestByProfile(ContentSet loaded) =>
        loaded.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(file => file.Content.Version).First().Content,
                StringComparer.Ordinal);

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

    private static async Task SignInAsync(HttpClient client)
    {
        using var login = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        login.Headers.Add("X-Test-Skip-Onboarding", "true");
        await client.SendAsync(login, Ct);
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
}

