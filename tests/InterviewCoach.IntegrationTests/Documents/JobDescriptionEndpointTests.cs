using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Infrastructure.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Documents;

[Collection("api-study")]
public sealed class JobDescriptionEndpointTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_returns_201_with_completed_analysis_and_title_from_analysis()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/job-descriptions", token, new { text = "  Senior .NET role  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal($"/api/v1/job-descriptions/{body.GetProperty("id").GetGuid()}", response.Headers.Location?.OriginalString);
        Assert.Equal("Backend Engineer", body.GetProperty("title").GetString());
        Assert.Equal("Acme", body.GetProperty("company").GetString());
        Assert.Equal("active", body.GetProperty("status").GetString());

        var version = body.GetProperty("latestVersion");
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal("Senior .NET role", version.GetProperty("text").GetString());
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());
        Assert.False(version.GetProperty("analysisEdited").GetBoolean());
        Assert.False(version.GetProperty("used").GetBoolean());
        Assert.Equal("Backend Engineer", version.GetProperty("analysis").GetProperty("title").GetString());
        Assert.Single(ai.Calls);
    }

    [Fact]
    public async Task Create_rejects_empty_and_over_50000()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        foreach (var text in new[] { "", new string('x', 50_001) })
        {
            var response = await ApiClient.SendAsync(
                client, HttpMethod.Post, "/api/v1/job-descriptions", token, new { text });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Contains("Paste between 1 and 50,000 characters.", Messages(body, "text"));
        }
    }

    [Fact]
    public async Task Create_with_consent_failure_returns_201_consent_required()
    {
        var ai = new FakeAiProvider { Fail = new AiConsentRequiredException() };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/job-descriptions", token, new { text = UniqueText() });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        Assert.Equal("consent_required", version.GetProperty("analysisStatus").GetString());
        Assert.Equal(JsonValueKind.Null, version.GetProperty("analysis").ValueKind);
    }

    [Fact]
    public async Task Create_with_provider_failure_returns_201_failed()
    {
        var ai = new FakeAiProvider { Fail = new AiProviderUnavailableException() };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/job-descriptions", token, new { text = UniqueText() });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        Assert.Equal("failed", version.GetProperty("analysisStatus").GetString());
        Assert.Equal(JsonValueKind.Null, version.GetProperty("analysis").ValueKind);
    }

    [Fact]
    public async Task List_defaults_to_active_newest_first_and_filters_archived()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var first = (await CreateAsync(client, token)).GetProperty("id").GetGuid();
        var second = (await CreateAsync(client, token)).GetProperty("id").GetGuid();
        var third = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var now = DateTimeOffset.UtcNow;
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE job_descriptions SET updated_at = {now.AddMinutes(-2)} WHERE id = {first}", Ct);
            await db.Database.ExecuteSqlAsync(
                $"UPDATE job_descriptions SET updated_at = {now.AddMinutes(-1)} WHERE id = {second}", Ct);
        }

        await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{third}/archive", token, null);

        var active = await ApiClient.ReadJson(await client.GetAsync("/api/v1/job-descriptions", Ct));
        var activeMine = Ids(active, first, second, third);
        Assert.Equal([second, first], activeMine);

        var archived = await ApiClient.ReadJson(
            await client.GetAsync("/api/v1/job-descriptions?status=archived", Ct));
        Assert.Equal([third], Ids(archived, first, second, third));
    }

    [Fact]
    public async Task List_rejects_unknown_status()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await client.GetAsync("/api/v1/job-descriptions?status=deleted", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Use active or archived.", Messages(await ApiClient.ReadJson(response), "status"));
    }

    [Fact]
    public async Task Get_unknown_is_404_JOB_DESCRIPTION_NOT_FOUND()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await client.GetAsync($"/api/v1/job-descriptions/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            "JOB_DESCRIPTION_NOT_FOUND",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Put_title_sets_user_set_and_later_analysis_keeps_it()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { title = "My Job" });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal("My Job", (await ApiClient.ReadJson(put)).GetProperty("title").GetString());

        await using (var db = factory.CreateDbContext())
        {
            var job = await db.JobDescriptions.AsNoTracking().SingleAsync(job => job.Id == id, Ct);
            Assert.True(job.TitleIsUserSet);
            Assert.Equal("My Job", job.Title);
        }

        var analyze = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{id}/analyze", token, new { force = true });

        Assert.Equal("My Job", (await ApiClient.ReadJson(analyze)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Put_empty_title_resets_and_next_analysis_fills_it()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { title = "" });

        var cleared = await ApiClient.ReadJson(put);
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("title").ValueKind);

        await using (var db = factory.CreateDbContext())
        {
            var job = await db.JobDescriptions.AsNoTracking().SingleAsync(job => job.Id == id, Ct);
            Assert.False(job.TitleIsUserSet);
            Assert.Null(job.Title);
        }

        var analyze = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{id}/analyze", token, new { force = true });

        Assert.Equal("Backend Engineer", (await ApiClient.ReadJson(analyze)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Put_empty_company_clears_it()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { company = "" });

        var body = await ApiClient.ReadJson(put);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("company").ValueKind);
        Assert.Equal("Backend Engineer", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Put_title_over_200_is_400()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { title = new string('t', 201) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Use at most 200 characters.", Messages(await ApiClient.ReadJson(response), "title"));
    }

    [Fact]
    public async Task Put_text_on_unused_version_updates_in_place()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { text = UniqueText() });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var version = (await ApiClient.ReadJson(put)).GetProperty("latestVersion");
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());
        Assert.Equal(2, ai.Calls.Count);

        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.JobDescriptionVersions.CountAsync(v => v.JobDescriptionId == id, Ct));
    }

    [Fact]
    public async Task Put_text_on_used_version_creates_version_2()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await CreateAsync(client, token);
        var id = created.GetProperty("id").GetGuid();
        var original = created.GetProperty("latestVersion").GetProperty("text").GetString()!;
        await MarkUsedAsync(created.GetProperty("latestVersion").GetProperty("id").GetGuid());

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { text = UniqueText() });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var version = (await ApiClient.ReadJson(put)).GetProperty("latestVersion");
        Assert.Equal(2, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());

        await using var db = factory.CreateDbContext();
        var versions = await db.JobDescriptionVersions.AsNoTracking()
            .Where(v => v.JobDescriptionId == id)
            .OrderBy(v => v.VersionNumber)
            .ToListAsync(Ct);
        Assert.Equal(2, versions.Count);
        Assert.Equal(original, versions[0].RawText);
    }

    [Fact]
    public async Task Put_same_text_with_outer_whitespace_is_a_no_op()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var text = UniqueText();
        var created = await CreateAsync(client, token, text);
        var id = created.GetProperty("id").GetGuid();
        var updatedAt = created.GetProperty("latestVersion").GetProperty("updatedAt").GetDateTimeOffset();
        Assert.Single(ai.Calls);

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { text = text + "\n" });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var version = (await ApiClient.ReadJson(put)).GetProperty("latestVersion");
        Assert.Single(ai.Calls);
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal(updatedAt, version.GetProperty("updatedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Put_analysis_stores_edit_and_same_text_reanalysis_returns_it()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var text = UniqueText();
        var created = await CreateAsync(client, token, text);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();

        var put = await PutAnalysisAsync(client, token, id, versionId, AnalysisPayload("Edited Title"));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var body = await ApiClient.ReadJson(put);
        var version = body.GetProperty("latestVersion");
        Assert.True(version.GetProperty("analysisEdited").GetBoolean());
        Assert.Equal("Edited Title", version.GetProperty("analysis").GetProperty("title").GetString());
        Assert.Equal("Backend Engineer", body.GetProperty("title").GetString());

        var calls = ai.Calls.Count;
        var second = await CreateAsync(client, token, text);
        Assert.Equal("Edited Title", second.GetProperty("latestVersion").GetProperty("analysis").GetProperty("title").GetString());
        Assert.True(second.GetProperty("latestVersion").GetProperty("analysisEdited").GetBoolean());
        Assert.Equal(calls, ai.Calls.Count);
    }

    [Fact]
    public async Task Put_analysis_invalid_names_path()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await CreateAsync(client, token);

        var response = await PutAnalysisAsync(
            client, token,
            created.GetProperty("id").GetGuid(),
            created.GetProperty("latestVersion").GetProperty("id").GetGuid(),
            AnalysisPayload(seniority: "expert"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("This value isn't valid.", Messages(await ApiClient.ReadJson(response), "/seniority"));
    }

    [Fact]
    public async Task Put_analysis_unknown_skill_key_is_400()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await CreateAsync(client, token);

        var response = await PutAnalysisAsync(
            client, token,
            created.GetProperty("id").GetGuid(),
            created.GetProperty("latestVersion").GetProperty("id").GetGuid(),
            AnalysisPayload(skillKey: "not-a-skill"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "Choose a skill from the catalogue.",
            Messages(await ApiClient.ReadJson(response), "/requiredSkills/0/skillKey"));
    }

    [Fact]
    public async Task Put_analysis_on_old_version_is_409_NOT_LATEST()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await CreateAsync(client, token);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();
        await MarkUsedAsync(versionId);
        await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { text = UniqueText() });

        var response = await PutAnalysisAsync(client, token, id, versionId, AnalysisPayload());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "DOCUMENT_VERSION_NOT_LATEST",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Put_analysis_unknown_version_is_404_DOCUMENT_VERSION_NOT_FOUND()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var response = await PutAnalysisAsync(client, token, id, Guid.NewGuid(), AnalysisPayload());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            "DOCUMENT_VERSION_NOT_FOUND",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Put_analysis_does_not_change_title()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await CreateAsync(client, token);

        var response = await PutAnalysisAsync(
            client, token,
            created.GetProperty("id").GetGuid(),
            created.GetProperty("latestVersion").GetProperty("id").GetGuid(),
            AnalysisPayload("Something Else"));

        Assert.Equal("Backend Engineer", (await ApiClient.ReadJson(response)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Analyze_force_overwrites_edit()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var text = UniqueText();
        var created = await CreateAsync(client, token, text);
        var id = created.GetProperty("id").GetGuid();
        await PutAnalysisAsync(
            client, token, id,
            created.GetProperty("latestVersion").GetProperty("id").GetGuid(),
            AnalysisPayload("Edited Title"));

        ai.Respond = _ => AnalysisModel("Fresh Title");
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{id}/analyze", token, new { force = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        Assert.Equal("Fresh Title", version.GetProperty("analysis").GetProperty("title").GetString());
        Assert.False(version.GetProperty("analysisEdited").GetBoolean());

        await using var db = factory.CreateDbContext();
        var entry = await db.DocumentAnalysisCache.AsNoTracking()
            .SingleAsync(e => e.Kind == "job_description" && e.TextHash == TextHash.Compute(text), Ct);
        Assert.False(entry.Edited);
        Assert.Contains("Fresh Title", entry.Analysis);
    }

    [Fact]
    public async Task Analyze_retry_after_failure_completes()
    {
        var ai = new FakeAiProvider
        {
            Fail = new AiProviderUnavailableException(),
            Respond = _ => AnalysisModel(),
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await CreateAsync(client, token);
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal(
            "failed",
            created.GetProperty("latestVersion").GetProperty("analysisStatus").GetString());

        ai.Fail = null;
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{id}/analyze", token, new { force = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());
        Assert.Equal("Backend Engineer", version.GetProperty("analysis").GetProperty("title").GetString());
    }

    [Fact]
    public async Task Analyze_force_failure_on_completed_returns_problem_and_keeps_analysis()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        ai.Fail = new AiProviderUnavailableException();
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{id}/analyze", token, new { force = true });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(
            "AI_PROVIDER_TEMPORARILY_UNAVAILABLE",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());

        var detail = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/job-descriptions/{id}", Ct));
        var version = detail.GetProperty("latestVersion");
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());
        Assert.Equal("Backend Engineer", version.GetProperty("analysis").GetProperty("title").GetString());
    }

    [Fact]
    public async Task Get_normalizes_a_legacy_stored_analysis_shape()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await CreateAsync(client, token);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();
        const string legacy = """
            {"summary":"Legacy summary","seniority":"staff","skills":["ASP.NET Core","EF Core"],"responsibilities":["Design REST APIs"]}
            """;

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE job_description_versions SET analysis = CAST({legacy} AS jsonb) WHERE id = {versionId}",
                Ct);
        }

        var response = await client.GetAsync($"/api/v1/job-descriptions/{id}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        var analysis = version.GetProperty("analysis");
        Assert.Equal(string.Empty, analysis.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, analysis.GetProperty("company").ValueKind);
        Assert.Equal("Legacy summary", analysis.GetProperty("summary").GetString());
        Assert.Equal("unknown", analysis.GetProperty("seniority").GetString());
        var requiredSkills = analysis.GetProperty("requiredSkills");
        Assert.Equal(2, requiredSkills.GetArrayLength());
        Assert.Equal("ASP.NET Core", requiredSkills[0].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, requiredSkills[0].GetProperty("skillKey").ValueKind);
        Assert.Equal("EF Core", requiredSkills[1].GetProperty("name").GetString());
        Assert.Empty(analysis.GetProperty("niceToHaveSkills").EnumerateArray());
        Assert.Equal(
            ["Design REST APIs"],
            analysis.GetProperty("responsibilities").EnumerateArray().Select(value => value.GetString()).ToArray());
    }

    [Fact]
    public async Task Archive_then_restore_round_trips_and_archived_still_editable()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await CreateAsync(client, token)).GetProperty("id").GetGuid();

        var archived = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{id}/archive", token, null);
        Assert.Equal("archived", (await ApiClient.ReadJson(archived)).GetProperty("status").GetString());

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", token, new { text = UniqueText() });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal("archived", (await ApiClient.ReadJson(put)).GetProperty("status").GetString());

        var restored = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/job-descriptions/{id}/restore", token, null);
        Assert.Equal("active", (await ApiClient.ReadJson(restored)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Signed_out_requests_are_401()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });

        var response = await client.GetAsync("/api/v1/job-descriptions", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Mutation_without_csrf_is_400()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/job-descriptions", null, new { text = UniqueText() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Problem_details_never_echo_document_text()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var text = "SECRET-DOCUMENT-" + new string('x', 50_001);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/job-descriptions", token, new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("SECRET-DOCUMENT", await response.Content.ReadAsStringAsync(Ct));
    }

    private static FakeAiProvider Ai() => new() { Respond = _ => AnalysisModel() };

    private static JobDescriptionAnalysis AnalysisModel(string title = "Backend Engineer", string? company = "Acme") =>
        new(title, company, "Builds APIs.", "senior", [new Skill("ASP.NET Core", null)], [], ["Design services."]);

    private static object AnalysisPayload(
        string title = "Edited Title",
        string? company = "Acme",
        string seniority = "senior",
        string? skillKey = null) => new
    {
        title,
        company,
        summary = "Summary",
        seniority,
        requiredSkills = new[] { new { name = "ASP.NET Core", skillKey } },
        niceToHaveSkills = Array.Empty<object>(),
        responsibilities = new[] { "Design services." },
    };

    private static string UniqueText() => $"Senior .NET role {Guid.NewGuid():N}";

    private static async Task<JsonElement> CreateAsync(HttpClient client, string token, string? text = null) =>
        await ApiClient.ReadJson(await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/job-descriptions", token, new { text = text ?? UniqueText() }));

    private static async Task<HttpResponseMessage> PutAnalysisAsync(
        HttpClient client,
        string token,
        Guid id,
        Guid versionId,
        object body) =>
        await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/job-descriptions/{id}/versions/{versionId}/analysis",
            token,
            body);

    private async Task MarkUsedAsync(Guid versionId)
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE job_description_versions SET used_at = now() WHERE id = {versionId}", Ct);
    }

    private static IEnumerable<string> Messages(JsonElement body, string key) =>
        body.GetProperty("errors").GetProperty(key).EnumerateArray().Select(message => message.GetString()!);

    private static List<Guid> Ids(JsonElement list, params Guid[] mine) =>
        list.EnumerateArray()
            .Select(job => job.GetProperty("id").GetGuid())
            .Where(mine.Contains)
            .ToList();
}
