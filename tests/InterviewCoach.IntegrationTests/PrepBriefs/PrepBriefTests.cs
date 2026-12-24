using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.PrepBriefs;

[Collection("api-progress")]
public sealed class PrepBriefTests(ApiFactory factory) : IAsyncLifetime
{
    private const string ProfileKey = "dotnet-backend-engineer";
    private const string JdAnalysisJson =
        """{"title":"Backend Engineer","company":"Acme","summary":"Build APIs.","seniority":"senior","requiredSkills":[{"name":"C#","skillKey":"csharp"}],"niceToHaveSkills":[],"responsibilities":["Design APIs"]}""";
    private const string ResumeAnalysisJson =
        """{"summary":"Backend engineer.","senioritySignal":"senior","yearsOfExperience":6,"skills":[{"name":"C#","skillKey":"csharp"}],"roles":[]}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM study_workspaces;
            DELETE FROM prep_briefs;
            DELETE FROM coding_attempts;
            DELETE FROM practice_drills;
            DELETE FROM skill_assessments;
            DELETE FROM learning_recommendation_sources;
            DELETE FROM learning_recommendations;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM job_description_versions;
            DELETE FROM job_descriptions;
            DELETE FROM resume_versions;
            DELETE FROM resumes;
            DELETE FROM document_analysis_cache;
            DELETE FROM deletion_tombstones;
            DELETE FROM ai_usage_ledger;
            DELETE FROM audit_events;
            UPDATE app_settings SET theme_preference = 'system', monthly_budget_php = 1000,
                default_duration_minutes = 30, ai_consent_at = now(), ai_consent_version = '2026-12-23-report-explainer',
                ai_consent_withdrawn_at = NULL, voice_consent_at = NULL,
                voice_consent_version = NULL, voice_consent_withdrawn_at = NULL;
            UPDATE developer_profile SET display_name = NULL, "current_role" = NULL, years_experience = NULL,
                default_target_level = NULL;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Generate_prompt_includes_profile_framework_block()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var call = Assert.Single(ai.Calls);
        var content = call.UserContent.ReplaceLineEndings("\n");
        Assert.Contains("Career Profile framework:\n----- BEGIN UNTRUSTED DATA -----\n", content);
        var frameworkStart = content.IndexOf("Career Profile framework:", StringComparison.Ordinal);
        var endMarker = content.IndexOf("----- END UNTRUSTED DATA -----", frameworkStart, StringComparison.Ordinal);
        var framework = content[frameworkStart..endMarker];
        Assert.True(framework.Length > 6000);
        Assert.Contains("weight ", framework);
        Assert.Contains("  junior: ", framework);
        Assert.Contains(" | mid: ", framework);
        Assert.Contains(" | senior: ", framework);
        Assert.Contains(" | architect: ", framework);
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.AsNoTracking()
                .SingleAsync(row => row.ProfileKey == ProfileKey, Ct);
            var version = await db.CareerProfileVersions.AsNoTracking()
                .SingleAsync(row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber, Ct);
            var competencies = await db.ProfileCompetencies.AsNoTracking()
                .Include(row => row.Competency)
                .Where(row => row.CareerProfileVersionId == version.Id)
                .OrderBy(row => row.SortOrder)
                .ToListAsync(Ct);
            Assert.Equal(19, competencies.Count);
            foreach (var competency in competencies)
            {
                Assert.Contains(competency.Competency.CompetencyKey, framework);
            }

            var first = competencies[0];
            var description = first.Competency.Description.Trim();
            var expectation = ProfileCompetencyGuidance.ExpectationFor(
                ProfileCompetencyGuidance.ParseLevelExpectations(first.LevelExpectations),
                "junior");
            Assert.Contains(description, framework);
            Assert.Contains($"junior: {expectation}", framework);
        }
    }

    [Fact]
    public async Task Generate_tolerates_malformed_framework_level_expectations()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        Guid versionId;
        string competencyKey;
        string originalExpectations;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.AsNoTracking()
                .Include(row => row.Versions)
                .SingleAsync(row => row.ProfileKey == ProfileKey, Ct);
            versionId = profile.Versions.Single(row => row.VersionNumber == profile.CurrentVersionNumber).Id;
            var competency = await db.ProfileCompetencies.AsNoTracking()
                .Include(row => row.Competency)
                .Where(row => row.CareerProfileVersionId == versionId)
                .OrderBy(row => row.SortOrder)
                .FirstAsync(Ct);
            competencyKey = competency.Competency.CompetencyKey;
            originalExpectations = competency.LevelExpectations;
        }

        try
        {
            await using (var db = factory.CreateDbContext())
            {
                await db.ProfileCompetencies
                    .Where(row => row.CareerProfileVersionId == versionId
                        && row.Competency.CompetencyKey == competencyKey)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        row => row.LevelExpectations,
                        "[]"), Ct);
            }

            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
                token,
                new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var call = Assert.Single(ai.Calls);
            var content = call.UserContent.ReplaceLineEndings("\n");
            var lineStart = content.IndexOf($"- {competencyKey} ", StringComparison.Ordinal);
            Assert.True(lineStart >= 0);
            var expectationLine = content[lineStart..].Split('\n')[1];
            Assert.Equal("  junior:  | mid:  | senior:  | architect: ", expectationLine);
            var body = await ApiClient.ReadJson(response);
            var id = body.GetProperty("id").GetGuid();
            await using var check = factory.CreateDbContext();
            var row = await check.PrepBriefs.AsNoTracking().SingleAsync(item => item.Id == id, Ct);
            Assert.Equal("prep-brief-6", row.PromptVersion);
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            await db.ProfileCompetencies
                .Where(row => row.CareerProfileVersionId == versionId
                    && row.Competency.CompetencyKey == competencyKey)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    row => row.LevelExpectations,
                    originalExpectations), Ct);
        }
    }

    [Fact]
    public async Task Generate_persists_normalized_brief_and_returns_view()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/prep-briefs/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal(seeded.JobId, body.GetProperty("jobDescriptionId").GetGuid());
        Assert.Equal(seeded.JobVersionId, body.GetProperty("jobDescriptionVersionId").GetGuid());
        Assert.Equal("Backend Engineer", body.GetProperty("jobDescriptionTitle").GetString());
        Assert.Equal(1, body.GetProperty("jobDescriptionVersionNumber").GetInt32());
        Assert.Equal(seeded.ResumeId, body.GetProperty("resumeId").GetGuid());
        Assert.Equal(seeded.ResumeVersionId, body.GetProperty("resumeVersionId").GetGuid());
        Assert.Equal("Backend CV", body.GetProperty("resumeName").GetString());
        Assert.Equal(1, body.GetProperty("resumeVersionNumber").GetInt32());
        Assert.Equal(ProfileKey, body.GetProperty("careerProfileKey").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("careerProfileDisplayName").GetString()));
        AssertFallbackRecommendation(body, "chunk-by-size");
        var content = body.GetProperty("content");
        Assert.Equal("Strong backend fit.", content.GetProperty("summary").GetString());
        var requirement = content.GetProperty("requirements")[0];
        Assert.Equal("C# and .NET", requirement.GetProperty("requirement").GetString());
        Assert.Equal("required", requirement.GetProperty("importance").GetString());
        Assert.Equal("strong", requirement.GetProperty("status").GetString());
        Assert.Equal("Six years of C#.", requirement.GetProperty("resumeEvidence").GetString());
        Assert.Equal("No interview evidence yet.", requirement.GetProperty("interviewEvidence").GetString());
        Assert.Equal("Keep the C# example ready.", requirement.GetProperty("action").GetString());
        Assert.Equal("Distributed systems", content.GetProperty("gaps")[0].GetProperty("title").GetString());
        Assert.Equal("high", content.GetProperty("gaps")[0].GetProperty("priority").GetString());
        Assert.Equal("How do you handle retries?", content.GetProperty("likelyQuestions")[0].GetProperty("question").GetString());
        Assert.Equal("technical", content.GetProperty("likelyQuestions")[0].GetProperty("kind").GetString());
        Assert.Equal("Reliability", content.GetProperty("likelyQuestions")[0].GetProperty("focus").GetString());
        Assert.Equal("Practise retry and idempotency.", content.GetProperty("studyActions")[0].GetString());

        var call = Assert.Single(ai.Calls);
        Assert.Equal(TaskAliases.TextReasoning, call.TaskAlias);
        Assert.Null(call.InterviewId);
        Assert.StartsWith($"prep-brief:{seeded.JobVersionId}:gen:", call.OperationId);
        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(call.UserContent))).ToLowerInvariant();
        await using (var db = factory.CreateDbContext())
        {
            var row = await db.PrepBriefs.AsNoTracking().SingleAsync(item => item.Id == id, Ct);
            Assert.Matches("^[0-9a-f]{64}$", row.InputHash);
            Assert.Equal(expectedHash, row.InputHash);
            Assert.Equal("prep-brief-6", row.PromptVersion);
            Assert.Equal("test-reasoning", row.ModelId);
            using var stored = JsonDocument.Parse(row.Content);
            Assert.Equal("Strong backend fit.", stored.RootElement.GetProperty("summary").GetString());
            Assert.Equal(0, await db.Interviews.CountAsync(Ct));
            Assert.Equal(0, await db.SkillAssessments.CountAsync(Ct));
        }

        var byId = await client.GetAsync($"/api/v1/prep-briefs/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, byId.StatusCode);
        var byIdBody = await ApiClient.ReadJson(byId);
        Assert.Equal(id, byIdBody.GetProperty("id").GetGuid());
        AssertFallbackRecommendation(byIdBody, "chunk-by-size");
        var latest = await client.GetAsync(
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        var latestBody = await ApiClient.ReadJson(latest);
        Assert.Equal(id, latestBody.GetProperty("id").GetGuid());
        AssertFallbackRecommendation(latestBody, "chunk-by-size");
        var progress = await client.GetAsync(
            $"/api/v1/progress/overview?careerProfileKey={ProfileKey}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, progress.StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(progress)).GetProperty("completedReportCount").GetInt32());
    }

    [Fact]
    public async Task Recommended_coding_challenge_follows_profile_and_is_null_without_track()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        foreach (var (profileKey, expectedKey) in new[]
        {
            ("dotnet-backend-engineer", "chunk-by-size"),
            ("ai-engineer", "cosine-similarity"),
        })
        {
            var body = new { careerProfileKey = profileKey, resumeVersionId = seeded.ResumeVersionId };
            var created = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
                token,
                body);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var createdBody = await ApiClient.ReadJson(created);
            var id = createdBody.GetProperty("id").GetGuid();
            AssertFallbackRecommendation(createdBody, expectedKey);
            var byId = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/prep-briefs/{id}", Ct));
            AssertFallbackRecommendation(byId, expectedKey);
            var nested = await ApiClient.ReadJson(await client.GetAsync(
                $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={profileKey}&resumeVersionId={seeded.ResumeVersionId}",
                Ct));
            AssertFallbackRecommendation(nested, expectedKey);
        }

        var tempProfileId = Guid.NewGuid();
        var tempBriefId = Guid.NewGuid();
        try
        {
            await using (var db = factory.CreateDbContext())
            {
                var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
                db.CareerProfiles.Add(new CareerProfile
                {
                    Id = tempProfileId,
                    ProfileKey = $"temp-{tempProfileId:N}",
                    DisplayName = "Temp Track",
                    Description = string.Empty,
                    LifecycleStatus = "active",
                    CurrentVersionNumber = null,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
                await db.SaveChangesAsync(Ct);
                db.PrepBriefs.Add(new PrepBrief
                {
                    Id = tempBriefId,
                    JobDescriptionVersionId = seeded.JobVersionId,
                    ResumeVersionId = null,
                    CareerProfileId = tempProfileId,
                    InputHash = new string('d', 64),
                    PromptVersion = "prep-brief-4",
                    ModelId = "test-reasoning",
                    Content = """{"summary":"Temp.","requirements":[],"gaps":[],"likelyQuestions":[],"studyActions":[]}""",
                    CreatedAt = now,
                    UpdatedAt = now,
                });
                await db.SaveChangesAsync(Ct);
            }

            var response = await client.GetAsync($"/api/v1/prep-briefs/{tempBriefId}", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal(JsonValueKind.Null, body.GetProperty("recommendedCodingChallengeKey").ValueKind);
            Assert.Equal(0, body.GetProperty("recommendedCodingChallenges").GetArrayLength());
            Assert.Equal(JsonValueKind.Array, body.GetProperty("studyLinks").ValueKind);
            Assert.Equal(0, body.GetProperty("studyLinks").GetArrayLength());
        }
        finally
        {
            await using var cleanup = factory.CreateDbContext();
            await cleanup.PrepBriefs.Where(row => row.Id == tempBriefId).ExecuteDeleteAsync(Ct);
            await cleanup.CareerProfiles.Where(row => row.Id == tempProfileId).ExecuteDeleteAsync(Ct);
        }
    }

    [Fact]
    public async Task Gap_driven_recommendations_enrich_latest_attempts_and_keep_reads_side_effect_free()
    {
        var ai = Ai();
        ai.Respond = _ => BriefModel() with
        {
            Gaps =
            [
                new PrepGapModel("Retry resilience", "high", "Backoff is unclear.", "Practice retries."),
                new PrepGapModel("Pagination windows", "high", "Boundaries are untested.", "Handle page size."),
                new PrepGapModel("Deduplication", "medium", "Ids repeat.", "Use idempotency and unique values."),
                new PrepGapModel("Batching gap", "low", "Batch chunking missing.", "Chunk batches."),
            ],
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var baseTime = new DateTimeOffset(2026, 12, 12, 0, 0, 0, TimeSpan.Zero);
        var lowId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var highId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var paginateId = Guid.Parse("00000000-0000-0000-0000-000000000003");
        var decoyId = Guid.Parse("00000000-0000-0000-0000-000000000004");
        await using (var db = factory.CreateDbContext())
        {
            db.CodingAttempts.AddRange(
                Attempt(lowId, "retry-delays", "csharp", ProfileKey, "SECRET-LOW", "failed", 0, 4, baseTime),
                Attempt(highId, "retry-delays", "csharp", ProfileKey, "SECRET-HIGH", "passed", 4, 4, baseTime),
                Attempt(paginateId, "paginate-window", "csharp", ProfileKey, "SECRET-PAGINATE", "failed", 2, 4, baseTime.AddMinutes(1)),
                Attempt(decoyId, "retry-delays", "python", "ai-engineer", "SECRET-DECOY", "passed", 4, 4, baseTime.AddDays(1)));
            await db.SaveChangesAsync(Ct);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("SECRET-", raw);
        var body = await ApiClient.ReadJson(response);
        var briefId = body.GetProperty("id").GetGuid();
        Assert.Equal("retry-delays", body.GetProperty("recommendedCodingChallengeKey").GetString());
        var recommendations = body.GetProperty("recommendedCodingChallenges");
        Assert.Equal(3, recommendations.GetArrayLength());
        var retry = recommendations[0];
        Assert.Equal("retry-delays", retry.GetProperty("challengeKey").GetString());
        Assert.Equal("Retry delay schedule", retry.GetProperty("challengeTitle").GetString());
        Assert.Equal("csharp", retry.GetProperty("language").GetString());
        Assert.Equal("medium", retry.GetProperty("difficulty").GetString());
        Assert.Equal("Retry resilience", retry.GetProperty("gapTitle").GetString());
        Assert.Equal("Practice retry and backoff schedules.", retry.GetProperty("reason").GetString());
        AssertAttemptSummary(retry.GetProperty("latestAttempt"), highId, "passed", 4, 4, baseTime);
        var paginate = recommendations[1];
        Assert.Equal("paginate-window", paginate.GetProperty("challengeKey").GetString());
        Assert.Equal("Paginate a result window", paginate.GetProperty("challengeTitle").GetString());
        Assert.Equal("Pagination windows", paginate.GetProperty("gapTitle").GetString());
        Assert.Equal("Practice pagination windows and boundary handling.", paginate.GetProperty("reason").GetString());
        AssertAttemptSummary(paginate.GetProperty("latestAttempt"), paginateId, "failed", 2, 4, baseTime.AddMinutes(1));
        var distinct = recommendations[2];
        Assert.Equal("distinct-in-order", distinct.GetProperty("challengeKey").GetString());
        Assert.Equal("Deduplication", distinct.GetProperty("gapTitle").GetString());
        Assert.Equal("Practice deduplication and ordering.", distinct.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, distinct.GetProperty("latestAttempt").ValueKind);

        var call = Assert.Single(ai.Calls);
        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(call.UserContent))).ToLowerInvariant();
        (int PrepBriefs, int CodingAttempts, int Ledger, int Interviews, int Skills) beforeGets;
        await using (var db = factory.CreateDbContext())
        {
            var row = await db.PrepBriefs.AsNoTracking().SingleAsync(item => item.Id == briefId, Ct);
            Assert.Equal("prep-brief-6", row.PromptVersion);
            Assert.Equal(expectedHash, row.InputHash);
            beforeGets = (
                await db.PrepBriefs.CountAsync(Ct),
                await db.CodingAttempts.CountAsync(Ct),
                await db.AiUsageLedger.CountAsync(Ct),
                await db.Interviews.CountAsync(Ct),
                await db.SkillAssessments.CountAsync(Ct));
            Assert.Equal(1, beforeGets.Ledger);
            Assert.Equal(4, beforeGets.CodingAttempts);
        }

        var byIdResponse = await client.GetAsync($"/api/v1/prep-briefs/{briefId}", Ct);
        Assert.Equal(HttpStatusCode.OK, byIdResponse.StatusCode);
        var byIdRaw = await byIdResponse.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("SECRET-", byIdRaw);
        var byId = await ApiClient.ReadJson(byIdResponse);
        Assert.Equal("retry-delays", byId.GetProperty("recommendedCodingChallengeKey").GetString());
        Assert.Equal(3, byId.GetProperty("recommendedCodingChallenges").GetArrayLength());
        AssertAttemptSummary(
            byId.GetProperty("recommendedCodingChallenges")[0].GetProperty("latestAttempt"),
            highId,
            "passed",
            4,
            4,
            baseTime);
        var nested = await client.GetAsync(
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, nested.StatusCode);
        var nestedBody = await ApiClient.ReadJson(nested);
        Assert.Equal(briefId, nestedBody.GetProperty("id").GetGuid());
        Assert.Equal("retry-delays", nestedBody.GetProperty("recommendedCodingChallengeKey").GetString());
        Assert.Equal(3, nestedBody.GetProperty("recommendedCodingChallenges").GetArrayLength());

        await using (var db = factory.CreateDbContext())
        {
            var afterGets = (
                await db.PrepBriefs.CountAsync(Ct),
                await db.CodingAttempts.CountAsync(Ct),
                await db.AiUsageLedger.CountAsync(Ct),
                await db.Interviews.CountAsync(Ct),
                await db.SkillAssessments.CountAsync(Ct));
            Assert.Equal(beforeGets, afterGets);
        }
        Assert.Equal(1, ai.CallCount);
    }

    [Fact]
    public async Task Requirement_matches_fill_plan_with_null_gap_title_and_ai_attempt_summary()
    {
        var ai = Ai();
        ai.Respond = _ => BriefModel() with
        {
            Requirements =
            [
                new PrepRequirementModel("Embedding similarity", "required", "gap", "No vector evidence.", "No interview evidence.", "Practice vector search."),
                new PrepRequirementModel("Evaluation metrics", "required", "gap", "No eval evidence.", "No interview evidence.", "Compare F1 scores."),
            ],
            Gaps = [new PrepGapModel("Communication", "medium", "Needs examples.", "Practice stories.")],
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var createdAt = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
        var cosineId = Guid.Parse("00000000-0000-0000-0000-000000000011");
        var decoyId = Guid.Parse("00000000-0000-0000-0000-000000000012");
        await using (var db = factory.CreateDbContext())
        {
            db.CodingAttempts.AddRange(
                Attempt(cosineId, "cosine-similarity", "python", "ai-engineer", "AI-SECRET", "failed", 1, 4, createdAt),
                Attempt(decoyId, "cosine-similarity", "csharp", ProfileKey, "DOTNET-SECRET", "passed", 4, 4, createdAt.AddDays(1)));
            await db.SaveChangesAsync(Ct);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = "ai-engineer", resumeVersionId = seeded.ResumeVersionId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("SECRET", raw);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("cosine-similarity", body.GetProperty("recommendedCodingChallengeKey").GetString());
        var recommendations = body.GetProperty("recommendedCodingChallenges");
        Assert.Equal(2, recommendations.GetArrayLength());
        var cosine = recommendations[0];
        Assert.Equal("cosine-similarity", cosine.GetProperty("challengeKey").GetString());
        Assert.Equal(JsonValueKind.Null, cosine.GetProperty("gapTitle").ValueKind);
        Assert.Equal("Practice embedding similarity and vector ranking.", cosine.GetProperty("reason").GetString());
        AssertAttemptSummary(cosine.GetProperty("latestAttempt"), cosineId, "failed", 1, 4, createdAt);
        var tokenF1 = recommendations[1];
        Assert.Equal("token-f1", tokenF1.GetProperty("challengeKey").GetString());
        Assert.Equal(JsonValueKind.Null, tokenF1.GetProperty("gapTitle").ValueKind);
        Assert.Equal("Practice evaluation metrics and token overlap.", tokenF1.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, tokenF1.GetProperty("latestAttempt").ValueKind);
    }

    [Theory]
    [InlineData("compile_error", 0, 4)]
    [InlineData("runtime_error", 0, 4)]
    [InlineData("timeout", 0, 4)]
    public async Task Latest_attempt_statuses_round_trip(string status, int passedTests, int totalTests)
    {
        var ai = Ai();
        ai.Respond = _ => BriefModel() with
        {
            Gaps = [new PrepGapModel("Retry resilience", "high", "Need backoff.", "Practice retries.")],
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var attemptId = Guid.Parse("00000000-0000-0000-0000-000000000021");
        var createdAt = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContext())
        {
            db.CodingAttempts.Add(
                Attempt(attemptId, "retry-delays", "csharp", ProfileKey, "STATUS-SECRET", status, passedTests, totalTests, createdAt));
            await db.SaveChangesAsync(Ct);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("STATUS-SECRET", raw);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("retry-delays", body.GetProperty("recommendedCodingChallengeKey").GetString());
        var recommendation = Assert.Single(body.GetProperty("recommendedCodingChallenges").EnumerateArray());
        Assert.Equal("Retry resilience", recommendation.GetProperty("gapTitle").GetString());
        AssertAttemptSummary(recommendation.GetProperty("latestAttempt"), attemptId, status, passedTests, totalTests, createdAt);
    }

    [Fact]
    public async Task Generate_includes_evaluated_practice_drills_and_invalidates_nested_get()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var postPath = $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs";
        var body = new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId };
        var nestedPath =
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}";
        var firstResponse = await ApiClient.SendAsync(client, HttpMethod.Post, postPath, token, body);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var oldId = (await ApiClient.ReadJson(firstResponse)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/prep-briefs/{oldId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(nestedPath, Ct)).StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == ProfileKey, Ct);
            var version = await db.CareerProfileVersions.SingleAsync(
                row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber,
                Ct);
            var baseTime = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
            var q1Dimensions = new object[]
            {
                Dimension("technical_accuracy", "Technical Accuracy", 8, true),
                Dimension("depth", "Depth", 7, true),
                Dimension("communication", "Communication", 9, true),
                Dimension("confidence", "Confidence", 6, true),
                Dimension("practical_application", "Practical Application", 8, true),
                Dimension("problem_solving", "Problem Solving", 7, true),
                Dimension("unassessed", "Unassessed", 9, false),
                Dimension("null_score", "Null Score", null, true),
                Dimension("blank_name", "  ", 8, true),
            };
            var q1Evaluation = JsonSerializer.Serialize(new
            {
                dimensions = q1Dimensions,
                strengths = Array.Empty<string>(),
                weaknesses = new[]
                {
                    "  ",
                    "Start with the result.",
                    "  Start with the result.  ",
                    "Explain the trade-off.",
                    "Show the impact.",
                },
                improvedAnswer = "Better.",
            });
            var rows = new[]
            {
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000001"), Question: "Q1", Type: "behavioral", At: baseTime.AddMinutes(5), Eval: q1Evaluation),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000002"), Question: "Q2", Type: "technical", At: baseTime.AddMinutes(4), Eval: """{"dimensions":"x","weaknesses":7}"""),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000003"), Question: "Q3", Type: "technical", At: baseTime.AddMinutes(3), Eval: "null"),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000004"), Question: "Q4", Type: "technical", At: baseTime.AddMinutes(2), Eval: """{"weaknesses":null,"dimensions":null}"""),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000005"), Question: "Q5", Type: "technical", At: baseTime.AddMinutes(2), Eval: """{"dimensions":[{"assessed":true,"score":8}]}"""),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000006"), Question: "Q6", Type: "technical", At: baseTime.AddMinutes(1), Eval: """{"weaknesses":[],"dimensions":[]}"""),
            };
            for (var index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                db.PracticeDrills.Add(new PracticeDrill
                {
                    Id = row.Id,
                    SourceInterviewId = null,
                    SourceTurnId = null,
                    SourcePrepBriefId = oldId,
                    SourceQuestionIndex = index,
                    CareerProfileId = profile.Id,
                    CareerProfileVersionId = version.Id,
                    Question = row.Question,
                    CompetencyKey = "prep-brief",
                    QuestionType = row.Type,
                    TargetLevel = "ai_assessed",
                    JudgedLevel = "mid",
                    Status = PracticeDrillStatuses.Evaluated,
                    Evaluation = row.Eval,
                    ModelId = "test-reasoning",
                    PromptVersion = "answer-eval-4",
                    EvaluatedAt = row.At,
                    CreatedAt = row.At,
                    UpdatedAt = row.At,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        var nestedAfterDrill = await client.GetAsync(nestedPath, Ct);
        await AssertProblem(
            nestedAfterDrill,
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");

        var secondResponse = await ApiClient.SendAsync(client, HttpMethod.Post, postPath, token, body);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var newId = (await ApiClient.ReadJson(secondResponse)).GetProperty("id").GetGuid();
        Assert.NotEqual(oldId, newId);
        using (var check = factory.CreateDbContext())
        {
            var row = await check.PrepBriefs.AsNoTracking().SingleAsync(item => item.Id == newId, Ct);
            Assert.Equal("prep-brief-6", row.PromptVersion);
            Assert.Equal(0, await check.Interviews.CountAsync(Ct));
        }

        var content = ai.Calls[^1].UserContent.ReplaceLineEndings("\n");
        var start = content.IndexOf("Practice drills:", StringComparison.Ordinal);
        var end = content.IndexOf("Career Profile:", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var drills = content[start..end];
        Assert.Contains("- Q1 (behavioral)\n  Weaknesses: Start with the result.; Explain the trade-off.; Show the impact.\n  Scores: Technical Accuracy: 8.0; Depth: 7.0; Communication: 9.0; Confidence: 6.0; Practical Application: 8.0\n", drills);
        Assert.Contains("- Q2 (technical)\n  Weaknesses: None.\n  Scores: None.\n", drills);
        Assert.Contains("- Q3 (technical)\n  Weaknesses: None.\n  Scores: None.\n", drills);
        Assert.Contains("- Q5 (technical)\n  Weaknesses: None.\n  Scores: None.\n", drills);
        Assert.Contains("- Q4 (technical)\n  Weaknesses: None.\n  Scores: None.\n", drills);
        Assert.DoesNotContain("Q6", drills);
        Assert.DoesNotContain("Problem Solving", drills);
        Assert.DoesNotContain("Unassessed", drills);
        Assert.DoesNotContain("Null Score", drills);
        Assert.DoesNotContain("Better.", drills);
        Assert.True(
            drills.IndexOf("- Q1 ", StringComparison.Ordinal) < drills.IndexOf("- Q2 ", StringComparison.Ordinal)
            && drills.IndexOf("- Q2 ", StringComparison.Ordinal) < drills.IndexOf("- Q3 ", StringComparison.Ordinal)
            && drills.IndexOf("- Q3 ", StringComparison.Ordinal) < drills.IndexOf("- Q5 ", StringComparison.Ordinal)
            && drills.IndexOf("- Q5 ", StringComparison.Ordinal) < drills.IndexOf("- Q4 ", StringComparison.Ordinal));

        var oldRead = await client.GetAsync($"/api/v1/prep-briefs/{oldId}", Ct);
        Assert.Equal(HttpStatusCode.OK, oldRead.StatusCode);
        Assert.Equal(oldId, (await ApiClient.ReadJson(oldRead)).GetProperty("id").GetGuid());
    }

    private static object Dimension(string key, string displayName, int? score, bool assessed) =>
        new { key, displayName, score, assessed, evidence = "e" };

    [Fact]
    public async Task Generate_includes_newest_three_coding_attempts_and_hash_invalidates()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
            var baseTime = new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);
            var rows = new[]
            {
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000001"), Key: "top-k-tokens", Profile: "dotnet-backend-engineer", At: baseTime.AddMinutes(4)),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000002"), Key: "merge-intervals", Profile: "dotnet-backend-engineer", At: baseTime.AddMinutes(3)),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000003"), Key: "distinct-in-order", Profile: "dotnet-backend-engineer", At: baseTime.AddMinutes(2)),
                (Id: Guid.Parse("00000000-0000-0000-0000-000000000004"), Key: "chunk-by-size", Profile: "dotnet-backend-engineer", At: baseTime.AddMinutes(1)),
            };
            foreach (var row in rows)
            {
                var isDistinct = row.Key == "distinct-in-order";
                var isMerge = row.Key == "merge-intervals";
                db.CodingAttempts.Add(new CodingAttempt
                {
                    Id = row.Id,
                    ChallengeKey = row.Key,
                    Language = row.Profile == "ai-engineer" ? "python" : "csharp",
                    CareerProfileKey = row.Profile,
                    Code = isDistinct ? "RAW-CODE-SECRET" : "code",
                    Status = isDistinct ? "failed" : (isMerge ? "failed" : "passed"),
                    PassedTests = isDistinct ? 1 : (isMerge ? 0 : 4),
                    TotalTests = 4,
                    Result = isDistinct
                        ? """{"status":"failed","passedTests":1,"totalTests":4,"tests":[{"name":"empty input","passed":false,"message":"bad"},{"name":"removes duplicates","passed":false,"message":"bad"}],"compileError":null,"runtimeError":null,"timedOut":false}"""
                        : """{"status":"passed","passedTests":4,"totalTests":4,"tests":[],"compileError":null,"runtimeError":null,"timedOut":false}""",
                    Feedback = isMerge
                        ? """{"summary":"Coach says add edge tests.","rootCause":"HIDDEN-ROOT","suggestions":["HIDDEN-SUGGESTION"],"nextSteps":["HIDDEN-NEXT"]}"""
                        : null,
                    FeedbackPromptVersion = isMerge ? "coding-review-1" : null,
                    FeedbackModelId = isMerge ? "test-reasoning" : null,
                    FeedbackAt = isMerge ? baseTime.AddMinutes(5) : null,
                    CreatedAt = row.At,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        var postPath = $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs";
        var body = new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId };
        var nestedPath =
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}";
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, postPath, token, body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var content = ai.Calls[^1].UserContent.ReplaceLineEndings("\n");
        var start = content.IndexOf("Coding attempts:", StringComparison.Ordinal);
        var end = content.IndexOf("Career Profile:", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var coding = content[start..end];
        var firstIndex = coding.IndexOf("- Top K tokens (csharp): passed 4/4", StringComparison.Ordinal);
        var secondIndex = coding.IndexOf("- Merge intervals (csharp): failed 0/4", StringComparison.Ordinal);
        var thirdIndex = coding.IndexOf("- Distinct values in order (csharp): failed 1/4", StringComparison.Ordinal);
        Assert.True(firstIndex >= 0 && secondIndex > firstIndex && thirdIndex > secondIndex);
        Assert.Contains("  Detail: Coach says add edge tests.\n", coding);
        Assert.Contains("  Detail: empty input; removes duplicates\n", coding);
        Assert.DoesNotContain("Chunk values by size", coding);
        Assert.DoesNotContain("RAW-CODE-SECRET", content);
        Assert.DoesNotContain("HIDDEN-ROOT", content);
        Assert.DoesNotContain("HIDDEN-SUGGESTION", content);
        Assert.DoesNotContain("HIDDEN-NEXT", content);
        var createdId = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(nestedPath, Ct)).StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = "top-k-tokens",
                Language = "python",
                CareerProfileKey = ProfileKey,
                Code = "code",
                Status = "failed",
                PassedTests = 1,
                TotalTests = 4,
                Result = """{"status":"failed","passedTests":1,"totalTests":4,"tests":[],"compileError":null,"runtimeError":null,"timedOut":false}""",
                CreatedAt = new DateTimeOffset(2026, 12, 17, 1, 0, 0, TimeSpan.Zero),
            });
            await db.SaveChangesAsync(Ct);
        }

        await AssertProblem(
            await client.GetAsync(nestedPath, Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");
        var byId = await client.GetAsync($"/api/v1/prep-briefs/{createdId}", Ct);
        Assert.Equal(HttpStatusCode.OK, byId.StatusCode);
        Assert.Equal(createdId, (await ApiClient.ReadJson(byId)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Generate_creates_new_row_each_post_and_nested_get_returns_newest()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var first = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });
        var second = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var firstId = (await ApiClient.ReadJson(first)).GetProperty("id").GetGuid();
        var secondId = (await ApiClient.ReadJson(second)).GetProperty("id").GetGuid();
        Assert.NotEqual(firstId, secondId);
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(2, await db.PrepBriefs.CountAsync(Ct));
        }
        var nested = await client.GetAsync(
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}",
            Ct);
        Assert.Equal(secondId, (await ApiClient.ReadJson(nested)).GetProperty("id").GetGuid());

        var withoutResume = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, withoutResume.StatusCode);
        var withoutResumeBody = await ApiClient.ReadJson(withoutResume);
        Assert.Equal(JsonValueKind.Null, withoutResumeBody.GetProperty("resumeId").ValueKind);
        Assert.Equal(JsonValueKind.Null, withoutResumeBody.GetProperty("resumeVersionId").ValueKind);
        Assert.Equal(JsonValueKind.Null, withoutResumeBody.GetProperty("resumeName").ValueKind);
        Assert.Equal(JsonValueKind.Null, withoutResumeBody.GetProperty("resumeVersionNumber").ValueKind);
        var nestedWithoutResume = await client.GetAsync(
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}",
            Ct);
        Assert.Equal(
            withoutResumeBody.GetProperty("id").GetGuid(),
            (await ApiClient.ReadJson(nestedWithoutResume)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Generate_matches_nested_get_and_invalidates_on_input_changes()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }
        var body = new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId };
        var path = $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs";
        var nestedQuery = $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}";

        var first = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstId = (await ApiClient.ReadJson(first)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(nestedQuery, Ct)).StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE job_descriptions SET title = 'Staff Engineer' WHERE id = {seeded.JobId}", Ct);
        }
        await AssertProblem(
            await client.GetAsync(nestedQuery, Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE job_descriptions SET title = 'Backend Engineer' WHERE id = {seeded.JobId}", Ct);
        }
        var restored = await client.GetAsync(nestedQuery, Ct);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Equal(firstId, (await ApiClient.ReadJson(restored)).GetProperty("id").GetGuid());

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"""UPDATE job_description_versions SET analysis = jsonb_set(analysis::jsonb, ARRAY['summary'], '"Changed."'::jsonb) WHERE id = {seeded.JobVersionId}""",
                Ct);
        }
        await AssertProblem(
            await client.GetAsync(nestedQuery, Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");
        var regenerated = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        var newId = (await ApiClient.ReadJson(regenerated)).GetProperty("id").GetGuid();
        Assert.NotEqual(firstId, newId);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(nestedQuery, Ct)).StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE prep_briefs SET prompt_version = 'prep-brief-old' WHERE id = {newId}", Ct);
        }
        await AssertProblem(
            await client.GetAsync(nestedQuery, Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/prep-briefs/{newId}", Ct)).StatusCode);

        var secondRegenerate = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        var restoredId = (await ApiClient.ReadJson(secondRegenerate)).GetProperty("id").GetGuid();
        var restoredNested = await client.GetAsync(nestedQuery, Ct);
        Assert.Equal(HttpStatusCode.OK, restoredNested.StatusCode);
        Assert.Equal(restoredId, (await ApiClient.ReadJson(restoredNested)).GetProperty("id").GetGuid());
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE prep_briefs SET model_id = 'other-model' WHERE id = {restoredId}", Ct);
        }
        await AssertProblem(
            await client.GetAsync(nestedQuery, Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/prep-briefs/{restoredId}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Validation_and_error_order_and_no_ai_on_errors()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }
        var validBody = new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId };
        var createPath = $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs";
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, createPath, token, validBody);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var callCount = ai.CallCount;

        var blankKey = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{Guid.NewGuid()}/prep-briefs",
            token,
            new { careerProfileKey = " ", resumeVersionId = seeded.ResumeVersionId });
        await AssertValidationAsync(blankKey, "careerProfileKey", "Choose a career profile.");

        var unknownJob = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{Guid.NewGuid()}/prep-briefs",
            token,
            validBody);
        await AssertProblem(unknownJob, HttpStatusCode.NotFound, "JOB_DESCRIPTION_NOT_FOUND", "Job description not found.");

        var unknownProfile = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            createPath,
            token,
            new { careerProfileKey = "missing-profile", resumeVersionId = seeded.ResumeVersionId });
        await AssertProblem(unknownProfile, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE app_settings SET ai_consent_at = NULL", Ct);
        }
        var noConsent = await ApiClient.SendAsync(client, HttpMethod.Post, createPath, token, validBody);
        await AssertProblem(noConsent, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
        var readWithoutConsent = await client.GetAsync(
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, readWithoutConsent.StatusCode);
        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-23-report-explainer', ai_consent_withdrawn_at = NULL",
                Ct);
        }

        Seeded pendingJd;
        Seeded pendingResume;
        await using (var db = factory.CreateDbContext())
        {
            pendingJd = await SeedInputsAsync(db, withResume: false, jdReady: false);
            pendingResume = await SeedInputsAsync(db, resumeReady: false);
        }
        var notReadyJd = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{pendingJd.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = (Guid?)null });
        await AssertProblem(
            notReadyJd,
            HttpStatusCode.Conflict,
            "PREP_BRIEF_INPUT_NOT_READY",
            "Analyse the job description and resume before generating a prep brief.");

        var unknownResume = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            createPath,
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = Guid.NewGuid() });
        await AssertProblem(unknownResume, HttpStatusCode.NotFound, "DOCUMENT_VERSION_NOT_FOUND", "Document version not found.");

        var notReadyResume = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{pendingResume.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = pendingResume.ResumeVersionId });
        await AssertProblem(
            notReadyResume,
            HttpStatusCode.Conflict,
            "PREP_BRIEF_INPUT_NOT_READY",
            "Analyse the job description and resume before generating a prep brief.");
        var unknownJobRead = await client.GetAsync(
            $"/api/v1/job-descriptions/{Guid.NewGuid()}/prep-brief?careerProfileKey={ProfileKey}",
            Ct);
        await AssertProblem(unknownJobRead, HttpStatusCode.NotFound, "JOB_DESCRIPTION_NOT_FOUND", "Job description not found.");
        Assert.Equal(callCount, ai.CallCount);
        await using var check = factory.CreateDbContext();
        Assert.Equal(1, await check.PrepBriefs.CountAsync(Ct));
    }

    [Fact]
    public async Task Ai_failure_and_invalid_output_write_no_row_and_retry_works()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }
        var body = new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId };
        var path = $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs";
        var prefix = $"prep-brief:{seeded.JobVersionId}:gen:";

        ai.Fail = new AiProviderUnavailableException();
        var failed = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(0, await db.PrepBriefs.CountAsync(Ct));
            Assert.Equal(1, await db.AiUsageLedger.CountAsync(row => row.OperationId.StartsWith(prefix), Ct));
        }

        ai.Fail = null;
        ai.Respond = _ => new PrepBriefModel(" ", [], [], [], []);
        var invalid = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        await AssertProblem(
            invalid,
            HttpStatusCode.BadGateway,
            "AI_OUTPUT_INVALID",
            "The AI provider returned output that could not be used.");
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(0, await db.PrepBriefs.CountAsync(Ct));
            var operations = await db.AiUsageLedger
                .AsNoTracking()
                .Where(row => row.OperationId.StartsWith(prefix))
                .Select(row => row.OperationId)
                .ToListAsync(Ct);
            Assert.Equal(2, operations.Count);
            Assert.Equal(2, operations.Distinct().Count());
        }

        ai.Respond = _ => BriefModel();
        var retried = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
        await using var check = factory.CreateDbContext();
        Assert.Equal(1, await check.PrepBriefs.CountAsync(Ct));
    }

    [Fact]
    public async Task Auth_and_antiforgery()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }
        var path = $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs";
        var body = new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId };

        using var anonymous = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/prep-briefs/{Guid.NewGuid()}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(path, content: null, Ct)).StatusCode);
        var missingToken = await ApiClient.SendAsync(client, HttpMethod.Post, path, null, body);
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/prep-briefs/{id}", Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Optional_nested_get_returns_null_until_generated_and_view_when_present()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }
        var path = $"/api/v1/job-descriptions/{seeded.JobId}/prep-brief?careerProfileKey={ProfileKey}&resumeVersionId={seeded.ResumeVersionId}";

        var optionalMissing = await client.GetAsync($"{path}&optional=true", Ct);
        Assert.Equal(HttpStatusCode.OK, optionalMissing.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await ApiClient.ReadJson(optionalMissing)).ValueKind);

        await AssertProblem(
            await client.GetAsync(path, Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");
        await AssertProblem(
            await client.GetAsync($"{path}&optional=false", Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");

        var created = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdId = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();

        var optionalPresent = await client.GetAsync($"{path}&optional=true", Ct);
        Assert.Equal(HttpStatusCode.OK, optionalPresent.StatusCode);
        Assert.Equal(createdId, (await ApiClient.ReadJson(optionalPresent)).GetProperty("id").GetGuid());

        await AssertProblem(
            await client.GetAsync(
                $"/api/v1/job-descriptions/{Guid.NewGuid()}/prep-brief?careerProfileKey={ProfileKey}&optional=true",
                Ct),
            HttpStatusCode.NotFound,
            "JOB_DESCRIPTION_NOT_FOUND",
            "Job description not found.");
    }

    [Fact]
    public async Task Deleting_job_or_resume_version_or_all_data_removes_briefs()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        Seeded jobSeeded;
        Guid jobBriefId;
        await using (var db = factory.CreateDbContext())
        {
            jobSeeded = await SeedInputsAsync(db);
            var created = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/job-descriptions/{jobSeeded.JobId}/prep-briefs",
                token,
                new { careerProfileKey = ProfileKey, resumeVersionId = jobSeeded.ResumeVersionId });
            jobBriefId = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
            await db.JobDescriptions.Where(row => row.Id == jobSeeded.JobId).ExecuteDeleteAsync(Ct);
        }
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(0, await db.PrepBriefs.CountAsync(Ct));
        }
        await AssertProblem(
            await client.GetAsync($"/api/v1/prep-briefs/{jobBriefId}", Ct),
            HttpStatusCode.NotFound,
            "PREP_BRIEF_NOT_FOUND",
            "Prep brief not found.");

        Seeded resumeSeeded;
        Guid resumeBriefId;
        await using (var db = factory.CreateDbContext())
        {
            resumeSeeded = await SeedInputsAsync(db);
            var created = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/job-descriptions/{resumeSeeded.JobId}/prep-briefs",
                token,
                new { careerProfileKey = ProfileKey, resumeVersionId = resumeSeeded.ResumeVersionId });
            resumeBriefId = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
            await db.ResumeVersions.Where(row => row.Id == resumeSeeded.ResumeVersionId).ExecuteDeleteAsync(Ct);
        }
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(0, await db.PrepBriefs.CountAsync(row => row.Id == resumeBriefId, Ct));
        }

        Seeded allSeeded;
        await using (var db = factory.CreateDbContext())
        {
            allSeeded = await SeedInputsAsync(db);
            var created = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/job-descriptions/{allSeeded.JobId}/prep-briefs",
                token,
                new { careerProfileKey = ProfileKey, resumeVersionId = allSeeded.ResumeVersionId });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }
        using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
        using var scope = host.Services.CreateScope();
        var deletion = scope.ServiceProvider.GetRequiredService<DeletionService>();
        Assert.IsType<DocumentOutcome<bool>.Ok>(await deletion.DeleteAllAsync(Ct));
        await using var check = factory.CreateDbContext();
        Assert.Equal(0, await check.PrepBriefs.CountAsync(Ct));
        Assert.Equal(0, await check.JobDescriptions.CountAsync(Ct));
        Assert.Equal(0, await check.Resumes.CountAsync(Ct));
    }

    [Fact]
    public async Task View_returns_confident_study_links_for_gaps_weak_requirements_and_actions()
    {
        var ai = Ai();
        ai.Respond = _ => BriefModel() with
        {
            Requirements =
            [
                new PrepRequirementModel("Structured logging and distributed tracing", "required", "partial", "r", "i", "a"),
                new PrepRequirementModel("Structured logging and distributed tracing", "required", "strong", "r", "i", "a"),
            ],
            Gaps =
            [
                new PrepGapModel("EF Core query translation and change tracking", "high", "w", "a"),
                new PrepGapModel("Containers knowledge", "low", "w", "a"),
            ],
            StudyActions = ["Practise idempotent operations and caching invalidation."],
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var id = body.GetProperty("id").GetGuid();
        AssertStudyLinks(body);
        var byId = await client.GetAsync($"/api/v1/prep-briefs/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, byId.StatusCode);
        var byIdBody = await ApiClient.ReadJson(byId);
        AssertStudyLinks(byIdBody);

        var content = body.GetProperty("content");
        var requirements = content.GetProperty("requirements").EnumerateArray().ToList();
        Assert.Equal(2, requirements.Count);
        Assert.Equal("Structured logging and distributed tracing", requirements[0].GetProperty("requirement").GetString());
        Assert.Equal("partial", requirements[0].GetProperty("status").GetString());
        Assert.Equal("Structured logging and distributed tracing", requirements[1].GetProperty("requirement").GetString());
        Assert.Equal("strong", requirements[1].GetProperty("status").GetString());
        var gaps = content.GetProperty("gaps").EnumerateArray().ToList();
        Assert.Equal(2, gaps.Count);
        Assert.Equal("EF Core query translation and change tracking", gaps[0].GetProperty("title").GetString());
        Assert.Equal("Containers knowledge", gaps[1].GetProperty("title").GetString());
        Assert.Equal(
            "Practise idempotent operations and caching invalidation.",
            Assert.Single(content.GetProperty("studyActions").EnumerateArray()).GetString());

        static void AssertStudyLinks(JsonElement element)
        {
            var links = element.GetProperty("studyLinks").EnumerateArray()
                .Select(link => (
                    Section: link.GetProperty("section").GetString() ?? string.Empty,
                    Index: link.GetProperty("index").GetInt32(),
                    CompetencyKey: link.GetProperty("competencyKey").GetString() ?? string.Empty,
                    CompetencyDisplayName: link.GetProperty("competencyDisplayName").GetString() ?? string.Empty))
                .ToList();
            Assert.Equal(
                [
                    ("gap", 0, "dotnet.efcore-data-access", "EF Core data access"),
                    ("requirement", 0, "dotnet.observability-operations", "Observability and operations"),
                    ("study_action", 0, "dotnet.consistency-idempotency", "Consistency, idempotency and caching"),
                ],
                links);
        }
    }

    [Fact]
    public async Task View_returns_empty_study_links_when_profile_is_not_active()
    {
        var ai = Ai();
        ai.Respond = _ => BriefModel() with
        {
            Gaps = [new PrepGapModel("EF Core query translation and change tracking", "high", "w", "a")],
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var created = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();

        try
        {
            await using (var db = factory.CreateDbContext())
            {
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE career_profiles SET lifecycle_status = 'retired' WHERE profile_key = {ProfileKey}",
                    Ct);
            }

            var response = await client.GetAsync($"/api/v1/prep-briefs/{id}", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal(JsonValueKind.Array, body.GetProperty("studyLinks").ValueKind);
            Assert.Equal(0, body.GetProperty("studyLinks").GetArrayLength());
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            await db.Database.ExecuteSqlAsync(
                $"UPDATE career_profiles SET lifecycle_status = 'active' WHERE profile_key = {ProfileKey}",
                Ct);
        }
    }

    [Fact]
    public async Task View_returns_empty_study_links_when_nothing_matches()
    {
        var ai = Ai();
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedInputsAsync(db);
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/job-descriptions/{seeded.JobId}/prep-briefs",
            token,
            new { careerProfileKey = ProfileKey, resumeVersionId = seeded.ResumeVersionId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(JsonValueKind.Array, body.GetProperty("studyLinks").ValueKind);
        Assert.Equal(0, body.GetProperty("studyLinks").GetArrayLength());
    }

    private static void AssertFallbackRecommendation(JsonElement body, string expectedKey)
    {
        Assert.Equal(expectedKey, body.GetProperty("recommendedCodingChallengeKey").GetString());
        var recommendation = Assert.Single(body.GetProperty("recommendedCodingChallenges").EnumerateArray());
        Assert.Equal(expectedKey, recommendation.GetProperty("challengeKey").GetString());
        Assert.Equal(JsonValueKind.Null, recommendation.GetProperty("gapTitle").ValueKind);
        Assert.Equal("Start with the first challenge for this role.", recommendation.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, recommendation.GetProperty("latestAttempt").ValueKind);
    }

    private static void AssertAttemptSummary(
        JsonElement element,
        Guid id,
        string status,
        int passedTests,
        int totalTests,
        DateTimeOffset createdAt)
    {
        Assert.Equal(id, element.GetProperty("id").GetGuid());
        Assert.Equal(status, element.GetProperty("status").GetString());
        Assert.Equal(passedTests, element.GetProperty("passedTests").GetInt32());
        Assert.Equal(totalTests, element.GetProperty("totalTests").GetInt32());
        Assert.Equal(createdAt, element.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(5, element.EnumerateObject().Count());
    }

    private static CodingAttempt Attempt(
        Guid id,
        string challengeKey,
        string language,
        string profileKey,
        string code,
        string status,
        int passedTests,
        int totalTests,
        DateTimeOffset createdAt) =>
        new()
        {
            Id = id,
            ChallengeKey = challengeKey,
            Language = language,
            CareerProfileKey = profileKey,
            Code = code,
            Status = status,
            PassedTests = passedTests,
            TotalTests = totalTests,
            Result = $$"""{"status":"{{status}}","passedTests":{{passedTests}},"totalTests":{{totalTests}},"tests":[],"compileError":null,"runtimeError":null,"timedOut":false}""",
            CreatedAt = createdAt,
        };

    private static FakeAiProvider Ai()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        ai.Respond = _ => BriefModel();
        return ai;
    }

    private static PrepBriefModel BriefModel() => new(
        "Strong backend fit.",
        [
            new PrepRequirementModel(
                "C# and .NET",
                "required",
                "strong",
                "Six years of C#.",
                "No interview evidence yet.",
                "Keep the C# example ready."),
        ],
        [new PrepGapModel("Distributed systems", "high", "No report evidence yet.", "Study queues.")],
        [new PrepQuestionModel("How do you handle retries?", "technical", "Reliability")],
        ["Practise retry and idempotency."]);

    private static async Task AssertProblem(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string detail)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(detail, body.GetProperty("detail").GetString());
    }

    private static async Task AssertValidationAsync(HttpResponseMessage response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var messages = body.GetProperty("errors").GetProperty(field)
            .EnumerateArray()
            .Select(value => value.GetString() ?? string.Empty)
            .ToList();
        Assert.Contains(message, messages);
    }

    private static async Task<Seeded> SeedInputsAsync(
        AppDbContext db,
        bool withResume = true,
        bool jdReady = true,
        bool resumeReady = true)
    {
        var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
        var jobId = Guid.NewGuid();
        var jobVersionId = Guid.NewGuid();
        db.JobDescriptions.Add(new JobDescription
        {
            Id = jobId,
            Title = "Backend Engineer",
            Company = "Acme",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.JobDescriptionVersions.Add(new JobDescriptionVersion
        {
            Id = jobVersionId,
            JobDescriptionId = jobId,
            VersionNumber = 1,
            RawText = "Build .NET APIs with C#.",
            Analysis = jdReady ? JdAnalysisJson : null,
            AnalysisStatus = jdReady ? "completed" : "pending",
            ParserVersion = "paste-1",
            PromptVersion = "jd-analysis-1",
            ModelId = "test-economy",
            CreatedAt = now,
            UpdatedAt = now,
        });
        Guid? resumeId = null;
        Guid? resumeVersionId = null;
        if (withResume)
        {
            var resumeGuid = Guid.NewGuid();
            var versionGuid = Guid.NewGuid();
            resumeId = resumeGuid;
            resumeVersionId = versionGuid;
            db.Resumes.Add(new Resume
            {
                Id = resumeGuid,
                DisplayName = "Backend CV",
                Status = "active",
                LatestVersionNumber = 1,
                CreatedAt = now,
                UpdatedAt = now,
            });
            db.ResumeVersions.Add(new ResumeVersion
            {
                Id = versionGuid,
                ResumeId = resumeGuid,
                VersionNumber = 1,
                R2ObjectKey = $"resumes/{resumeGuid}/{versionGuid}.pdf",
                OriginalFileName = "cv.pdf",
                ContentType = "application/pdf",
                FileSizeBytes = 1,
                FileHash = new string('a', 64),
                ExtractedText = "Six years of C#.",
                ExtractionStatus = "completed",
                Analysis = resumeReady ? ResumeAnalysisJson : null,
                AnalysisStatus = resumeReady ? "completed" : "pending",
                ParserVersion = "parser",
                PromptVersion = "resume-analysis-1",
                ModelId = "test-economy",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }
        await db.SaveChangesAsync(Ct);
        return new Seeded(jobId, jobVersionId, resumeId, resumeVersionId);
    }

    private sealed record Seeded(
        Guid JobId,
        Guid JobVersionId,
        Guid? ResumeId,
        Guid? ResumeVersionId);
}



