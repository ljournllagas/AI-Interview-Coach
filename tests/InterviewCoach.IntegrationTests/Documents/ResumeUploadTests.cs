using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InterviewCoach.IntegrationTests.Documents;

[Collection("api-study")]
public sealed class ResumeUploadTests(ApiFactory factory)
{
    private const string Pdf = "application/pdf";
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Intent_returns_presigned_url_with_required_content_type_and_writes_no_rows()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        long resumes;
        long versions;
        await using (var db = factory.CreateDbContext())
        {
            resumes = db.Resumes.Count();
            versions = db.ResumeVersions.Count();
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            IntentBody("cv.pdf", Pdf, content));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Contains("/incoming/", body.GetProperty("uploadUrl").GetString());
        Assert.Equal(Pdf, body.GetProperty("requiredHeaders").GetProperty("Content-Type").GetString());
        Assert.True(body.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);

        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(resumes, db.Resumes.Count());
            Assert.Equal(versions, db.ResumeVersions.Count());
        }
    }

    [Fact]
    public async Task Upload_intent_unauthenticated_is_401()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        using var client = Client(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token: null,
            IntentBody("cv.pdf", Pdf, TextPdf()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Complete_upload_unauthenticated_is_401()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        using var client = Client(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/complete-upload",
            token: null,
            new { uploadId = new string('a', 44) });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Complete_upload_via_testing_storage_endpoint_returns_created()
    {
        using var host = factory
            .WithConfig(("TestStorage:Enabled", "true"))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IGenerativeAIProvider>();
                services.AddSingleton<IGenerativeAIProvider>(Ai());
            }));
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        var intent = await CreateIntentAsync(client, token, "cv.pdf", Pdf, content);
        var uploadUrl = intent.GetProperty("uploadUrl").GetString()!;
        Assert.StartsWith("/api/v1/test-storage/incoming/", uploadUrl);

        using (var upload = new HttpRequestMessage(HttpMethod.Put, uploadUrl))
        {
            upload.Content = new ByteArrayContent(content);
            upload.Content.Headers.ContentType = new MediaTypeHeaderValue(Pdf);
            using var uploaded = await client.SendAsync(upload, Ct);
            Assert.Equal(HttpStatusCode.NoContent, uploaded.StatusCode);
        }

        var completed = await CompleteAsync(client, token, intent);

        Assert.Equal(HttpStatusCode.Created, completed.StatusCode);
        var body = await ApiClient.ReadJson(completed);
        Assert.Equal("cv", body.GetProperty("displayName").GetString());
        Assert.Equal("cv.pdf", body.GetProperty("latestVersion").GetProperty("originalFileName").GetString());
        Assert.Equal("completed", body.GetProperty("latestVersion").GetProperty("extractionStatus").GetString());
    }

    [Fact]
    public async Task Intent_rejects_wrong_type()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var before = await ResumeRowCountsAsync();

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            IntentBody("cv.txt", "text/plain", "hello"u8.ToArray()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("UPLOAD_INVALID_TYPE", body.GetProperty("code").GetString());
        Assert.Equal("Upload a PDF or DOCX file.", body.GetProperty("detail").GetString());
        Assert.Equal(before, await ResumeRowCountsAsync());
    }

    [Fact]
    public async Task Intent_rejects_mismatched_extension()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            IntentBody("cv.docx", Pdf, TextPdf()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "UPLOAD_INVALID_TYPE",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Intent_rejects_zero_and_over_5MB()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        foreach (var size in new long[] { 0, DocumentLimits.MaxFileBytes + 1 })
        {
            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                "/api/v1/resumes/upload-intents",
                token,
                new { fileName = "cv.pdf", contentType = Pdf, sizeBytes = size, sha256 = new string('a', 64) });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("UPLOAD_TOO_LARGE", body.GetProperty("code").GetString());
            Assert.Equal("Files can be at most 5 MB.", body.GetProperty("detail").GetString());
        }
    }

    [Fact]
    public async Task Intent_unknown_resume_is_404()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            IntentBody("cv.pdf", Pdf, TextPdf(), Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            "RESUME_NOT_FOUND",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Intent_accepts_uppercase_extension()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            IntentBody("CV.PDF", Pdf, TextPdf()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Complete_creates_resume_v1_with_analysis_and_moves_object()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();

        var (response, body) = await UploadAsync(client, token, storage, content);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal("cv", body.GetProperty("displayName").GetString());
        var version = body.GetProperty("latestVersion");
        var versionId = version.GetProperty("id").GetGuid();
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal("completed", version.GetProperty("extractionStatus").GetString());
        Assert.Equal("completed", version.GetProperty("analysisStatus").GetString());
        Assert.Equal(Pdf, version.GetProperty("contentType").GetString());
        Assert.Contains("Built APIs with EF Core.", version.GetProperty("extractedText").GetString());

        Assert.DoesNotContain(storage.Objects.Keys, key => key.StartsWith("incoming/", StringComparison.Ordinal));
        Assert.True(storage.Objects.ContainsKey($"resumes/{id}/{versionId}.pdf"));

        var raw = await response.Content.ReadAsStringAsync(Ct);
        Assert.False(body.TryGetProperty("r2ObjectKey", out _));
        Assert.DoesNotContain("https://r2.test", raw);
    }

    [Fact]
    public async Task Complete_names_resume_from_base_file_name()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();

        var (_, body) = await UploadAsync(
            client,
            token,
            storage,
            content,
            @"C:\fakepath\" + new string('a', 300) + ".pdf");

        Assert.Equal(new string('a', 200), body.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Complete_with_resumeId_creates_version_2()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        var (_, first) = await UploadAsync(client, token, storage, content);
        var id = first.GetProperty("id").GetGuid();

        var (response, second) = await UploadAsync(client, token, storage, content, "cv.pdf", Pdf, id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(id, second.GetProperty("id").GetGuid());
        Assert.Equal("cv", second.GetProperty("displayName").GetString());
        Assert.Equal(2, second.GetProperty("latestVersion").GetProperty("versionNumber").GetInt32());
    }

    [Fact]
    public async Task Complete_replay_returns_200_same_resume_and_no_new_version()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        var intent = await CreateIntentAsync(client, token, "cv.pdf", Pdf, content);
        storage.Objects[InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!)] = content;
        var first = await CompleteAsync(client, token, intent);
        var firstBody = await ApiClient.ReadJson(first);
        var id = firstBody.GetProperty("id").GetGuid();

        var replay = await CompleteAsync(client, token, intent);

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(id, (await ApiClient.ReadJson(replay)).GetProperty("id").GetGuid());
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, db.ResumeVersions.Count(version => version.ResumeId == id));
    }

    [Fact]
    public async Task Complete_concurrent_same_intent_returns_one_version()
    {
        var storage = new InMemoryDocumentStorage();
        var barrier = new BarrierStorage(storage);
        using var host = factory.WithDocumentFakes(Ai(), barrier);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        var (_, first) = await UploadAsync(client, token, storage, content);
        var id = first.GetProperty("id").GetGuid();

        var intent = await CreateIntentAsync(client, token, "cv.pdf", Pdf, content, id);
        storage.Objects[InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!)] = content;
        barrier.Arm();

        var responses = await Task.WhenAll(
            CompleteAsync(client, token, intent),
            CompleteAsync(client, token, intent));

        Assert.All(
            responses,
            response => Assert.True(
                response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK,
                $"Unexpected status {response.StatusCode}"));
        var ids = new List<Guid>();
        foreach (var response in responses)
        {
            ids.Add((await ApiClient.ReadJson(response)).GetProperty("id").GetGuid());
        }

        Assert.Single(ids.Distinct());
        Assert.Equal(id, ids[0]);
        await using var db = factory.CreateDbContext();
        Assert.Equal(2, db.ResumeVersions.Count(version => version.ResumeId == id));
    }

    [Fact]
    public async Task Complete_rejects_invalid_token()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/complete-upload",
            token,
            new { uploadId = "not-a-token" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("UPLOAD_INVALID", body.GetProperty("code").GetString());
        Assert.Equal("This upload expired. Choose the file again.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Complete_rejects_expired_token()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        var ticket = new UploadTicket(Guid.NewGuid(), "cv.pdf", Pdf, content.Length, Sha(content), null);
        var expired = host.Services.GetRequiredService<UploadTokens>()
            .Create(ticket, DateTimeOffset.UtcNow.AddMinutes(-1));

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/complete-upload",
            token,
            new { uploadId = expired });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "UPLOAD_INVALID",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Complete_rejects_missing_object()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var intent = await CreateIntentAsync(client, token, "cv.pdf", Pdf, TextPdf());
        var before = await ResumeRowCountsAsync();

        var response = await CompleteAsync(client, token, intent);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "UPLOAD_INVALID",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.Equal(before, await ResumeRowCountsAsync());
    }

    [Fact]
    public async Task Complete_rejects_size_mismatch_and_deletes()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        var intent = await CreateIntentAsync(
            client, token, "cv.pdf", Pdf, content, declaredSize: content.Length + 1);
        var key = InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!);
        storage.Objects[key] = content;

        var response = await CompleteAsync(client, token, intent);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "UPLOAD_INVALID",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.False(storage.Objects.ContainsKey(key));
    }

    [Fact]
    public async Task Complete_rejects_hash_mismatch_and_deletes()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = TextPdf();
        var intent = await CreateIntentAsync(
            client, token, "cv.pdf", Pdf, content, declaredHash: Sha("other"u8.ToArray()));
        var key = InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!);
        storage.Objects[key] = content;
        var before = await ResumeRowCountsAsync();

        var response = await CompleteAsync(client, token, intent);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "UPLOAD_INVALID",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.False(storage.Objects.ContainsKey(key));
        Assert.Equal(before, await ResumeRowCountsAsync());
    }

    [Fact]
    public async Task Complete_rejects_object_over_5MB_and_deletes()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = new byte[DocumentLimits.MaxFileBytes + 1];
        "%PDF-"u8.CopyTo(content);
        var intent = await CreateIntentAsync(
            client, token, "cv.pdf", Pdf, content, declaredSize: DocumentLimits.MaxFileBytes);
        var key = InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!);
        storage.Objects[key] = content;

        var response = await CompleteAsync(client, token, intent);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "UPLOAD_INVALID",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.False(storage.Objects.ContainsKey(key));
    }

    [Fact]
    public async Task Complete_rejects_signature_mismatch_with_INVALID_TYPE_and_deletes()
    {
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(Ai(), storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = File.ReadAllBytes(Path.Combine(RepoPaths.DocumentFixtures, "resume.docx"));
        var intent = await CreateIntentAsync(client, token, "cv.pdf", Pdf, content);
        var key = InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!);
        storage.Objects[key] = content;
        var before = await ResumeRowCountsAsync();

        var response = await CompleteAsync(client, token, intent);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "UPLOAD_INVALID_TYPE",
            (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.False(storage.Objects.ContainsKey(key));
        Assert.Equal(before, await ResumeRowCountsAsync());
    }

    [Fact]
    public async Task Complete_image_only_pdf_returns_201_NO_TEXT_pending_and_no_ai_call()
    {
        var ai = Ai();
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(ai, storage);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var content = File.ReadAllBytes(Path.Combine(RepoPaths.DocumentFixtures, "image-only.pdf"));

        var (response, body) = await UploadAsync(client, token, storage, content);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var version = body.GetProperty("latestVersion");
        Assert.Equal("failed", version.GetProperty("extractionStatus").GetString());
        Assert.Equal("NO_TEXT", version.GetProperty("extractionError").GetString());
        Assert.Equal("pending", version.GetProperty("analysisStatus").GetString());
        Assert.Equal(JsonValueKind.Null, version.GetProperty("analysis").ValueKind);
        Assert.Empty(ai.Calls);
    }

    [Fact]
    public async Task Rejections_never_echo_file_name()
    {
        using var host = factory.WithDocumentFakes(Ai(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            IntentBody(@"C:\fakepath\SECRET-RESUME.txt", "text/plain", "hello"u8.ToArray()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("SECRET-RESUME", await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>Holds both copies until both requests are past the replay check, so the insert races.</summary>
    private sealed class BarrierStorage(InMemoryDocumentStorage inner) : IDocumentStorage
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrivals;
        private volatile bool armed;

        public void Arm() => armed = true;

        public PresignedUpload CreateUploadUrl(string key, string contentType, TimeSpan lifetime) =>
            inner.CreateUploadUrl(key, contentType, lifetime);

        public Task<StoredObject?> ReadAsync(string key, long maxBytes, CancellationToken cancellationToken) =>
            inner.ReadAsync(key, maxBytes, cancellationToken);

        public Task WriteAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken) =>
            inner.WriteAsync(key, content, contentType, cancellationToken);

        public async Task CopyAsync(string sourceKey, string destinationKey, CancellationToken cancellationToken)
        {
            await inner.CopyAsync(sourceKey, destinationKey, cancellationToken);
            if (!armed)
            {
                return;
            }

            if (Interlocked.Increment(ref arrivals) == 2)
            {
                release.SetResult();
            }

            await release.Task.WaitAsync(cancellationToken);
        }

        public Task DeleteAsync(string key, CancellationToken cancellationToken) =>
            inner.DeleteAsync(key, cancellationToken);
    }

    private async Task<(long Resumes, long Versions)> ResumeRowCountsAsync()
    {
        await using var db = factory.CreateDbContext();
        return (db.Resumes.Count(), db.ResumeVersions.Count());
    }

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

    private static FakeAiProvider Ai() => new() { Respond = _ => ResumeModel() };
    private static ResumeAnalysis ResumeModel() =>
        new("Experienced engineer.", "senior", 6, [new Skill("C#", null)],
            [new ResumeRole("Engineer", "Acme", "2020-01", null, ["Built APIs."])]);

    private static byte[] TextPdf() =>
        File.ReadAllBytes(Path.Combine(RepoPaths.DocumentFixtures, "text.pdf"));

    private static string Sha(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private static object IntentBody(string fileName, string contentType, byte[] content, Guid? resumeId = null) =>
        new { fileName, contentType, sizeBytes = content.Length, sha256 = Sha(content), resumeId };

    private static async Task<JsonElement> CreateIntentAsync(
        HttpClient client,
        string token,
        string fileName,
        string contentType,
        byte[] content,
        Guid? resumeId = null,
        long? declaredSize = null,
        string? declaredHash = null)
    {
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/upload-intents",
            token,
            new
            {
                fileName,
                contentType,
                sizeBytes = declaredSize ?? content.Length,
                sha256 = declaredHash ?? Sha(content),
                resumeId,
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<HttpResponseMessage> CompleteAsync(
        HttpClient client,
        string token,
        JsonElement intent) =>
        await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/resumes/complete-upload",
            token,
            new { uploadId = intent.GetProperty("uploadId").GetString() });

    private static async Task<(HttpResponseMessage Response, JsonElement Body)> UploadAsync(
        HttpClient client,
        string token,
        InMemoryDocumentStorage storage,
        byte[] content,
        string fileName = "cv.pdf",
        string contentType = Pdf,
        Guid? resumeId = null)
    {
        var intent = await CreateIntentAsync(client, token, fileName, contentType, content, resumeId);
        storage.Objects[InMemoryDocumentStorage.KeyFromUrl(intent.GetProperty("uploadUrl").GetString()!)] = content;
        var response = await CompleteAsync(client, token, intent);
        return (response, await ApiClient.ReadJson(response));
    }
}
