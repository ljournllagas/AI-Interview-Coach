using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class InterviewCreateTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string ProfileKey = "dotnet-backend-engineer";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Create_returns_201_envelope_defaults_and_reservation_row()
    {
        var ai = new FakeAiProvider { Respond = _ => throw new InvalidOperationException("Creation must not call AI.") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var interview = body.GetProperty("interview");
        var id = interview.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/interviews/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("ready", interview.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, interview.GetProperty("pausedReason").ValueKind);
        Assert.Equal(ProfileKey, interview.GetProperty("careerProfileKey").GetString());
        Assert.Equal(3, interview.GetProperty("profileVersionNumber").GetInt32());
        Assert.Equal("mid", interview.GetProperty("targetLevel").GetString());
        Assert.Equal("mid", interview.GetProperty("startingLevel").GetString());
        Assert.Equal(".NET Backend Engineer", interview.GetProperty("targetRoleTitle").GetString());
        Assert.Equal("interview", interview.GetProperty("mode").GetString());
        Assert.Equal("text", interview.GetProperty("channel").GetString());
        Assert.Equal(30, interview.GetProperty("durationLimitMinutes").GetInt32());
        Assert.Equal(0, interview.GetProperty("activeSeconds").GetInt32());
        Assert.Equal(1.25m, interview.GetProperty("reservationPhp").GetDecimal());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("latestTurn").ValueKind);
        Assert.False(body.GetProperty("ended").GetBoolean());
        Assert.NotEmpty(interview.GetProperty("coverage").EnumerateArray());
        Assert.Empty(ai.Calls);

        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
        Assert.Equal("ready", row.Status);
        Assert.Equal(3, row.ProfileVersionNumber);
        Assert.NotNull(row.ReservationLedgerEntryId);
        using var plan = JsonDocument.Parse(row.Plan);
        Assert.Equal("interview-turn-8", plan.RootElement.GetProperty("promptVersion").GetString());
        var mix = plan.RootElement.GetProperty("questionTypeMix");
        Assert.True(mix.TryGetProperty("codeWriting", out var codeWriting));
        Assert.Equal(0.2m, codeWriting.GetDecimal());
        Assert.Equal(1m, mix.EnumerateObject().Sum(entry => entry.Value.GetDecimal()));
        var ledger = await db.AiUsageLedger.AsNoTracking()
            .SingleAsync(entry => entry.OperationId == $"interview:{id}:reservation", Ct);
        Assert.Equal("interview.reservation", ledger.TaskAlias);
        Assert.Equal("test-reasoning", ledger.ModelId);
        Assert.Equal(0, ledger.InputTokens);
        Assert.Equal(0, ledger.OutputTokens);
        Assert.Equal(1.25m, ledger.EstimatedCostPhp);
        Assert.Equal(1.25m / 56.5m, ledger.EstimatedCostUsd, 7);
        Assert.Equal(56.5m, ledger.FxPhpPerUsd);
        Assert.Equal("test-card", ledger.RateCardVersion);
        Assert.Equal("reserved", ledger.ReservationStatus);
        Assert.Null(ledger.ReconciledAt);
    }

    [Fact]
    public async Task Create_chooses_a_theme_the_learner_did_not_answer_on_any_profile()
    {
        await using (var db = Factory.CreateDbContext())
        {
            var earlier = await SeedInterviewAsync(
                db, InterviewStatuses.Ended, profileKey: "engineering-manager");
            var now = DateTimeOffset.UtcNow;
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = earlier.Id,
                Sequence = 1,
                CompetencyKey = "behavioral.conflict",
                QuestionType = "behavioral",
                Question = "Tell me about a disagreement.",
                Answer = "I disagreed about a design.",
                AnsweredAt = now,
                CreatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
        }

        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await SendAsync(client, token, Body());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await ApiClient.ReadJson(response)).GetProperty("interview").GetProperty("id").GetGuid();
        await using var verify = Factory.CreateDbContext();
        var row = await verify.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
        using var plan = JsonDocument.Parse(row.Plan);
        Assert.Equal(
            ["behavioral.failure"],
            plan.RootElement.GetProperty("behavioralThemes").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task Create_includes_a_preferred_competency_in_the_plan()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/interviews",
            token,
            Body(targetCompetencyKey: "dotnet.performance-reliability"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var coverage = body.GetProperty("interview").GetProperty("coverage").EnumerateArray()
            .Select(item => item.GetProperty("competencyKey").GetString())
            .ToList();
        Assert.Contains("dotnet.performance-reliability", coverage);
    }

    [Fact]
    public async Task Create_rejects_invalid_channel_with_the_channel_message()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body(channel: "carrier-pigeon"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Choose text or voice.", Messages(await ApiClient.ReadJson(response), "channel"));
    }

    [Fact]
    public async Task Create_rejects_missing_and_invalid_fields()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var missing = await SendAsync(client, token, new { });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var body = await ApiClient.ReadJson(missing);
        Assert.Contains("Choose a career profile.", Messages(body, "careerProfileKey"));
        Assert.Contains("Choose a target level.", Messages(body, "targetLevel"));
        Assert.Contains("Choose interview or learning.", Messages(body, "mode"));
        Assert.Contains("Choose text or voice.", Messages(body, "channel"));

        var badLevel = await SendAsync(client, token, Body(targetLevel: "expert"));
        Assert.Contains("Choose a target level.", Messages(await ApiClient.ReadJson(badLevel), "targetLevel"));

        var badMode = await SendAsync(client, token, Body(mode: "quiz"));
        Assert.Contains("Choose interview or learning.", Messages(await ApiClient.ReadJson(badMode), "mode"));

        var badDuration = await SendAsync(client, token, Body(durationLimitMinutes: 20));
        Assert.Contains("Choose a duration.", Messages(await ApiClient.ReadJson(badDuration), "durationLimitMinutes"));
    }

    [Fact]
    public async Task Create_unknown_profile_is_404_CAREER_PROFILE_NOT_FOUND()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await SendAsync(client, token, Body(careerProfileKey: "not-a-profile"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("CAREER_PROFILE_NOT_FOUND", body.GetProperty("code").GetString());
        Assert.Equal("Career Profile not found.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Create_wrong_kind_version_id_is_404_DOCUMENT_VERSION_NOT_FOUND()
    {
        var resumeVersionId = await SeedResumeAsync();
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var wrongKind = await SendAsync(
            client, token, Body(jobDescriptionVersionId: resumeVersionId));
        Assert.Equal(HttpStatusCode.NotFound, wrongKind.StatusCode);
        Assert.Equal(
            "DOCUMENT_VERSION_NOT_FOUND",
            (await ApiClient.ReadJson(wrongKind)).GetProperty("code").GetString());

        var unknown = await SendAsync(client, token, Body(resumeVersionId: Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            "DOCUMENT_VERSION_NOT_FOUND",
            (await ApiClient.ReadJson(unknown)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Create_without_current_consent_is_403_CONSENT_REQUIRED()
    {
        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_at = NULL, ai_consent_version = NULL", Ct);
        }

        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await SendAsync(client, token, Body());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("CONSENT_REQUIRED", body.GetProperty("code").GetString());
        Assert.Equal("AI consent is required.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Create_when_the_reservation_does_not_fit_is_409()
    {
        await using (var db = Factory.CreateDbContext())
        {
            await InsertLedgerRowAsync(db, Guid.NewGuid(), "at-cap", 1000m, DateTimeOffset.UtcNow);
        }

        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await SendAsync(client, token, Body());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("AI_BUDGET_LIMIT_REACHED", body.GetProperty("code").GetString());
        Assert.Equal(
            "The monthly AI budget doesn't have room for this interview.",
            body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Create_with_an_open_interview_is_409_ALREADY_ACTIVE()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var first = await SendAsync(client, token, Body());
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await SendAsync(client, token, Body());

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var body = await ApiClient.ReadJson(second);
        Assert.Equal("INTERVIEW_ALREADY_ACTIVE", body.GetProperty("code").GetString());
        Assert.Equal("Finish or abandon your open interview first.", body.GetProperty("detail").GetString());

        await using var db = Factory.CreateDbContext();
        Assert.Equal(1, await db.Interviews.CountAsync(Ct));
    }

    [Fact]
    public async Task Unknown_profile_is_rejected_before_other_field_validation()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await SendAsync(client, token, Body(careerProfileKey: "nope", targetLevel: "expert"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("CAREER_PROFILE_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Concurrent_creates_produce_one_201_and_one_409()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var responses = await Task.WhenAll(
            SendAsync(client, token, Body()),
            SendAsync(client, token, Body()));

        var statuses = responses.Select(response => (int)response.StatusCode).Order().ToArray();
        Assert.Equal([201, 409], statuses);
        await using var db = Factory.CreateDbContext();
        Assert.Equal(1, await db.Interviews.CountAsync(Ct));
    }

    [Fact]
    public async Task Create_marks_the_selected_document_versions_used()
    {
        var jobVersionId = await SeedJobAsync("Staff Engineer", "Analysed Staff Engineer");
        var resumeVersionId = await SeedResumeAsync();
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await SendAsync(
            client,
            token,
            Body(jobDescriptionVersionId: jobVersionId, resumeVersionId: resumeVersionId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var jobVersion = await db.JobDescriptionVersions.AsNoTracking()
            .SingleAsync(version => version.Id == jobVersionId, Ct);
        var resumeVersion = await db.ResumeVersions.AsNoTracking()
            .SingleAsync(version => version.Id == resumeVersionId, Ct);
        Assert.NotNull(jobVersion.UsedAt);
        Assert.NotNull(resumeVersion.UsedAt);
    }

    [Fact]
    public async Task Create_detail_and_history_expose_document_version_provenance_and_resume_expiry()
    {
        var jobVersionId = await SeedJobAsync("Staff Engineer", "Analysed Staff Engineer");
        var resumeVersionId = await SeedResumeAsync();
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await SendAsync(
            client,
            token,
            Body(jobDescriptionVersionId: jobVersionId, resumeVersionId: resumeVersionId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await ApiClient.ReadJson(response)).GetProperty("interview");
        var id = created.GetProperty("id").GetGuid();

        Assert.Equal(jobVersionId, created.GetProperty("jobDescriptionVersionId").GetGuid());
        Assert.Equal("Staff Engineer", created.GetProperty("jobDescriptionName").GetString());
        Assert.Equal(1, created.GetProperty("jobDescriptionVersionNumber").GetInt32());
        Assert.NotEqual(Guid.Empty, created.GetProperty("jobDescriptionId").GetGuid());
        Assert.Equal(resumeVersionId, created.GetProperty("resumeVersionId").GetGuid());
        Assert.Equal("Resume", created.GetProperty("resumeName").GetString());
        Assert.Equal(1, created.GetProperty("resumeVersionNumber").GetInt32());
        Assert.NotEqual(Guid.Empty, created.GetProperty("resumeId").GetGuid());

        var detail = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}", Ct));
        Assert.Equal("Staff Engineer", detail.GetProperty("jobDescriptionName").GetString());
        Assert.Equal(1, detail.GetProperty("jobDescriptionVersionNumber").GetInt32());
        Assert.Equal("Resume", detail.GetProperty("resumeName").GetString());

        var list = await ApiClient.ReadJson(await client.GetAsync("/api/v1/interviews", Ct));
        var row = list.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id);
        Assert.Equal(jobVersionId, row.GetProperty("jobDescriptionVersionId").GetGuid());
        Assert.Equal("Staff Engineer", row.GetProperty("jobDescriptionName").GetString());
        Assert.Equal(1, row.GetProperty("jobDescriptionVersionNumber").GetInt32());
        Assert.Equal(resumeVersionId, row.GetProperty("resumeVersionId").GetGuid());
        Assert.Equal("Resume", row.GetProperty("resumeName").GetString());
        Assert.Equal(1, row.GetProperty("resumeVersionNumber").GetInt32());
        Assert.True(row.GetProperty("resumeExpiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Create_trims_the_role_title_and_rejects_over_200_characters()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var trimmed = await SendAsync(client, token, Body(targetRoleTitle: "  Staff Engineer  "));
        Assert.Equal(HttpStatusCode.Created, trimmed.StatusCode);
        Assert.Equal(
            "Staff Engineer",
            (await ApiClient.ReadJson(trimmed))
                .GetProperty("interview")
                .GetProperty("targetRoleTitle")
                .GetString());

        var tooLong = await SendAsync(client, token, Body(targetRoleTitle: new string('t', 201)));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains(
            "Use at most 200 characters.",
            Messages(await ApiClient.ReadJson(tooLong), "targetRoleTitle"));
    }

    [Fact]
    public async Task Create_defaults_the_role_title_to_the_job_title_then_the_analysis_title()
    {
        var jobVersionId = await SeedJobAsync("Staff Engineer", "Analysed Title");
        using (var host = Factory.WithConfig())
        {
            var (client, token) = await ApiClient.SignedInAsync(host);
            var response = await SendAsync(client, token, Body(jobDescriptionVersionId: jobVersionId));
            var interview = (await ApiClient.ReadJson(response)).GetProperty("interview");
            Assert.Equal("Staff Engineer", interview.GetProperty("targetRoleTitle").GetString());
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/interviews/{interview.GetProperty("id").GetGuid()}/abandon",
                token,
                null);
        }

        var untitledVersionId = await SeedJobAsync(null, "Analysed Title");
        using (var host = Factory.WithConfig())
        {
            var (client, token) = await ApiClient.SignedInAsync(host);
            var response = await SendAsync(client, token, Body(jobDescriptionVersionId: untitledVersionId));
            Assert.Equal(
                "Analysed Title",
                (await ApiClient.ReadJson(response))
                    .GetProperty("interview")
                    .GetProperty("targetRoleTitle")
                    .GetString());
        }
    }

    private async Task<Guid> SeedJobAsync(string? title, string? analysisTitle)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Title = title,
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var version = new JobDescriptionVersion
        {
            Id = Guid.NewGuid(),
            JobDescriptionId = job.Id,
            VersionNumber = 1,
            RawText = "Senior .NET role",
            AnalysisStatus = analysisTitle is null ? AnalysisStatuses.Pending : AnalysisStatuses.Completed,
            Analysis = analysisTitle is null
                ? null
                : JsonSerializer.Serialize(
                    new JobDescriptionAnalysis(analysisTitle, null, string.Empty, "senior", [], [], []),
                    JsonOptions),
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.JobDescriptions.Add(job);
        db.JobDescriptionVersions.Add(version);
        await db.SaveChangesAsync(Ct);
        return version.Id;
    }

    private async Task<Guid> SeedResumeAsync()
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var resume = new Resume
        {
            Id = Guid.NewGuid(),
            DisplayName = "Resume",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var version = new ResumeVersion
        {
            Id = Guid.NewGuid(),
            ResumeId = resume.Id,
            VersionNumber = 1,
            R2ObjectKey = $"resumes/{Guid.NewGuid():N}",
            OriginalFileName = "resume.pdf",
            ContentType = "application/pdf",
            FileSizeBytes = 100,
            FileHash = new string('a', 64),
            ExtractionStatus = "completed",
            AnalysisStatus = AnalysisStatuses.Pending,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Resumes.Add(resume);
        db.ResumeVersions.Add(version);
        await db.SaveChangesAsync(Ct);
        return version.Id;
    }

    private static object Body(
        string? careerProfileKey = ProfileKey,
        string? targetLevel = "mid",
        string? mode = "interview",
        string? channel = "text",
        int? durationLimitMinutes = null,
        Guid? jobDescriptionVersionId = null,
        Guid? resumeVersionId = null,
        string? targetRoleTitle = null,
        string? targetCompetencyKey = null) =>
        new
        {
            careerProfileKey,
            targetLevel,
            jobDescriptionVersionId,
            resumeVersionId,
            targetRoleTitle,
            mode,
            channel,
            durationLimitMinutes,
            targetCompetencyKey,
        };

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, object body) =>
        ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, body);

    private static IEnumerable<string> Messages(JsonElement body, string key) =>
        body.GetProperty("errors").GetProperty(key).EnumerateArray().Select(message => message.GetString()!);
}
