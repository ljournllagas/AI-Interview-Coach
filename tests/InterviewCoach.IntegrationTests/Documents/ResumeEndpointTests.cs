using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Documents;

[Collection("api-study")]
public sealed class ResumeEndpointTests(ApiFactory factory)
{
    private const string Pdf = "application/pdf";

    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_and_get_shapes()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await UploadAsync(client, token, storage);
        var id = created.GetProperty("id").GetGuid();

        var list = await ApiClient.ReadJson(await client.GetAsync("/api/v1/resumes", Ct));
        var item = list.EnumerateArray().Single(resume => resume.GetProperty("id").GetGuid() == id);
        Assert.Equal("cv", item.GetProperty("displayName").GetString());
        Assert.Equal("active", item.GetProperty("status").GetString());
        Assert.Equal(1, item.GetProperty("latestVersionNumber").GetInt32());
        Assert.Equal("completed", item.GetProperty("extractionStatus").GetString());
        Assert.Equal("completed", item.GetProperty("analysisStatus").GetString());
        Assert.True(item.TryGetProperty("updatedAt", out _));

        var response = await client.GetAsync($"/api/v1/resumes/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await ApiClient.ReadJson(response);
        Assert.Equal(id, detail.GetProperty("id").GetGuid());
        Assert.Equal("cv", detail.GetProperty("displayName").GetString());
        Assert.Equal("active", detail.GetProperty("status").GetString());
        var version = detail.GetProperty("latestVersion");
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal("cv.pdf", version.GetProperty("originalFileName").GetString());
        Assert.Equal(Pdf, version.GetProperty("contentType").GetString());
        Assert.True(version.GetProperty("fileSizeBytes").GetInt64() > 0);
        Assert.Equal("completed", version.GetProperty("extractionStatus").GetString());
        Assert.Equal(JsonValueKind.Null, version.GetProperty("extractionError").ValueKind);
        Assert.Contains("Built APIs with EF Core.", version.GetProperty("extractedText").GetString());
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());
        Assert.False(detail.TryGetProperty("r2ObjectKey", out _));
        Assert.DoesNotContain("r2.test", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Get_unknown_is_404_RESUME_NOT_FOUND()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await client.GetAsync($"/api/v1/resumes/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            "RESUME_NOT_FOUND",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Rename_validates_1_to_200()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await UploadAsync(client, token, storage)).GetProperty("id").GetGuid();

        foreach (var displayName in new[] { "", "   ", new string('n', 201) })
        {
            var response = await ApiClient.SendAsync(
                client, HttpMethod.Put, $"/api/v1/resumes/{id}", token, new { displayName });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(
                "Use between 1 and 200 characters.",
                Messages(await ApiClient.ReadJson(response), "displayName"));
        }

        var rename = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/resumes/{id}", token, new { displayName = "  My CV  " });
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        Assert.Equal("My CV", (await ApiClient.ReadJson(rename)).GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Extracted_text_edit_in_place_reanalyses()
    {
        var ai = Ai();
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(ai, storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await UploadAsync(client, token, storage);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();
        var callsBefore = ai.Calls.Count;

        var response = await PutTextAsync(client, token, id, versionId, UniqueText());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());
        Assert.Equal(callsBefore + 1, ai.Calls.Count);
    }

    [Fact]
    public async Task Extracted_text_edit_on_used_version_copies_object_and_creates_v2()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await UploadAsync(client, token, storage);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();
        var oldKey = $"resumes/{id}/{versionId}.pdf";
        Assert.True(storage.Objects.ContainsKey(oldKey));
        await MarkUsedAsync(versionId);

        var response = await PutTextAsync(client, token, id, versionId, UniqueText());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        var newVersionId = version.GetProperty("id").GetGuid();
        Assert.Equal(2, version.GetProperty("versionNumber").GetInt32());
        Assert.NotEqual(versionId, newVersionId);
        Assert.True(storage.Objects.ContainsKey(oldKey));
        Assert.True(storage.Objects.ContainsKey($"resumes/{id}/{newVersionId}.pdf"));
    }

    [Fact]
    public async Task Extracted_text_on_failed_extraction_is_409_EXTRACTION_FAILED()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = File.ReadAllBytes(Path.Combine(RepoPaths.DocumentFixtures, "image-only.pdf"));
        var created = await UploadAsync(client, token, storage, content);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();

        var response = await PutTextAsync(client, token, id, versionId, UniqueText());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "DOCUMENT_EXTRACTION_FAILED",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Extracted_text_on_old_version_is_409_NOT_LATEST()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await UploadAsync(client, token, storage);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();
        await MarkUsedAsync(versionId);
        await PutTextAsync(client, token, id, versionId, UniqueText());

        var response = await PutTextAsync(client, token, id, versionId, UniqueText());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "DOCUMENT_VERSION_NOT_LATEST",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Analysis_put_on_failed_extraction_is_409()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = File.ReadAllBytes(Path.Combine(RepoPaths.DocumentFixtures, "image-only.pdf"));
        var created = await UploadAsync(client, token, storage, content);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();

        var response = await PutAnalysisAsync(client, token, id, versionId, AnalysisPayload());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "DOCUMENT_EXTRACTION_FAILED",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Analyze_on_failed_extraction_is_409()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = File.ReadAllBytes(Path.Combine(RepoPaths.DocumentFixtures, "image-only.pdf"));
        var id = (await UploadAsync(client, token, storage, content)).GetProperty("id").GetGuid();

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/resumes/{id}/analyze", token, new { force = true });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "DOCUMENT_EXTRACTION_FAILED",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Analysis_put_then_force_analyze_overwrites()
    {
        var ai = Ai();
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(ai, storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await UploadAsync(client, token, storage);
        var id = created.GetProperty("id").GetGuid();
        var versionId = created.GetProperty("latestVersion").GetProperty("id").GetGuid();

        var put = await PutAnalysisAsync(client, token, id, versionId, AnalysisPayload("Edited summary"));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var edited = (await ApiClient.ReadJson(put)).GetProperty("latestVersion");
        Assert.True(edited.GetProperty("analysisEdited").GetBoolean());
        Assert.Equal("Edited summary", edited.GetProperty("analysis").GetProperty("summary").GetString());

        ai.Respond = _ => ResumeModel("Fresh summary");
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/resumes/{id}/analyze", token, new { force = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        Assert.Equal("Fresh summary", version.GetProperty("analysis").GetProperty("summary").GetString());
        Assert.False(version.GetProperty("analysisEdited").GetBoolean());
    }

    [Fact]
    public async Task Archive_restore()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = (await UploadAsync(client, token, storage)).GetProperty("id").GetGuid();

        var archived = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/resumes/{id}/archive", token, null);
        Assert.Equal("archived", (await ApiClient.ReadJson(archived)).GetProperty("status").GetString());

        var restored = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/resumes/{id}/restore", token, null);
        Assert.Equal("active", (await ApiClient.ReadJson(restored)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Signed_out_is_401()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });

        var response = await client.GetAsync("/api/v1/resumes", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static FakeAiProvider Ai() => new() { Respond = _ => ResumeModel() };

    private static ResumeAnalysis ResumeModel(string summary = "Experienced engineer.") =>
        new(summary, "senior", 6, [new Skill("C#", null)],
            [new ResumeRole("Engineer", "Acme", "2020-01", null, ["Built APIs."])]);

    private static object AnalysisPayload(string summary = "Edited summary") => new
    {
        summary,
        senioritySignal = "senior",
        yearsOfExperience = 5,
        skills = new[] { new { name = "C#", skillKey = (string?)null } },
        roles = new[]
        {
            new
            {
                title = "Engineer",
                company = "Acme",
                startDate = "2020-01",
                endDate = (string?)null,
                highlights = new[] { "Built APIs." },
            },
        },
    };

    private static string UniqueText() => $"Corrected resume text {Guid.NewGuid():N}";

    private static string Sha(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private static async Task<JsonElement> UploadAsync(
        HttpClient client,
        string token,
        InMemoryDocumentStorage storage,
        byte[]? content = null)
    {
        content ??= File.ReadAllBytes(Path.Combine(RepoPaths.DocumentFixtures, "text.pdf"));
        var intentResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            new { fileName = "cv.pdf", contentType = Pdf, sizeBytes = content.Length, sha256 = Sha(content) });
        var intent = await ApiClient.ReadJson(intentResponse);
        storage.Objects[InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!)] = content;
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/complete-upload",
            token,
            new { uploadId = intent.GetProperty("uploadId").GetString() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<HttpResponseMessage> PutTextAsync(
        HttpClient client,
        string token,
        Guid id,
        Guid versionId,
        string text) =>
        await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/resumes/{id}/versions/{versionId}/extracted-text",
            token,
            new { text });

    private static async Task<HttpResponseMessage> PutAnalysisAsync(
        HttpClient client,
        string token,
        Guid id,
        Guid versionId,
        object body) =>
        await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/resumes/{id}/versions/{versionId}/analysis",
            token,
            body);

    private async Task MarkUsedAsync(Guid versionId)
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE resume_versions SET used_at = now() WHERE id = {versionId}", Ct);
    }

    private static IEnumerable<string> Messages(JsonElement body, string key) =>
        body.GetProperty("errors").GetProperty(key).EnumerateArray().Select(message => message.GetString()!);
}
