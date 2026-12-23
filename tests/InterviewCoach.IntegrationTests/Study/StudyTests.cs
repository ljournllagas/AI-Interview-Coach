using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Study;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Study;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Study;

[Collection("api")]
public sealed class StudyTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM study_workspaces;
            UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-22-grounded-explainer',
                ai_consent_withdrawn_at = NULL;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Crud_auth_antiforgery_and_cascade_deletion()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());

        using (var anonymous = host.CreateClient())
        {
            var denied = await anonymous.GetAsync("/api/v1/study-workspaces", Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }

        var (client, token) = await ApiClient.SignedInAsync(host);
        var noCsrf = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", null,
            new { topic = "Distributed systems" });
        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);

        var unknownProfile = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new { topic = "Queues", careerProfileKey = "missing-profile" });
        Assert.Equal(HttpStatusCode.NotFound, unknownProfile.StatusCode);
        var unknownProfileBody = await ApiClient.ReadJson(unknownProfile);
        Assert.Equal("CAREER_PROFILE_NOT_FOUND", unknownProfileBody.GetProperty("code").GetString());

        var competencyWithoutProfile = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new { topic = "Queues", competencyKey = "dotnet.async-concurrency" });
        Assert.Equal(HttpStatusCode.BadRequest, competencyWithoutProfile.StatusCode);
        var competencyProblem = await ApiClient.ReadJson(competencyWithoutProfile);
        Assert.True(competencyProblem.GetProperty("errors").TryGetProperty("competencyKey", out _));

        var blankTopic = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new { topic = "   ", missionMarkdown = "Learn", notesMarkdown = "" });
        Assert.Equal(HttpStatusCode.BadRequest, blankTopic.StatusCode);
        Assert.True((await ApiClient.ReadJson(blankTopic)).GetProperty("errors").TryGetProperty("topic", out _));

        string competencyKey;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.AsNoTracking()
                .SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var versionId = await db.CareerProfileVersions.AsNoTracking()
                .Where(row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber)
                .Select(row => row.Id)
                .SingleAsync(Ct);
            competencyKey = await db.ProfileCompetencies.AsNoTracking()
                .Where(row => row.CareerProfileVersionId == versionId)
                .OrderBy(row => row.SortOrder)
                .Select(row => row.Competency.CompetencyKey)
                .FirstAsync(Ct);
        }

        var create = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new
            {
                topic = "  Distributed systems  ",
                missionMarkdown = "## Mission\nLead reliable services.",
                notesMarkdown = "Remember to revisit queues.",
                careerProfileKey = "dotnet-backend-engineer",
                competencyKey,
            });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var workspace = await ApiClient.ReadJson(create);
        var workspaceId = workspace.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/study-workspaces/{workspaceId}", create.Headers.Location?.OriginalString);
        Assert.Equal("Distributed systems", workspace.GetProperty("topic").GetString());
        Assert.Equal("dotnet-backend-engineer", workspace.GetProperty("careerProfileKey").GetString());
        Assert.False(string.IsNullOrWhiteSpace(workspace.GetProperty("careerProfileDisplayName").GetString()));
        Assert.Equal(competencyKey, workspace.GetProperty("competencyKey").GetString());
        Assert.False(string.IsNullOrWhiteSpace(workspace.GetProperty("competencyDisplayName").GetString()));
        var seededResources = workspace.GetProperty("resources").EnumerateArray().ToList();
        Assert.NotEmpty(seededResources);
        Assert.All(seededResources, seeded =>
        {
            Assert.False(string.IsNullOrWhiteSpace(seeded.GetProperty("title").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(seeded.GetProperty("url").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(seeded.GetProperty("notes").GetString()));
            Assert.Contains(seeded.GetProperty("kind").GetString(), new[] { "knowledge", "community" });
        });
        var seededResourceCount = seededResources.Count;
        var createdResource = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/resources", token,
            new { kind = "knowledge", title = "  Queue patterns  ", url = "https://example.com/queues", notes = "**At-least-once** delivery." });
        Assert.Equal(HttpStatusCode.Created, createdResource.StatusCode);
        var resource = await ApiClient.ReadJson(createdResource);
        var resourceId = resource.GetProperty("id").GetGuid();
        Assert.Equal("Queue patterns", resource.GetProperty("title").GetString());

        var invalidResource = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/resources", token,
            new { kind = "video", title = "Bad", url = "javascript:alert(1)", notes = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResource.StatusCode);
        var invalidResourceBody = await ApiClient.ReadJson(invalidResource);
        Assert.True(invalidResourceBody.GetProperty("errors").TryGetProperty("kind", out _));
        Assert.True(invalidResourceBody.GetProperty("errors").TryGetProperty("url", out _));

        var updateResource = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/study-workspaces/{workspaceId}/resources/{resourceId}", token,
            new { kind = "community", title = "Queue community", url = (string?)null, notes = "Community notes." });
        Assert.Equal(HttpStatusCode.OK, updateResource.StatusCode);
        var updatedResource = await ApiClient.ReadJson(updateResource);
        Assert.Equal("community", updatedResource.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, updatedResource.GetProperty("url").ValueKind);

        var recordCreate = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/learning-records", token,
            new { title = "My takeaway", bodyMarkdown = "Queues trade latency for resilience." });
        Assert.Equal(HttpStatusCode.Created, recordCreate.StatusCode);
        var record = await ApiClient.ReadJson(recordCreate);
        var recordId = record.GetProperty("id").GetGuid();
        var recordUpdate = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/study-workspaces/{workspaceId}/learning-records/{recordId}", token,
            new { title = "My updated takeaway", bodyMarkdown = "Edited body." });
        Assert.Equal(HttpStatusCode.OK, recordUpdate.StatusCode);
        Assert.Equal("Edited body.", (await ApiClient.ReadJson(recordUpdate)).GetProperty("bodyMarkdown").GetString());

        var update = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/study-workspaces/{workspaceId}", token,
            new { topic = "Reliable messaging", missionMarkdown = "Mission v2", notesMarkdown = "Notes v2" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await ApiClient.ReadJson(update);
        Assert.Equal("Reliable messaging", updated.GetProperty("topic").GetString());
        Assert.Equal("Mission v2", updated.GetProperty("missionMarkdown").GetString());
        Assert.Equal(seededResourceCount + 1, updated.GetProperty("resources").GetArrayLength());
        Assert.Single(updated.GetProperty("learningRecords").EnumerateArray());

        var list = await client.GetAsync("/api/v1/study-workspaces", Ct);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var listBody = await ApiClient.ReadJson(list);
        var summary = Assert.Single(listBody.EnumerateArray());
        Assert.Equal(seededResourceCount + 1, summary.GetProperty("resourceCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("learningRecordCount").GetInt32());

        var wrongWorkspace = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/study-workspaces/{Guid.NewGuid()}", token,
            new { topic = "Nope", missionMarkdown = "", notesMarkdown = "" });
        Assert.Equal(HttpStatusCode.NotFound, wrongWorkspace.StatusCode);
        Assert.Equal("STUDY_WORKSPACE_NOT_FOUND", (await ApiClient.ReadJson(wrongWorkspace)).GetProperty("code").GetString());

        var deleteRecord = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}/learning-records/{recordId}", token),
            Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteRecord.StatusCode);

        var deleteResource = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}/resources/{resourceId}", token),
            Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteResource.StatusCode);

        var seededResourceId = seededResources[0].GetProperty("id").GetGuid();
        var deleteSeededResource = await client.SendAsync(
            NewRequest(
                HttpMethod.Delete,
                $"/api/v1/study-workspaces/{workspaceId}/resources/{seededResourceId}",
                token),
            Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteSeededResource.StatusCode);
        var afterSeededDelete = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct));
        Assert.Equal(seededResourceCount - 1, afterSeededDelete.GetProperty("resources").GetArrayLength());

        var deleteWorkspace = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}", token),
            Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteWorkspace.StatusCode);

        var missing = await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await using var check = factory.CreateDbContext();
        Assert.False(await check.StudyWorkspaces.AnyAsync(Ct));
        Assert.False(await check.StudyResources.AnyAsync(Ct));
        Assert.False(await check.StudyLearningRecords.AnyAsync(Ct));
    }

    [Fact]
    public async Task Zero_input_workspace_defaults_topic_and_seeds_resources_for_generation()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);

        string competencyKey;
        string competencyDisplayName;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.AsNoTracking()
                .SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var versionId = await db.CareerProfileVersions.AsNoTracking()
                .Where(row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber)
                .Select(row => row.Id)
                .SingleAsync(Ct);
            var competency = await db.ProfileCompetencies.AsNoTracking()
                .Include(row => row.Competency)
                .Where(row => row.CareerProfileVersionId == versionId)
                .OrderBy(row => row.SortOrder)
                .FirstAsync(Ct);
            competencyKey = competency.Competency.CompetencyKey;
            competencyDisplayName = competency.Competency.DisplayName;
        }

        var create = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new { careerProfileKey = "dotnet-backend-engineer", competencyKey });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var workspace = await ApiClient.ReadJson(create);
        var workspaceId = workspace.GetProperty("id").GetGuid();
        Assert.Equal(competencyDisplayName, workspace.GetProperty("topic").GetString());
        Assert.Equal(string.Empty, workspace.GetProperty("missionMarkdown").GetString());
        Assert.Equal(string.Empty, workspace.GetProperty("notesMarkdown").GetString());
        var resources = workspace.GetProperty("resources").EnumerateArray().ToList();
        Assert.NotEmpty(resources);
        var primaryResource = resources[0];
        var primaryResourceId = primaryResource.GetProperty("id").GetGuid();
        var primaryResourceTitle = primaryResource.GetProperty("title").GetString()!;
        var primaryResourceNotes = primaryResource.GetProperty("notes").GetString()!;

        ai.Respond = request =>
        {
            if (request.OperationId.StartsWith("study-lesson:", StringComparison.Ordinal))
            {
                return new StudyLessonModel(
                    "Competency lesson",
                    "Ties the lesson to the selected competency.",
                    "Explain one core idea.",
                    "## Lesson\nGrounded in the seeded resources.",
                    primaryResourceId.ToString("D"),
                    [new StudyCitationModel(primaryResourceId.ToString("D"))],
                    "Review tomorrow.",
                    [
                        new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1"),
                        new StudyQuizQuestionModel("Q2", ["A", "B", "C"], 1, "E2"),
                    ],
                    ExplainBackFixture(primaryResourceId));
            }

            return new StudyReferenceModel(
                "Competency reference",
                "## Reference\nSeeded source summary.",
                [new StudyCitationModel(primaryResourceId.ToString("D"))]);
        };

        var lessonResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, lessonResponse.StatusCode);
        var lesson = await ApiClient.ReadJson(lessonResponse);
        Assert.Equal(primaryResourceId, lesson.GetProperty("primaryResourceId").GetGuid());
        Assert.Equal(primaryResourceTitle, lesson.GetProperty("primaryResourceTitle").GetString());
        Assert.Contains("study-lesson", ai.Calls[0].ResponseJsonSchema);
        Assert.Contains(competencyKey, ai.Calls[0].UserContent);
        Assert.Contains(primaryResourceTitle, ai.Calls[0].UserContent);
        Assert.Contains(primaryResourceNotes, ai.Calls[0].UserContent);

        var referenceResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/reference-docs/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, referenceResponse.StatusCode);
        var reference = await ApiClient.ReadJson(referenceResponse);
        Assert.Equal("Competency reference", reference.GetProperty("title").GetString());
        Assert.Contains("study-reference", ai.Calls[1].ResponseJsonSchema);
        Assert.Contains(primaryResourceTitle, ai.Calls[1].UserContent);
    }

    [Fact]
    public async Task Quiz_feedback_persists_and_completion_is_idempotent()
    {
        var (client, token) = await ApiClient.SignedInAsync(factory.WithConfig());
        Guid workspaceId;
        Guid lessonId;
        string resourceIdText;
        await using (var db = factory.CreateDbContext())
        {
            var now = DateTimeOffset.UtcNow;
            var workspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "Queues",
                MissionMarkdown = "Mission",
                NotesMarkdown = "",
                CreatedAt = now,
                UpdatedAt = now,
            };
            var resource = new StudyResource
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspace.Id,
                Kind = "knowledge",
                Title = "Queue guide",
                Notes = "Notes",
                CreatedAt = now,
                UpdatedAt = now,
            };
            var quiz = new[]
            {
                new StoredStudyQuizQuestion(
                    "q1", "What does at-least-once mean?", ["Possible duplicates", "Never delivered", "Exactly once"], 0, "It can retry deliveries."),
                new StoredStudyQuizQuestion(
                    "q2", "Name the retry pattern.", ["No retry", "Exponential backoff", "Always fail"], 1, "Backoff spaces retries."),
            };
            var lesson = new StudyLesson
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspace.Id,
                LessonNumber = 1,
                Title = "Delivery semantics",
                MissionTie = "Tie",
                OneWin = "Win",
                BodyMarkdown = "Body",
                PrimaryResourceId = resource.Id,
                Citations = JsonSerializer.Serialize(new[] { new StudyCitation("resource", resource.Id.ToString("D"), resource.Title) }),
                FollowUpReminder = "Review tomorrow.",
                Quiz = JsonSerializer.Serialize(quiz),
                PromptVersion = "study-lesson-1",
                ModelId = "test-reasoning",
                InputHash = new string('a', 64),
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.StudyWorkspaces.Add(workspace);
            db.StudyResources.Add(resource);
            db.StudyLessons.Add(lesson);
            await db.SaveChangesAsync(Ct);
            workspaceId = workspace.Id;
            lessonId = lesson.Id;
            resourceIdText = resource.Id.ToString("D");
        }

        var read = await client.GetAsync($"/api/v1/study-lessons/{lessonId}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var lessonBody = await ApiClient.ReadJson(read);
        Assert.Equal(workspaceId, lessonBody.GetProperty("studyWorkspaceId").GetGuid());
        Assert.Equal(1, lessonBody.GetProperty("lessonNumber").GetInt32());
        Assert.Equal("Queue guide", lessonBody.GetProperty("primaryResourceTitle").GetString());
        Assert.Equal(JsonValueKind.Null, lessonBody.GetProperty("completedAt").ValueKind);
        var publicQuiz = lessonBody.GetProperty("quiz");
        Assert.Equal(2, publicQuiz.GetArrayLength());
        Assert.False(publicQuiz[0].TryGetProperty("correctOptionIndex", out _));
        Assert.False(publicQuiz[0].TryGetProperty("explanation", out _));
        Assert.Equal(3, publicQuiz[0].GetProperty("options").GetArrayLength());
        Assert.Equal(resourceIdText, lessonBody.GetProperty("citations")[0].GetProperty("sourceId").GetString());
        Assert.Equal(0, lessonBody.GetProperty("explainBack").GetArrayLength());

        var invalidMissing = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new { answers = new[] { new { questionId = "q1", selectedOptionIndex = 0 } } });
        Assert.Equal(HttpStatusCode.BadRequest, invalidMissing.StatusCode);
        Assert.True((await ApiClient.ReadJson(invalidMissing)).GetProperty("errors").TryGetProperty("answers", out _));

        var invalidIndex = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 9 },
                    new { questionId = "q2", selectedOptionIndex = 1 },
                },
            });
        Assert.Equal(HttpStatusCode.BadRequest, invalidIndex.StatusCode);

        var attempt = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 0 },
                    new { questionId = "q2", selectedOptionIndex = 0 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, attempt.StatusCode);
        var attemptBody = await ApiClient.ReadJson(attempt);
        var attemptId = attemptBody.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/study-quiz-attempts/{attemptId}", attempt.Headers.Location?.OriginalString);
        Assert.Equal(1, attemptBody.GetProperty("correctCount").GetInt32());
        Assert.Equal(2, attemptBody.GetProperty("totalCount").GetInt32());
        var results = attemptBody.GetProperty("results");
        Assert.True(results[0].GetProperty("correct").GetBoolean());
        Assert.Equal(0, results[0].GetProperty("correctOptionIndex").GetInt32());
        Assert.Equal("It can retry deliveries.", results[0].GetProperty("explanation").GetString());
        Assert.False(results[1].GetProperty("correct").GetBoolean());
        Assert.Equal(1, results[1].GetProperty("correctOptionIndex").GetInt32());
        Assert.Equal("Backoff spaces retries.", results[1].GetProperty("explanation").GetString());
        Assert.Equal(new[] { "q2" }, ReadStrings(attemptBody.GetProperty("missedQuestionIds")));

        var attemptRead = await client.GetAsync($"/api/v1/study-quiz-attempts/{attemptId}", Ct);
        Assert.Equal(HttpStatusCode.OK, attemptRead.StatusCode);
        Assert.Equal(attemptId, (await ApiClient.ReadJson(attemptRead)).GetProperty("id").GetGuid());

        var complete = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/complete", token, null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var completed = await ApiClient.ReadJson(complete);
        var completedAt = completed.GetProperty("completedAt").GetDateTimeOffset();
        Assert.Equal(1, completed.GetProperty("attemptCount").GetInt32());
        Assert.Equal(attemptId, completed.GetProperty("latestAttempt").GetProperty("id").GetGuid());
        Assert.Equal(new[] { "q2" }, ReadStrings(completed.GetProperty("latestAttempt").GetProperty("missedQuestionIds")));
        var completeAgain = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/complete", token, null);
        Assert.Equal(HttpStatusCode.OK, completeAgain.StatusCode);
        Assert.Equal(
            completedAt.ToUnixTimeMilliseconds(),
            (await ApiClient.ReadJson(completeAgain)).GetProperty("completedAt").GetDateTimeOffset().ToUnixTimeMilliseconds());

        await using (var db = factory.CreateDbContext())
        {
            Assert.True(await db.StudyQuizAttempts.AnyAsync(row => row.Id == attemptId, Ct));
            Assert.NotNull((await db.StudyLessons.SingleAsync(row => row.Id == lessonId, Ct)).CompletedAt);
        }

        var deleteResource = await client.SendAsync(
            NewRequest(
                HttpMethod.Delete,
                $"/api/v1/study-workspaces/{workspaceId}/resources/{resourceIdText}",
                token),
            Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteResource.StatusCode);
        var lessonAfterResourceDelete = await client.GetAsync($"/api/v1/study-lessons/{lessonId}", Ct);
        Assert.Equal(HttpStatusCode.OK, lessonAfterResourceDelete.StatusCode);
        var afterDeleteBody = await ApiClient.ReadJson(lessonAfterResourceDelete);
        Assert.Equal(JsonValueKind.Null, afterDeleteBody.GetProperty("primaryResourceId").ValueKind);
        Assert.Equal(JsonValueKind.Null, afterDeleteBody.GetProperty("primaryResourceTitle").ValueKind);
        Assert.Equal(
            resourceIdText,
            afterDeleteBody.GetProperty("citations")[0].GetProperty("sourceId").GetString());

        var deleteWorkspace = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}", token),
            Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteWorkspace.StatusCode);
        await using var afterDelete = factory.CreateDbContext();
        Assert.False(await afterDelete.StudyLessons.AnyAsync(Ct));
        Assert.False(await afterDelete.StudyQuizAttempts.AnyAsync(Ct));
    }

    [Fact]
    public async Task Generation_requires_consent_and_resources_without_ai_calls()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);

        Guid workspaceId;
        await using (var db = factory.CreateDbContext())
        {
            var now = DateTimeOffset.UtcNow;
            var workspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "Queues",
                MissionMarkdown = "Mission",
                NotesMarkdown = "",
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.StudyWorkspaces.Add(workspace);
            await db.SaveChangesAsync(Ct);
            workspaceId = workspace.Id;
        }

        var noResources = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Conflict, noResources.StatusCode);
        var noResourcesBody = await ApiClient.ReadJson(noResources);
        Assert.Equal("STUDY_RESOURCES_REQUIRED", noResourcesBody.GetProperty("code").GetString());
        Assert.Contains("Add at least one resource", noResourcesBody.GetProperty("detail").GetString());
        Assert.Equal(0, ai.CallCount);

        var resource = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/resources", token,
            new { kind = "knowledge", title = "Queue guide", notes = "At-least-once means possible duplicates." });
        Assert.Equal(HttpStatusCode.Created, resource.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_version = '2026-12-10' ", Ct);
        }

        var noConsent = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Forbidden, noConsent.StatusCode);
        Assert.Equal("CONSENT_REQUIRED", (await ApiClient.ReadJson(noConsent)).GetProperty("code").GetString());
        var noConsentReference = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/reference-docs/generate", token, null);
        Assert.Equal(HttpStatusCode.Forbidden, noConsentReference.StatusCode);
        Assert.Equal(0, ai.CallCount);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_version = '2026-12-22-grounded-explainer' ", Ct);
        }

        var missing = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{Guid.NewGuid()}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task Lesson_and_reference_generation_persist_grounded_bounded_output_and_ledger()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);

        Guid workspaceId;
        Guid resourceId;
        string competencyKey;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.AsNoTracking()
                .SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var versionId = await db.CareerProfileVersions.AsNoTracking()
                .Where(row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber)
                .Select(row => row.Id)
                .SingleAsync(Ct);
            competencyKey = await db.ProfileCompetencies.AsNoTracking()
                .Where(row => row.CareerProfileVersionId == versionId)
                .OrderBy(row => row.SortOrder)
                .Select(row => row.Competency.CompetencyKey)
                .FirstAsync(Ct);
            var now = DateTimeOffset.UtcNow;
            var workspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "Queue delivery",
                MissionMarkdown = "Lead reliable messaging.",
                NotesMarkdown = "Revisit retries.",
                CareerProfileId = profile.Id,
                CompetencyKey = competencyKey,
                CreatedAt = now,
                UpdatedAt = now,
            };
            var resource = new StudyResource
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspace.Id,
                Kind = "knowledge",
                Title = "Queue guide",
                Url = "https://example.com/queues",
                Notes = "At-least-once delivery allows duplicates. Use idempotency keys.",
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.StudyWorkspaces.Add(workspace);
            db.StudyResources.Add(resource);
            db.StudyLearningRecords.Add(new StudyLearningRecord
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspace.Id,
                Title = "Earlier note",
                BodyMarkdown = "Consumers must be idempotent.",
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
            workspaceId = workspace.Id;
            resourceId = resource.Id;
        }

        ai.Respond = request =>
        {
            if (request.OperationId.StartsWith("study-lesson:", StringComparison.Ordinal))
            {
                return new StudyLessonModel(
                    "  Delivery semantics  ",
                    "Ties delivery guarantees to reliable messaging.",
                    "Explain one duplicate scenario.",
                    "## Lesson\nUse idempotency keys.\n\n<script>alert(1)</script>",
                    resourceId.ToString("D"),
                    [
                        new StudyCitationModel(resourceId.ToString("D")),
                        new StudyCitationModel("not-a-source"),
                    ],
                    "Review idempotency tomorrow.",
                    [
                        new StudyQuizQuestionModel("What does at-least-once allow?", ["Duplicates", "No delivery", "Exactly once"], 0, "Retries can duplicate."),
                        new StudyQuizQuestionModel("Which key prevents duplicate effects?", ["Timestamp", "Idempotency key", "Session id"], 0, "Idempotency keys deduplicate."),
                    ],
                    ExplainBackFixture(resourceId));
            }

            return new StudyReferenceModel(
                "Queue reference",
                "## Reference\n- At-least-once delivery",
                [new StudyCitationModel(resourceId.ToString("D"))]);
        };

        int interviewsBefore;
        int skillAssessmentsBefore;
        int learningPlanBefore;
        await using (var db = factory.CreateDbContext())
        {
            interviewsBefore = await db.Interviews.CountAsync(Ct);
            skillAssessmentsBefore = await db.SkillAssessments.CountAsync(Ct);
            learningPlanBefore = await db.LearningPlanItems.CountAsync(Ct);
        }

        var lessonResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, lessonResponse.StatusCode);
        var lessonBody = await ApiClient.ReadJson(lessonResponse);
        var lessonId = lessonBody.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/study-lessons/{lessonId}", lessonResponse.Headers.Location?.OriginalString);
        Assert.Equal(1, lessonBody.GetProperty("lessonNumber").GetInt32());
        Assert.Equal("Delivery semantics", lessonBody.GetProperty("title").GetString());
        Assert.Equal("Ties delivery guarantees to reliable messaging.", lessonBody.GetProperty("missionTie").GetString());
        Assert.Equal("Explain one duplicate scenario.", lessonBody.GetProperty("oneWin").GetString());
        Assert.Equal("Review idempotency tomorrow.", lessonBody.GetProperty("followUpReminder").GetString());
        Assert.Equal(resourceId, lessonBody.GetProperty("primaryResourceId").GetGuid());
        Assert.Equal("Queue guide", lessonBody.GetProperty("primaryResourceTitle").GetString());
        var citations = lessonBody.GetProperty("citations");
        var citation = Assert.Single(citations.EnumerateArray());
        Assert.Equal("resource", citation.GetProperty("kind").GetString());
        Assert.Equal(resourceId.ToString("D"), citation.GetProperty("sourceId").GetString());
        Assert.Equal("Queue guide", citation.GetProperty("label").GetString());
        var quiz = lessonBody.GetProperty("quiz");
        Assert.Equal(2, quiz.GetArrayLength());
        Assert.Equal("What does at-least-once allow?", quiz[0].GetProperty("prompt").GetString());
        Assert.Equal(["Duplicates", "No delivery", "Exactly once"], quiz[0].GetProperty("options").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal(["Session id", "Timestamp", "Idempotency key"], quiz[1].GetProperty("options").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.False(quiz[0].TryGetProperty("correctOptionIndex", out _));
        var explainBack = lessonBody.GetProperty("explainBack");
        var explainBackPrompt = Assert.Single(explainBack.EnumerateArray());
        Assert.Equal("e1", explainBackPrompt.GetProperty("id").GetString());
        Assert.Equal("Explain how retries can create duplicates.", explainBackPrompt.GetProperty("prompt").GetString());
        Assert.Equal(
            ["Retries can send a message again.", "Idempotency keys prevent duplicate effects."],
            explainBackPrompt.GetProperty("keyPoints").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal(
            "The broker can retry a delivery, so one message can arrive twice. Use an idempotency key to stop duplicate effects.",
            explainBackPrompt.GetProperty("modelAnswer").GetString());
        var explainBackCitation = Assert.Single(explainBackPrompt.GetProperty("citations").EnumerateArray());
        Assert.Equal("resource", explainBackCitation.GetProperty("kind").GetString());
        Assert.Equal(resourceId.ToString("D"), explainBackCitation.GetProperty("sourceId").GetString());
        Assert.Equal("Queue guide", explainBackCitation.GetProperty("label").GetString());
        Assert.False(explainBackPrompt.TryGetProperty("correctOptionIndex", out _));
        Assert.False(explainBackPrompt.TryGetProperty("explanation", out _));
        Assert.Equal("study-lesson-5", lessonBody.GetProperty("promptVersion").GetString());
        Assert.Equal("test-reasoning", lessonBody.GetProperty("modelId").GetString());

        var firstCall = ai.Calls[0];
        Assert.Equal(TaskAliases.TextReasoning, firstCall.TaskAlias);
        Assert.Null(firstCall.InterviewId);
        Assert.StartsWith($"study-lesson:{workspaceId}:gen:", firstCall.OperationId);
        Assert.Equal(8, firstCall.OperationId.Split(':')[3].Length);
        Assert.Contains("study-lesson", firstCall.ResponseJsonSchema);
        Assert.Contains("----- BEGIN UNTRUSTED DATA -----", firstCall.UserContent);
        Assert.Contains("At-least-once delivery allows duplicates.", firstCall.UserContent);
        Assert.Contains("Consumers must be idempotent.", firstCall.UserContent);
        Assert.Contains(resourceId.ToString("D"), firstCall.UserContent);
        Assert.Contains("Career Profile:", firstCall.UserContent);
        Assert.Contains(competencyKey, firstCall.UserContent);
        Assert.Contains("app-evidence:profile-mastery", firstCall.UserContent);
        Assert.Equal(StudyPrompts.LessonSystemInstruction, firstCall.SystemInstruction);

        await using (var db = factory.CreateDbContext())
        {
            var stored = await db.StudyLessons.AsNoTracking().SingleAsync(row => row.Id == lessonId, Ct);
            Assert.Equal(
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(firstCall.UserContent))).ToLowerInvariant(),
                stored.InputHash);
            Assert.Equal(64, stored.InputHash.Length);
            var storedQuiz = JsonSerializer.Deserialize<List<StoredStudyQuizQuestion>>(
                stored.Quiz, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.Equal(0, storedQuiz[0].CorrectOptionIndex);
            Assert.Equal(1, storedQuiz[1].CorrectOptionIndex);
            var storedExplainBack = JsonSerializer.Deserialize<List<StoredStudyExplainBackPrompt>>(
                stored.ExplainBack, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            var storedExplainBackPrompt = Assert.Single(storedExplainBack);
            Assert.Equal("e1", storedExplainBackPrompt.Id);
            Assert.Equal("Explain how retries can create duplicates.", storedExplainBackPrompt.Prompt);
            Assert.Equal(2, storedExplainBackPrompt.KeyPoints.Count);
            var ledger = await db.AiUsageLedger.AsNoTracking()
                .Where(row => row.OperationId.StartsWith(firstCall.OperationId))
                .ToListAsync(Ct);
            Assert.NotEmpty(ledger);
            Assert.Equal(interviewsBefore, await db.Interviews.CountAsync(Ct));
            Assert.Equal(skillAssessmentsBefore, await db.SkillAssessments.CountAsync(Ct));
            Assert.Equal(learningPlanBefore, await db.LearningPlanItems.CountAsync(Ct));
        }

        var lessonRead = await client.GetAsync($"/api/v1/study-lessons/{lessonId}", Ct);
        Assert.Equal(HttpStatusCode.OK, lessonRead.StatusCode);
        var lessonReadBody = await ApiClient.ReadJson(lessonRead);
        Assert.Equal(
            "e1",
            Assert.Single(lessonReadBody.GetProperty("explainBack").EnumerateArray()).GetProperty("id").GetString());

        var workspaceRead = await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct);
        Assert.Equal(HttpStatusCode.OK, workspaceRead.StatusCode);
        var workspaceBody = await ApiClient.ReadJson(workspaceRead);
        var workspaceLesson = Assert.Single(workspaceBody.GetProperty("lessons").EnumerateArray());
        Assert.Equal(
            "Explain how retries can create duplicates.",
            Assert.Single(workspaceLesson.GetProperty("explainBack").EnumerateArray()).GetProperty("prompt").GetString());

        var referenceResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/reference-docs/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, referenceResponse.StatusCode);
        var referenceBody = await ApiClient.ReadJson(referenceResponse);
        var referenceId = referenceBody.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/study-reference-docs/{referenceId}", referenceResponse.Headers.Location?.OriginalString);
        Assert.Equal("Queue reference", referenceBody.GetProperty("title").GetString());
        Assert.Equal("study-reference-2", referenceBody.GetProperty("promptVersion").GetString());
        Assert.Single(referenceBody.GetProperty("citations").EnumerateArray());
        Assert.StartsWith($"study-reference:{workspaceId}:gen:", ai.Calls[1].OperationId);
        Assert.Contains("study-reference", ai.Calls[1].ResponseJsonSchema);

        var secondLesson = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, secondLesson.StatusCode);
        Assert.Equal(2, (await ApiClient.ReadJson(secondLesson)).GetProperty("lessonNumber").GetInt32());
        Assert.NotEqual(ai.Calls[0].OperationId, ai.Calls[2].OperationId);
    }

    [Fact]
    public async Task Concurrent_lesson_generation_allocates_distinct_numbers()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        Guid workspaceId;
        Guid resourceId;
        await using (var db = factory.CreateDbContext())
        {
            var now = DateTimeOffset.UtcNow;
            var workspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "Concurrency",
                MissionMarkdown = "Mission",
                NotesMarkdown = "",
                CreatedAt = now,
                UpdatedAt = now,
            };
            var resource = new StudyResource
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspace.Id,
                Kind = "knowledge",
                Title = "Guide",
                Notes = "Notes",
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.StudyWorkspaces.Add(workspace);
            db.StudyResources.Add(resource);
            await db.SaveChangesAsync(Ct);
            workspaceId = workspace.Id;
            resourceId = resource.Id;
        }

        ai.Respond = _ => new StudyLessonModel(
            "Concurrent lesson",
            "Mission tie",
            "Win",
            "Body",
            resourceId.ToString("D"),
            [new StudyCitationModel(resourceId.ToString("D"))],
            "Follow up",
            [
                new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1"),
                new StudyQuizQuestionModel("Q2", ["A", "B", "C"], 1, "E2"),
            ],
            ExplainBackFixture(resourceId));

        var first = ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        var second = ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        var responses = await Task.WhenAll(first, second);
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var numbers = new List<int>();
        foreach (var response in responses)
        {
            numbers.Add((await ApiClient.ReadJson(response)).GetProperty("lessonNumber").GetInt32());
        }

        numbers.Sort();
        Assert.Equal([1, 2], numbers);
        await using var check = factory.CreateDbContext();
        Assert.Equal(
            [1, 2],
            await check.StudyLessons
                .Where(row => row.StudyWorkspaceId == workspaceId)
                .OrderBy(row => row.LessonNumber)
                .Select(row => row.LessonNumber)
                .ToListAsync(Ct));
    }

    [Fact]
    public async Task Invalid_output_and_provider_failures_persist_nothing()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        Guid workspaceId;
        Guid resourceId;
        DateTimeOffset workspaceUpdatedAt;
        await using (var db = factory.CreateDbContext())
        {
            var now = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
            var workspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "Queues",
                MissionMarkdown = "Mission",
                NotesMarkdown = "",
                CreatedAt = now,
                UpdatedAt = now,
            };
            var resource = new StudyResource
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspace.Id,
                Kind = "knowledge",
                Title = "Queue guide",
                Notes = "Notes",
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.StudyWorkspaces.Add(workspace);
            db.StudyResources.Add(resource);
            await db.SaveChangesAsync(Ct);
            workspaceId = workspace.Id;
            resourceId = resource.Id;
            workspaceUpdatedAt = now;
        }

        ai.Respond = _ => new StudyLessonModel(
            "Bad primary",
            "Mission tie",
            "Win",
            "Body",
            Guid.NewGuid().ToString("D"),
            [new StudyCitationModel(resourceId.ToString("D"))],
            "Reminder",
            [
                new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1"),
                new StudyQuizQuestionModel("Q2", ["A", "B", "C"], 1, "E2"),
            ],
            ExplainBackFixture(resourceId));
        var invalidLesson = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.BadGateway, invalidLesson.StatusCode);
        var invalidBody = await ApiClient.ReadJson(invalidLesson);
        Assert.Equal("AI_OUTPUT_INVALID", invalidBody.GetProperty("code").GetString());
        Assert.Equal("The AI provider returned output that could not be used.", invalidBody.GetProperty("detail").GetString());

        ai.Respond = _ => new StudyLessonModel(
            "Too few questions",
            "Mission tie",
            "Win",
            "Body",
            resourceId.ToString("D"),
            [new StudyCitationModel(resourceId.ToString("D"))],
            "Reminder",
            [new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1")],
            ExplainBackFixture(resourceId));
        var tooFewQuestions = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.BadGateway, tooFewQuestions.StatusCode);

        ai.Respond = _ => new StudyLessonModel(
            "Missing explain back",
            "Mission tie",
            "Win",
            "Body",
            resourceId.ToString("D"),
            [new StudyCitationModel(resourceId.ToString("D"))],
            "Reminder",
            [
                new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1"),
                new StudyQuizQuestionModel("Q2", ["A", "B", "C"], 1, "E2"),
            ]);
        var missingExplainBack = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.BadGateway, missingExplainBack.StatusCode);
        Assert.Equal("AI_OUTPUT_INVALID", (await ApiClient.ReadJson(missingExplainBack)).GetProperty("code").GetString());

        ai.Respond = _ => new StudyLessonModel(
            "Invalid explain back",
            "Mission tie",
            "Win",
            "Body",
            resourceId.ToString("D"),
            [new StudyCitationModel(resourceId.ToString("D"))],
            "Reminder",
            [
                new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1"),
                new StudyQuizQuestionModel("Q2", ["A", "B", "C"], 1, "E2"),
            ],
            [new StudyExplainBackPromptModel("Prompt", ["Only one point"], "Answer", null)]);
        var invalidExplainBack = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.BadGateway, invalidExplainBack.StatusCode);
        Assert.Equal("AI_OUTPUT_INVALID", (await ApiClient.ReadJson(invalidExplainBack)).GetProperty("code").GetString());

        ai.Respond = _ => new StudyReferenceModel("Reference", "Body", [new StudyCitationModel("unknown")]);
        var invalidReference = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/reference-docs/generate", token, null);
        Assert.Equal(HttpStatusCode.BadGateway, invalidReference.StatusCode);

        ai.Respond = null;
        ai.Fail = new AiBudgetLimitReachedException("Monthly AI budget reached.");
        var budget = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Conflict, budget.StatusCode);
        Assert.Equal("AI_BUDGET_LIMIT_REACHED", (await ApiClient.ReadJson(budget)).GetProperty("code").GetString());

        ai.Fail = new AiProviderUnavailableException();
        var unavailable = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/reference-docs/generate", token, null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("AI_PROVIDER_TEMPORARILY_UNAVAILABLE", (await ApiClient.ReadJson(unavailable)).GetProperty("code").GetString());

        await using var check = factory.CreateDbContext();
        Assert.Equal(0, await check.StudyLessons.CountAsync(Ct));
        Assert.Equal(0, await check.StudyReferenceDocs.CountAsync(Ct));
        var workspaceRow = await check.StudyWorkspaces.AsNoTracking().SingleAsync(row => row.Id == workspaceId, Ct);
        Assert.Equal(workspaceUpdatedAt, workspaceRow.UpdatedAt);
    }

    [Fact]
    public async Task Quiz_check_grades_without_persisting_or_leaking_keys()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (workspaceId, lessonId) = await SeedQuizLessonAsync();

        var workspaceBefore = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct));
        var lessonBefore = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-lessons/{lessonId}", Ct));
        foreach (var quizView in new[]
        {
            lessonBefore.GetProperty("quiz"),
            workspaceBefore.GetProperty("lessons")[0].GetProperty("quiz"),
        })
        {
            Assert.Equal(2, quizView.GetArrayLength());
            Assert.False(quizView[0].TryGetProperty("correctOptionIndex", out _));
            Assert.False(quizView[0].TryGetProperty("explanation", out _));
        }

        var correct = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", token,
            new { questionId = "q1", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
        var correctBody = await ApiClient.ReadJson(correct);
        Assert.Equal(
            new[]
            {
                "questionId", "selectedOptionIndex", "correctOptionIndex", "correct", "explanation",
                "selectedOptionExplanation", "correctOptionExplanation",
            },
            correctBody.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("q1", correctBody.GetProperty("questionId").GetString());
        Assert.Equal(0, correctBody.GetProperty("selectedOptionIndex").GetInt32());
        Assert.Equal(0, correctBody.GetProperty("correctOptionIndex").GetInt32());
        Assert.True(correctBody.GetProperty("correct").GetBoolean());
        Assert.Equal("It can retry deliveries.", correctBody.GetProperty("explanation").GetString());
        Assert.Equal(JsonValueKind.Null, correctBody.GetProperty("selectedOptionExplanation").ValueKind);
        Assert.Equal(JsonValueKind.Null, correctBody.GetProperty("correctOptionExplanation").ValueKind);

        var wrong = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", token,
            new { questionId = "q2", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        var wrongBody = await ApiClient.ReadJson(wrong);
        Assert.Equal("q2", wrongBody.GetProperty("questionId").GetString());
        Assert.Equal(0, wrongBody.GetProperty("selectedOptionIndex").GetInt32());
        Assert.Equal(1, wrongBody.GetProperty("correctOptionIndex").GetInt32());
        Assert.False(wrongBody.GetProperty("correct").GetBoolean());
        Assert.Equal("Backoff spaces retries.", wrongBody.GetProperty("explanation").GetString());

        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(0, await db.StudyQuizAttempts.CountAsync(Ct));
        }

        var workspaceAfter = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct));
        Assert.Equal(
            workspaceBefore.GetProperty("updatedAt").GetDateTimeOffset(),
            workspaceAfter.GetProperty("updatedAt").GetDateTimeOffset());
        var lessonAfter = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-lessons/{lessonId}", Ct));
        Assert.Equal(0, lessonAfter.GetProperty("attemptCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, lessonAfter.GetProperty("latestAttempt").ValueKind);
        var history = await client.GetAsync($"/api/v1/study-lessons/{lessonId}/quiz-attempts", Ct);
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(history)).GetArrayLength());

        var missingLesson = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{Guid.NewGuid()}/quiz-checks", token,
            new { questionId = "q1", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.NotFound, missingLesson.StatusCode);
        Assert.Equal(
            "STUDY_LESSON_NOT_FOUND",
            (await ApiClient.ReadJson(missingLesson)).GetProperty("code").GetString());

        foreach (var storedQuiz in new[] { "[]", "{}" })
        {
            var (_, emptyLessonId) = await SeedQuizLessonAsync(storedQuiz);
            var noQuiz = await ApiClient.SendAsync(
                client, HttpMethod.Post, $"/api/v1/study-lessons/{emptyLessonId}/quiz-checks", token,
                new { questionId = "q1", selectedOptionIndex = 0 });
            Assert.Equal(HttpStatusCode.BadRequest, noQuiz.StatusCode);
            Assert.Equal(
                "This lesson has no quiz to attempt.",
                (await ApiClient.ReadJson(noQuiz)).GetProperty("errors").GetProperty("questionId")[0].GetString());
        }

        foreach (var questionId in new string?[] { null, "   ", "missing" })
        {
            var invalidQuestion = await ApiClient.SendAsync(
                client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", token,
                new { questionId, selectedOptionIndex = 0 });
            Assert.Equal(HttpStatusCode.BadRequest, invalidQuestion.StatusCode);
            Assert.Equal(
                "Choose a quiz question.",
                (await ApiClient.ReadJson(invalidQuestion)).GetProperty("errors").GetProperty("questionId")[0].GetString());
        }

        foreach (var selectedOptionIndex in new int?[] { null, -1, 3 })
        {
            var invalidOption = await ApiClient.SendAsync(
                client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", token,
                new { questionId = "q1", selectedOptionIndex });
            Assert.Equal(HttpStatusCode.BadRequest, invalidOption.StatusCode);
            Assert.Equal(
                "Choose one listed option for this quiz question.",
                (await ApiClient.ReadJson(invalidOption)).GetProperty("errors").GetProperty("selectedOptionIndex")[0].GetString());
        }

        using (var anonymous = host.CreateClient())
        {
            var denied = await ApiClient.SendAsync(
                anonymous, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", null,
                new { questionId = "q1", selectedOptionIndex = 0 });
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }

        var noCsrf = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", null,
            new { questionId = "q1", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
    }

    [Fact]
    public async Task Quiz_check_returns_option_rationales_only_for_a_wrong_answer()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (_, lessonId) = await SeedQuizLessonAsync(RationaleQuizJson());

        var wrong = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", token,
            new { questionId = "q1", selectedOptionIndex = 2 });
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        var wrongBody = await ApiClient.ReadJson(wrong);
        Assert.Equal("It can retry deliveries.", wrongBody.GetProperty("explanation").GetString());
        Assert.Equal("Duplicates stay possible.", wrongBody.GetProperty("selectedOptionExplanation").GetString());
        Assert.Equal("Retries can repeat a message.", wrongBody.GetProperty("correctOptionExplanation").GetString());

        var correct = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", token,
            new { questionId = "q1", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
        var correctBody = await ApiClient.ReadJson(correct);
        Assert.Equal(JsonValueKind.Null, correctBody.GetProperty("selectedOptionExplanation").ValueKind);
        Assert.Equal(JsonValueKind.Null, correctBody.GetProperty("correctOptionExplanation").ValueKind);

        var legacyWrong = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-checks", token,
            new { questionId = "q2", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.OK, legacyWrong.StatusCode);
        var legacyBody = await ApiClient.ReadJson(legacyWrong);
        Assert.Equal(JsonValueKind.Null, legacyBody.GetProperty("selectedOptionExplanation").ValueKind);
        Assert.Equal(JsonValueKind.Null, legacyBody.GetProperty("correctOptionExplanation").ValueKind);
    }

    [Fact]
    public async Task Quiz_check_treats_a_stored_rationale_count_mismatch_as_none()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        const string mismatchQuiz =
            """[{"id":"q1","prompt":"Q1","options":["A","B","C"],"correctOptionIndex":0,"explanation":"E1","optionExplanations":["ra","rb"]},{"id":"q2","prompt":"Q2","options":["A","B","C"],"correctOptionIndex":1,"explanation":"E2"}]""";
        var (_, mismatchLessonId) = await SeedQuizLessonAsync(mismatchQuiz);

        var mismatch = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{mismatchLessonId}/quiz-checks", token,
            new { questionId = "q1", selectedOptionIndex = 2 });
        Assert.Equal(HttpStatusCode.OK, mismatch.StatusCode);
        var mismatchBody = await ApiClient.ReadJson(mismatch);
        Assert.False(mismatchBody.GetProperty("correct").GetBoolean());
        Assert.Equal(JsonValueKind.Null, mismatchBody.GetProperty("selectedOptionExplanation").ValueKind);
        Assert.Equal(JsonValueKind.Null, mismatchBody.GetProperty("correctOptionExplanation").ValueKind);

        const string blankEntryQuiz =
            """[{"id":"q1","prompt":"Q1","options":["A","B","C"],"correctOptionIndex":0,"explanation":"E1","optionExplanations":["ra","   ","rc"]},{"id":"q2","prompt":"Q2","options":["A","B","C"],"correctOptionIndex":1,"explanation":"E2"}]""";
        var (_, blankEntryLessonId) = await SeedQuizLessonAsync(blankEntryQuiz);

        var blankEntry = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{blankEntryLessonId}/quiz-checks", token,
            new { questionId = "q1", selectedOptionIndex = 1 });
        Assert.Equal(HttpStatusCode.OK, blankEntry.StatusCode);
        var blankEntryBody = await ApiClient.ReadJson(blankEntry);
        Assert.False(blankEntryBody.GetProperty("correct").GetBoolean());
        Assert.Equal(JsonValueKind.Null, blankEntryBody.GetProperty("selectedOptionExplanation").ValueKind);
        Assert.Equal("ra", blankEntryBody.GetProperty("correctOptionExplanation").GetString());
    }

    [Fact]
    public async Task Quiz_attempt_freezes_option_rationales_in_history()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (_, lessonId) = await SeedQuizLessonAsync(RationaleQuizJson());

        var submit = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 2 },
                    new { questionId = "q2", selectedOptionIndex = 0 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var submitBody = await ApiClient.ReadJson(submit);
        var attemptId = submitBody.GetProperty("id").GetGuid();
        var submitResults = submitBody.GetProperty("results");
        Assert.Equal("Duplicates stay possible.", submitResults[0].GetProperty("selectedOptionExplanation").GetString());
        Assert.Equal("Retries can repeat a message.", submitResults[0].GetProperty("correctOptionExplanation").GetString());
        Assert.Equal(JsonValueKind.Null, submitResults[1].GetProperty("selectedOptionExplanation").ValueKind);
        Assert.Equal(JsonValueKind.Null, submitResults[1].GetProperty("correctOptionExplanation").ValueKind);

        var history = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-lessons/{lessonId}/quiz-attempts", Ct));
        var historyResult = history[0].GetProperty("results")[0];
        Assert.Equal("Duplicates stay possible.", historyResult.GetProperty("selectedOptionExplanation").GetString());
        Assert.Equal("Retries can repeat a message.", historyResult.GetProperty("correctOptionExplanation").GetString());

        var single = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-quiz-attempts/{attemptId}", Ct));
        var singleResult = single.GetProperty("results")[0];
        Assert.Equal("Duplicates stay possible.", singleResult.GetProperty("selectedOptionExplanation").GetString());
        Assert.Equal("Retries can repeat a message.", singleResult.GetProperty("correctOptionExplanation").GetString());

        await using (var db = factory.CreateDbContext())
        {
            await db.StudyLessons
                .Where(lesson => lesson.Id == lessonId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(lesson => lesson.Quiz, LegacyQuizJson()), Ct);
        }

        var afterOverwrite = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-quiz-attempts/{attemptId}", Ct));
        var overwrittenResult = afterOverwrite.GetProperty("results")[0];
        Assert.Equal("Duplicates stay possible.", overwrittenResult.GetProperty("selectedOptionExplanation").GetString());
        Assert.Equal("Retries can repeat a message.", overwrittenResult.GetProperty("correctOptionExplanation").GetString());
    }

    [Fact]
    public async Task Quiz_attempt_written_before_rationales_reads_back()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (_, lessonId) = await SeedQuizLessonAsync(RationaleQuizJson());

        var submit = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 2 },
                    new { questionId = "q2", selectedOptionIndex = 1 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);
        var attemptId = (await ApiClient.ReadJson(submit)).GetProperty("id").GetGuid();

        await using (var db = factory.CreateDbContext())
        {
            await db.StudyQuizAttempts
                .Where(attempt => attempt.Id == attemptId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        attempt => attempt.Answers,
                        """[{"questionId":"q1","selectedOptionIndex":2,"correctOptionIndex":0,"correct":false,"explanation":"Old."}]"""),
                    Ct);
        }

        var legacy = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-quiz-attempts/{attemptId}", Ct));
        var legacyResult = legacy.GetProperty("results")[0];
        Assert.Equal("Old.", legacyResult.GetProperty("explanation").GetString());
        Assert.Equal(JsonValueKind.Null, legacyResult.GetProperty("selectedOptionExplanation").ValueKind);
        Assert.Equal(JsonValueKind.Null, legacyResult.GetProperty("correctOptionExplanation").ValueKind);

        await using (var db = factory.CreateDbContext())
        {
            await db.StudyQuizAttempts
                .Where(attempt => attempt.Id == attemptId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        attempt => attempt.Answers,
                        """[{"questionId":"q1","selectedOptionIndex":2,"correctOptionIndex":0,"correct":false,"explanation":"Old.","selectedOptionExplanation":"  why not  ","correctOptionExplanation":"   "}]"""),
                    Ct);
        }

        var history = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-lessons/{lessonId}/quiz-attempts", Ct));
        var cleanedResult = history[0].GetProperty("results")[0];
        Assert.Equal("why not", cleanedResult.GetProperty("selectedOptionExplanation").GetString());
        Assert.Equal(JsonValueKind.Null, cleanedResult.GetProperty("correctOptionExplanation").ValueKind);
    }

    [Fact]
    public async Task Quiz_rationales_never_appear_in_lesson_workspace_or_review_views()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (workspaceId, lessonId) = await SeedQuizLessonAsync(RationaleQuizJson());

        var submit = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 2 },
                    new { questionId = "q2", selectedOptionIndex = 1 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);

        var lessonResponse = await client.GetAsync($"/api/v1/study-lessons/{lessonId}", Ct);
        var workspaceResponse = await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct);
        var reviewResponse = await client.GetAsync("/api/v1/review", Ct);
        Assert.Equal(HttpStatusCode.OK, lessonResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, workspaceResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reviewResponse.StatusCode);

        var lessonRaw = await lessonResponse.Content.ReadAsStringAsync(Ct);
        var workspaceRaw = await workspaceResponse.Content.ReadAsStringAsync(Ct);
        var reviewRaw = await reviewResponse.Content.ReadAsStringAsync(Ct);
        foreach (var raw in new[] { lessonRaw, workspaceRaw, reviewRaw })
        {
            Assert.DoesNotContain("optionExplanations", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("Retries can repeat a message.", raw, StringComparison.Ordinal);
        }

        var review = await ApiClient.ReadJson(reviewResponse);
        var reviewItem = review.GetProperty("items").EnumerateArray()
            .Single(item => item.TryGetProperty("studyLessonId", out var id)
                && id.ValueKind == JsonValueKind.String
                && id.GetGuid() == lessonId);
        Assert.True(reviewItem.TryGetProperty("quizQuestion", out var quizQuestion));
        Assert.Equal(JsonValueKind.Object, quizQuestion.ValueKind);
    }

    [Fact]
    public async Task Quiz_attempt_history_is_ordered_and_tolerates_legacy_json()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (workspaceId, lessonId) = await SeedQuizLessonAsync();

        var attemptAResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 0 },
                    new { questionId = "q2", selectedOptionIndex = 0 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, attemptAResponse.StatusCode);
        var attemptAId = (await ApiClient.ReadJson(attemptAResponse)).GetProperty("id").GetGuid();

        var attemptBResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 1 },
                    new { questionId = "q2", selectedOptionIndex = 1 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, attemptBResponse.StatusCode);
        var attemptBBody = await ApiClient.ReadJson(attemptBResponse);
        var attemptBId = attemptBBody.GetProperty("id").GetGuid();
        Assert.Equal(1, attemptBBody.GetProperty("correctCount").GetInt32());
        Assert.Equal(2, attemptBBody.GetProperty("totalCount").GetInt32());
        Assert.Equal(new[] { "q1" }, ReadStrings(attemptBBody.GetProperty("missedQuestionIds")));

        await using (var db = factory.CreateDbContext())
        {
            var older = DateTimeOffset.UtcNow.AddHours(-1);
            await db.StudyQuizAttempts
                .Where(attempt => attempt.Id == attemptAId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(attempt => attempt.CreatedAt, older), Ct);
        }

        var historyResponse = await client.GetAsync($"/api/v1/study-lessons/{lessonId}/quiz-attempts", Ct);
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        var history = await ApiClient.ReadJson(historyResponse);
        Assert.Equal(2, history.GetArrayLength());
        var newest = history[0];
        var oldest = history[1];
        Assert.Equal(
            new[] { "id", "studyLessonId", "correctCount", "totalCount", "results", "missedQuestionIds", "createdAt" },
            newest.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(attemptBId, newest.GetProperty("id").GetGuid());
        Assert.Equal(lessonId, newest.GetProperty("studyLessonId").GetGuid());
        Assert.Equal(1, newest.GetProperty("correctCount").GetInt32());
        Assert.Equal(2, newest.GetProperty("totalCount").GetInt32());
        var newestResults = newest.GetProperty("results");
        Assert.Equal(2, newestResults.GetArrayLength());
        Assert.Equal("q1", newestResults[0].GetProperty("questionId").GetString());
        Assert.Equal("q2", newestResults[1].GetProperty("questionId").GetString());
        Assert.Equal(new[] { "q1" }, ReadStrings(newest.GetProperty("missedQuestionIds")));
        Assert.Equal(attemptAId, oldest.GetProperty("id").GetGuid());
        Assert.Equal(new[] { "q2" }, ReadStrings(oldest.GetProperty("missedQuestionIds")));

        var attemptRead = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-quiz-attempts/{attemptBId}", Ct));
        Assert.Equal(new[] { "q1" }, ReadStrings(attemptRead.GetProperty("missedQuestionIds")));

        var workspace = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct));
        var latestAttempt = workspace.GetProperty("lessons")[0].GetProperty("latestAttempt");
        Assert.Equal(attemptBId, latestAttempt.GetProperty("id").GetGuid());
        Assert.Equal(new[] { "q1" }, ReadStrings(latestAttempt.GetProperty("missedQuestionIds")));

        var (_, emptyLessonId) = await SeedQuizLessonAsync();
        var emptyHistory = await client.GetAsync($"/api/v1/study-lessons/{emptyLessonId}/quiz-attempts", Ct);
        Assert.Equal(HttpStatusCode.OK, emptyHistory.StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(emptyHistory)).GetArrayLength());

        async Task AssertNormalizedAsync(string answersJson, Action<JsonElement> assert)
        {
            await using (var db = factory.CreateDbContext())
            {
                await db.StudyQuizAttempts
                    .Where(attempt => attempt.Id == attemptBId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(attempt => attempt.Answers, answersJson), Ct);
            }

            var response = await client.GetAsync($"/api/v1/study-quiz-attempts/{attemptBId}", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal(1, body.GetProperty("correctCount").GetInt32());
            Assert.Equal(2, body.GetProperty("totalCount").GetInt32());
            assert(body);

            var list = await ApiClient.ReadJson(
                await client.GetAsync($"/api/v1/study-lessons/{lessonId}/quiz-attempts", Ct));
            Assert.Equal(attemptBId, list[0].GetProperty("id").GetGuid());
            Assert.Equal(1, list[0].GetProperty("correctCount").GetInt32());
            Assert.Equal(2, list[0].GetProperty("totalCount").GetInt32());
            assert(list[0]);
        }

        await AssertNormalizedAsync("null", body =>
        {
            Assert.Equal(0, body.GetProperty("results").GetArrayLength());
            Assert.Equal(0, body.GetProperty("missedQuestionIds").GetArrayLength());
        });

        await AssertNormalizedAsync(
            """[{"questionId":"q1","selectedOptionIndex":0,"correctOptionIndex":0,"correct":false,"explanation":"E"},null]""",
            body =>
            {
                Assert.Equal(1, body.GetProperty("results").GetArrayLength());
                Assert.Equal(new[] { "q1" }, ReadStrings(body.GetProperty("missedQuestionIds")));
            });

        await AssertNormalizedAsync(
            """[{"questionId":null,"selectedOptionIndex":0,"correctOptionIndex":0,"correct":false,"explanation":"E"},{"questionId":"   ","selectedOptionIndex":0,"correctOptionIndex":0,"correct":false,"explanation":"E"},{"questionId":"q2","selectedOptionIndex":1,"correctOptionIndex":1,"correct":true,"explanation":"E"}]""",
            body =>
            {
                var results = body.GetProperty("results");
                Assert.Equal(1, results.GetArrayLength());
                Assert.Equal("q2", results[0].GetProperty("questionId").GetString());
                Assert.Equal(0, body.GetProperty("missedQuestionIds").GetArrayLength());
            });

        await AssertNormalizedAsync(
            """[{"questionId":"  q1  ","selectedOptionIndex":0,"correctOptionIndex":0,"correct":false,"explanation":"E"}]""",
            body =>
            {
                var results = body.GetProperty("results");
                Assert.Equal(1, results.GetArrayLength());
                Assert.Equal("q1", results[0].GetProperty("questionId").GetString());
                Assert.Equal(new[] { "q1" }, ReadStrings(body.GetProperty("missedQuestionIds")));
            });

        await AssertNormalizedAsync(
            """[{"questionId":"q2","selectedOptionIndex":1,"correctOptionIndex":1,"correct":true,"explanation":null}]""",
            body =>
            {
                var results = body.GetProperty("results");
                Assert.Equal(1, results.GetArrayLength());
                Assert.Equal(string.Empty, results[0].GetProperty("explanation").GetString());
                Assert.Equal(0, body.GetProperty("missedQuestionIds").GetArrayLength());
            });

        await AssertNormalizedAsync(
            """[{"questionId":"q1","selectedOptionIndex":-2,"correctOptionIndex":99,"correct":false,"explanation":"E"}]""",
            body =>
            {
                var results = body.GetProperty("results");
                Assert.Equal(1, results.GetArrayLength());
                Assert.Equal(-2, results[0].GetProperty("selectedOptionIndex").GetInt32());
                Assert.Equal(99, results[0].GetProperty("correctOptionIndex").GetInt32());
                Assert.False(results[0].GetProperty("correct").GetBoolean());
                Assert.Equal(new[] { "q1" }, ReadStrings(body.GetProperty("missedQuestionIds")));
            });

        await AssertNormalizedAsync(
            """[{"questionId":"q1","selectedOptionIndex":0,"correctOptionIndex":0,"correct":false,"explanation":"E"},{"questionId":"q2","selectedOptionIndex":1,"correctOptionIndex":1,"correct":true,"explanation":"E"},{"questionId":"q1","selectedOptionIndex":0,"correctOptionIndex":0,"correct":false,"explanation":"E"}]""",
            body =>
            {
                Assert.Equal(3, body.GetProperty("results").GetArrayLength());
                Assert.Equal(new[] { "q1" }, ReadStrings(body.GetProperty("missedQuestionIds")));
            });

        await AssertNormalizedAsync(
            """[{"questionId":"q2","selectedOptionIndex":0,"correctOptionIndex":1,"correct":false,"explanation":"E"}]""",
            body =>
            {
                var results = body.GetProperty("results");
                Assert.Equal(1, results.GetArrayLength());
                Assert.Equal("q2", results[0].GetProperty("questionId").GetString());
                Assert.Equal(new[] { "q2" }, ReadStrings(body.GetProperty("missedQuestionIds")));
            });

        foreach (var scalarJson in new[] { "\"broken\"", "1", "{}", "null" })
        {
            await AssertNormalizedAsync(scalarJson, body =>
            {
                Assert.Equal(0, body.GetProperty("results").GetArrayLength());
                Assert.Equal(0, body.GetProperty("missedQuestionIds").GetArrayLength());
            });
        }

        var missingLesson = await client.GetAsync($"/api/v1/study-lessons/{Guid.NewGuid()}/quiz-attempts", Ct);
        Assert.Equal(HttpStatusCode.NotFound, missingLesson.StatusCode);
        Assert.Equal(
            "STUDY_LESSON_NOT_FOUND",
            (await ApiClient.ReadJson(missingLesson)).GetProperty("code").GetString());

        using (var anonymous = host.CreateClient())
        {
            var denied = await anonymous.GetAsync($"/api/v1/study-lessons/{lessonId}/quiz-attempts", Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
    }

    [Fact]
    public async Task Quiz_check_and_history_are_user_scoped()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: "quiz-isolation-a@example.test");
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: "quiz-isolation-b@example.test");

        string competencyKey;
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.AsNoTracking()
                .SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var versionId = await db.CareerProfileVersions.AsNoTracking()
                .Where(row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber)
                .Select(row => row.Id)
                .SingleAsync(Ct);
            competencyKey = await db.ProfileCompetencies.AsNoTracking()
                .Where(row => row.CareerProfileVersionId == versionId)
                .OrderBy(row => row.SortOrder)
                .Select(row => row.Competency.CompetencyKey)
                .FirstAsync(Ct);
        }

        var (_, lessonA) = await CreateGeneratedQuizLessonAsync(clientA, tokenA, ai, competencyKey);

        var checkA = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, $"/api/v1/study-lessons/{lessonA}/quiz-checks", tokenA,
            new { questionId = "q1", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.OK, checkA.StatusCode);

        var attemptAResponse = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, $"/api/v1/study-lessons/{lessonA}/quiz-attempts", tokenA,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 0 },
                    new { questionId = "q2", selectedOptionIndex = 0 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, attemptAResponse.StatusCode);
        var attemptAId = (await ApiClient.ReadJson(attemptAResponse)).GetProperty("id").GetGuid();

        var checkB = await ApiClient.SendAsync(
            clientB, HttpMethod.Post, $"/api/v1/study-lessons/{lessonA}/quiz-checks", tokenB,
            new { questionId = "q1", selectedOptionIndex = 0 });
        Assert.Equal(HttpStatusCode.NotFound, checkB.StatusCode);
        Assert.Equal(
            "STUDY_LESSON_NOT_FOUND",
            (await ApiClient.ReadJson(checkB)).GetProperty("code").GetString());

        var historyB = await clientB.GetAsync($"/api/v1/study-lessons/{lessonA}/quiz-attempts", Ct);
        Assert.Equal(HttpStatusCode.NotFound, historyB.StatusCode);
        Assert.Equal(
            "STUDY_LESSON_NOT_FOUND",
            (await ApiClient.ReadJson(historyB)).GetProperty("code").GetString());

        var attemptBRead = await clientB.GetAsync($"/api/v1/study-quiz-attempts/{attemptAId}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, attemptBRead.StatusCode);
        Assert.Equal(
            "STUDY_QUIZ_ATTEMPT_NOT_FOUND",
            (await ApiClient.ReadJson(attemptBRead)).GetProperty("code").GetString());

        var (_, lessonB) = await CreateGeneratedQuizLessonAsync(clientB, tokenB, ai, competencyKey);
        var ownAttempt = await ApiClient.SendAsync(
            clientB, HttpMethod.Post, $"/api/v1/study-lessons/{lessonB}/quiz-attempts", tokenB,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 0 },
                    new { questionId = "q2", selectedOptionIndex = 1 },
                },
            });
        Assert.Equal(HttpStatusCode.Created, ownAttempt.StatusCode);
        var ownAttemptId = (await ApiClient.ReadJson(ownAttempt)).GetProperty("id").GetGuid();

        var ownHistory = await ApiClient.ReadJson(
            await clientB.GetAsync($"/api/v1/study-lessons/{lessonB}/quiz-attempts", Ct));
        Assert.Equal(1, ownHistory.GetArrayLength());
        Assert.Equal(ownAttemptId, ownHistory[0].GetProperty("id").GetGuid());
        Assert.NotEqual(attemptAId, ownHistory[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Quiz_attempt_submission_rejects_duplicate_extra_and_incomplete_answers()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (_, lessonId) = await SeedQuizLessonAsync();

        var duplicate = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 0 },
                    new { questionId = "q1", selectedOptionIndex = 1 },
                },
            });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.True((await ApiClient.ReadJson(duplicate)).GetProperty("errors").TryGetProperty("answers", out _));

        var extra = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new
            {
                answers = new[]
                {
                    new { questionId = "q1", selectedOptionIndex = 0 },
                    new { questionId = "q2", selectedOptionIndex = 1 },
                    new { questionId = "q3", selectedOptionIndex = 0 },
                },
            });
        Assert.Equal(HttpStatusCode.BadRequest, extra.StatusCode);
        Assert.True((await ApiClient.ReadJson(extra)).GetProperty("errors").TryGetProperty("answers", out _));

        var incomplete = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new { answers = new[] { new { questionId = "q1", selectedOptionIndex = 0 } } });
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        Assert.True((await ApiClient.ReadJson(incomplete)).GetProperty("errors").TryGetProperty("answers", out _));

        await using var db = factory.CreateDbContext();
        Assert.Equal(0, await db.StudyQuizAttempts.CountAsync(Ct));
    }

    [Fact]
    public async Task Lesson_generation_options_normalize_style_trim_focus_and_record_prompt_version()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (workspaceId, resourceId, _) = await SeedGenerationWorkspaceAsync();
        RespondWithValidLesson(ai, resourceId);
        var path = $"/api/v1/study-workspaces/{workspaceId}/lessons/generate";

        int skillAssessmentsBefore;
        int learningPlanBefore;
        await using (var db = factory.CreateDbContext())
        {
            skillAssessmentsBefore = await db.SkillAssessments.CountAsync(Ct);
            learningPlanBefore = await db.LearningPlanItems.CountAsync(Ct);
        }

        var baseline = await client.SendAsync(NewRequest(HttpMethod.Post, path, token), Ct);
        Assert.Equal(HttpStatusCode.Created, baseline.StatusCode);
        var baselineBody = await ApiClient.ReadJson(baseline);
        Assert.Equal("study-lesson-5", baselineBody.GetProperty("promptVersion").GetString());
        var baselineCall = ai.Calls[0];
        Assert.DoesNotContain("Requested lesson style", baselineCall.UserContent);
        var baselineLessonId = baselineBody.GetProperty("id").GetGuid();
        string baselineHash;
        await using (var db = factory.CreateDbContext())
        {
            baselineHash = (await db.StudyLessons.AsNoTracking().SingleAsync(row => row.Id == baselineLessonId, Ct)).InputHash;
        }
        Assert.Equal(Sha256Hex(baselineCall.UserContent), baselineHash);

        var cases = new (string Style, string NormalizedStyle, string Instruction, string? Focus, string? FocusLine)[]
        {
            ("simpler", "simpler", "short concrete sentences and plain definitions", null, null),
            ("deeper", "deeper", "why the ideas matter and the trade-offs", null, null),
            ("more-examples", "more-examples", "worked or standard-library examples", null, null),
            ("shorter", "shorter", "concise summary and essential detail", null, null),
            ("deeper", "deeper", "why the ideas matter and the trade-offs", "  retries  ", "Focus: retries"),
            ("  SIMPLER  ", "simpler", "short concrete sentences and plain definitions", null, null),
            ("More-Examples", "more-examples", "worked or standard-library examples", null, null),
        };

        foreach (var item in cases)
        {
            var body = JsonSerializer.Serialize(new { style = item.Style, focus = item.Focus });
            var response = await SendBodyAsync(client, HttpMethod.Post, path, token, JsonContent(body));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var lesson = await ApiClient.ReadJson(response);
            var lessonId = lesson.GetProperty("id").GetGuid();
            Assert.Equal("study-lesson-5", lesson.GetProperty("promptVersion").GetString());
            Assert.Equal(resourceId, lesson.GetProperty("primaryResourceId").GetGuid());
            Assert.Equal("Queue guide", lesson.GetProperty("primaryResourceTitle").GetString());
            var citation = Assert.Single(lesson.GetProperty("citations").EnumerateArray());
            Assert.Equal("resource", citation.GetProperty("kind").GetString());
            Assert.Equal(resourceId.ToString("D"), citation.GetProperty("sourceId").GetString());
            Assert.Equal("Queue guide", citation.GetProperty("label").GetString());
            var quiz = lesson.GetProperty("quiz");
            Assert.Equal(2, quiz.GetArrayLength());
            Assert.Equal(
                ["Duplicates", "No delivery", "Exactly once"],
                quiz[0].GetProperty("options").EnumerateArray().Select(option => option.GetString()).ToArray());
            Assert.Equal(
                ["Session id", "Timestamp", "Idempotency key"],
                quiz[1].GetProperty("options").EnumerateArray().Select(option => option.GetString()).ToArray());
            Assert.False(quiz[0].TryGetProperty("correctOptionIndex", out _));
            Assert.False(quiz[0].TryGetProperty("explanation", out _));

            var call = ai.Calls[^1];
            Assert.Contains($"Requested lesson style: {item.NormalizedStyle}.", call.UserContent);
            Assert.Contains(item.Instruction, call.UserContent);
            if (!string.Equals(item.Style, item.NormalizedStyle, StringComparison.Ordinal))
            {
                Assert.DoesNotContain(item.Style.Trim(), call.UserContent);
            }
            var focusLines = call.UserContent.ReplaceLineEndings("\n").Split('\n')
                .Where(line => line.StartsWith("Focus:", StringComparison.Ordinal))
                .ToList();
            if (item.FocusLine is null)
            {
                Assert.Empty(focusLines);
            }
            else
            {
                Assert.Equal(item.FocusLine, Assert.Single(focusLines));
            }

            await using var db = factory.CreateDbContext();
            var stored = await db.StudyLessons.AsNoTracking().SingleAsync(row => row.Id == lessonId, Ct);
            Assert.Equal("study-lesson-5", stored.PromptVersion);
            Assert.Equal(Sha256Hex(call.UserContent), stored.InputHash);
            Assert.NotEqual(baselineHash, stored.InputHash);
        }

        var expectedCalls = cases.Length + 1;
        Assert.Equal(expectedCalls, ai.CallCount);
        await using (var db = factory.CreateDbContext())
        {
            foreach (var call in ai.Calls)
            {
                Assert.True(await db.AiUsageLedger.AsNoTracking().AnyAsync(row => row.OperationId == $"{call.OperationId}#1", Ct));
            }
            Assert.Equal(skillAssessmentsBefore, await db.SkillAssessments.CountAsync(Ct));
            Assert.Equal(learningPlanBefore, await db.LearningPlanItems.CountAsync(Ct));
        }

        var reference = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/reference-docs/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, reference.StatusCode);
        Assert.Equal("study-reference-2", (await ApiClient.ReadJson(reference)).GetProperty("promptVersion").GetString());
    }

    [Fact]
    public async Task Lesson_generation_without_options_keeps_standard_prompt_for_bodyless_and_null_bodies()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (workspaceId, resourceId, _) = await SeedGenerationWorkspaceAsync();
        RespondWithValidLesson(ai, resourceId);
        var path = $"/api/v1/study-workspaces/{workspaceId}/lessons/generate";

        var responses = new List<HttpResponseMessage>
        {
            await ApiClient.SendAsync(client, HttpMethod.Post, path, token, null),
            await SendBodyAsync(client, HttpMethod.Post, path, token, new ByteArrayContent([])),
            await SendBodyAsync(client, HttpMethod.Post, path, token, JsonContent("{}")),
            await SendBodyAsync(client, HttpMethod.Post, path, token, JsonContent("null")),
        };

        for (var index = 0; index < responses.Count; index++)
        {
            var response = responses[index];
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var lesson = await ApiClient.ReadJson(response);
            Assert.Equal("study-lesson-5", lesson.GetProperty("promptVersion").GetString());
            Assert.Equal(index + 1, lesson.GetProperty("lessonNumber").GetInt32());
        }

        Assert.Equal(4, ai.CallCount);
        for (var index = 0; index < responses.Count; index++)
        {
            var call = ai.Calls[index];
            Assert.DoesNotContain("Requested lesson style", call.UserContent);
            Assert.DoesNotContain("Requested focus", call.UserContent);
            Assert.DoesNotContain("Focus:", call.UserContent);
        }
    }

    [Fact]
    public async Task Lesson_generation_option_validation_precedes_lookup_and_rejects_invalid_values()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var seededAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var (workspaceId, resourceId, updatedAt) = await SeedGenerationWorkspaceAsync(seededAt);
        RespondWithValidLesson(ai, resourceId);
        var path = $"/api/v1/study-workspaces/{workspaceId}/lessons/generate";

        var wrongContentType = await SendBodyAsync(
            client, HttpMethod.Post, path, token,
            new StringContent("{\"style\":\"simpler\"}", Encoding.UTF8, "text/plain"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongContentType.StatusCode);
        var missingContentType = await SendBodyAsync(
            client, HttpMethod.Post, path, token,
            new ByteArrayContent(Encoding.UTF8.GetBytes("{\"style\":\"simpler\"}")));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, missingContentType.StatusCode);

        var invalidStyle = await SendBodyAsync(client, HttpMethod.Post, path, token, JsonContent("{\"style\":\"ultra\"}"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidStyle.StatusCode);
        Assert.Equal(
            "Choose a lesson style.",
            (await ApiClient.ReadJson(invalidStyle)).GetProperty("errors").GetProperty("style")[0].GetString());

        var longFocus = new string('a', 201);
        var overlongFocus = await SendBodyAsync(
            client, HttpMethod.Post, path, token, JsonContent($"{{\"focus\":\"{longFocus}\"}}"));
        Assert.Equal(HttpStatusCode.BadRequest, overlongFocus.StatusCode);
        Assert.Equal(
            "Keep the focus to 200 characters or fewer.",
            (await ApiClient.ReadJson(overlongFocus)).GetProperty("errors").GetProperty("focus")[0].GetString());

        var bothInvalid = await SendBodyAsync(
            client, HttpMethod.Post, path, token,
            JsonContent($"{{\"style\":\"ultra\",\"focus\":\"{longFocus}\"}}"));
        Assert.Equal(HttpStatusCode.BadRequest, bothInvalid.StatusCode);
        var bothErrors = (await ApiClient.ReadJson(bothInvalid)).GetProperty("errors");
        Assert.Equal("Choose a lesson style.", bothErrors.GetProperty("style")[0].GetString());
        Assert.Equal("Keep the focus to 200 characters or fewer.", bothErrors.GetProperty("focus")[0].GetString());

        var nonStringStyle = await SendBodyAsync(client, HttpMethod.Post, path, token, JsonContent("{\"style\":123}"));
        Assert.Equal(HttpStatusCode.BadRequest, nonStringStyle.StatusCode);
        var nonStringFocus = await SendBodyAsync(client, HttpMethod.Post, path, token, JsonContent("{\"focus\":[]}"));
        Assert.Equal(HttpStatusCode.BadRequest, nonStringFocus.StatusCode);
        var malformed = await SendBodyAsync(client, HttpMethod.Post, path, token, JsonContent("{\"style\":"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);

        var unknownWorkspace = await SendBodyAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{Guid.NewGuid()}/lessons/generate", token,
            JsonContent("{\"style\":\"ultra\"}"));
        Assert.Equal(HttpStatusCode.BadRequest, unknownWorkspace.StatusCode);
        Assert.True((await ApiClient.ReadJson(unknownWorkspace)).GetProperty("errors").TryGetProperty("style", out _));

        Guid noResourceWorkspaceId;
        await using (var db = factory.CreateDbContext())
        {
            var workspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "No resources",
                MissionMarkdown = "Mission",
                NotesMarkdown = "",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.StudyWorkspaces.Add(workspace);
            await db.SaveChangesAsync(Ct);
            noResourceWorkspaceId = workspace.Id;
        }
        var noResources = await SendBodyAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{noResourceWorkspaceId}/lessons/generate", token,
            JsonContent("{\"style\":\"ultra\"}"));
        Assert.Equal(HttpStatusCode.BadRequest, noResources.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_version = '2026-12-10' ", Ct);
        }
        var outdatedConsent = await SendBodyAsync(
            client, HttpMethod.Post, path, token, JsonContent("{\"style\":\"ultra\"}"));
        Assert.Equal(HttpStatusCode.BadRequest, outdatedConsent.StatusCode);

        Assert.Equal(0, ai.CallCount);
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(0, await db.StudyLessons.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            var stored = await db.StudyWorkspaces.AsNoTracking().SingleAsync(row => row.Id == workspaceId, Ct);
            Assert.Equal(updatedAt, stored.UpdatedAt);
            Assert.False(await db.AiUsageLedger.AnyAsync(
                row => row.OperationId.StartsWith($"study-lesson:{workspaceId}:gen:"), Ct));
        }
    }

    [Fact]
    public async Task Workspace_rename_trims_topic_preserves_children_and_validates_input()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var seededAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var (workspaceId, resourceId, _) = await SeedGenerationWorkspaceAsync(seededAt);
        Guid lessonId;
        Guid referenceId;
        Guid recordId;
        await using (var db = factory.CreateDbContext())
        {
            var lesson = new StudyLesson
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspaceId,
                LessonNumber = 1,
                Title = "Existing lesson",
                MissionTie = "Existing tie",
                OneWin = "Existing win",
                BodyMarkdown = "Existing body.",
                PrimaryResourceId = resourceId,
                Citations = "[]",
                FollowUpReminder = "Existing reminder.",
                Quiz = "[]",
                PromptVersion = "study-lesson-3",
                ModelId = "test-reasoning",
                InputHash = new string('a', 64),
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            var reference = new StudyReferenceDoc
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspaceId,
                Title = "Existing reference",
                BodyMarkdown = "Existing reference body.",
                Citations = "[]",
                PromptVersion = "study-reference-2",
                ModelId = "test-reasoning",
                InputHash = new string('b', 64),
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            var record = new StudyLearningRecord
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspaceId,
                Title = "Existing record",
                BodyMarkdown = "Existing record body.",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.StudyLessons.Add(lesson);
            db.StudyReferenceDocs.Add(reference);
            db.StudyLearningRecords.Add(record);
            await db.SaveChangesAsync(Ct);
            lessonId = lesson.Id;
            referenceId = reference.Id;
            recordId = record.Id;
        }

        var renamePath = $"/api/v1/study-workspaces/{workspaceId}";
        var rename = await ApiClient.SendAsync(
            client, HttpMethod.Put, renamePath, token,
            new
            {
                topic = "  Reliable messaging  ",
                missionMarkdown = "Mission v2",
                notesMarkdown = "Notes v2",
            });
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        var renamed = await ApiClient.ReadJson(rename);
        Assert.Equal("Reliable messaging", renamed.GetProperty("topic").GetString());
        Assert.Equal("Mission v2", renamed.GetProperty("missionMarkdown").GetString());
        Assert.Equal("Notes v2", renamed.GetProperty("notesMarkdown").GetString());
        Assert.Equal(1, renamed.GetProperty("resources").GetArrayLength());
        Assert.Equal(1, renamed.GetProperty("lessons").GetArrayLength());
        Assert.Equal(1, renamed.GetProperty("referenceDocs").GetArrayLength());
        Assert.Equal(1, renamed.GetProperty("learningRecords").GetArrayLength());
        Assert.True(renamed.GetProperty("updatedAt").GetDateTimeOffset() > seededAt);

        DateTimeOffset storedUpdatedAt;
        await using (var db = factory.CreateDbContext())
        {
            var stored = await db.StudyWorkspaces.AsNoTracking().SingleAsync(row => row.Id == workspaceId, Ct);
            Assert.Equal("Reliable messaging", stored.Topic);
            Assert.Equal("Mission v2", stored.MissionMarkdown);
            Assert.Equal("Notes v2", stored.NotesMarkdown);
            storedUpdatedAt = stored.UpdatedAt;
            Assert.True(storedUpdatedAt > seededAt);
            Assert.True(await db.StudyResources.AnyAsync(
                row => row.Id == resourceId && row.StudyWorkspaceId == workspaceId, Ct));
            Assert.True(await db.StudyLessons.AnyAsync(
                row => row.Id == lessonId && row.StudyWorkspaceId == workspaceId && row.Title == "Existing lesson", Ct));
            Assert.True(await db.StudyReferenceDocs.AnyAsync(
                row => row.Id == referenceId && row.StudyWorkspaceId == workspaceId && row.Title == "Existing reference", Ct));
            Assert.True(await db.StudyLearningRecords.AnyAsync(
                row => row.Id == recordId && row.StudyWorkspaceId == workspaceId && row.Title == "Existing record", Ct));
        }

        var blank = await ApiClient.SendAsync(
            client, HttpMethod.Put, renamePath, token,
            new { topic = "   ", missionMarkdown = "Should not persist", notesMarkdown = "Should not persist" });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(
            "Enter a topic.",
            (await ApiClient.ReadJson(blank)).GetProperty("errors").GetProperty("topic")[0].GetString());

        var longTopic = await ApiClient.SendAsync(
            client, HttpMethod.Put, renamePath, token,
            new
            {
                topic = new string('t', 201),
                missionMarkdown = "Should not persist",
                notesMarkdown = "Should not persist",
            });
        Assert.Equal(HttpStatusCode.BadRequest, longTopic.StatusCode);
        Assert.Equal(
            "Keep this to 200 characters or fewer.",
            (await ApiClient.ReadJson(longTopic)).GetProperty("errors").GetProperty("topic")[0].GetString());

        await using (var db = factory.CreateDbContext())
        {
            var stored = await db.StudyWorkspaces.AsNoTracking().SingleAsync(row => row.Id == workspaceId, Ct);
            Assert.Equal("Reliable messaging", stored.Topic);
            Assert.Equal("Mission v2", stored.MissionMarkdown);
            Assert.Equal("Notes v2", stored.NotesMarkdown);
            Assert.Equal(storedUpdatedAt, stored.UpdatedAt);
            Assert.Equal(1, await db.StudyResources.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            Assert.Equal(1, await db.StudyLessons.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            Assert.Equal(1, await db.StudyReferenceDocs.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            Assert.Equal(1, await db.StudyLearningRecords.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
        }

        var unknown = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"/api/v1/study-workspaces/{Guid.NewGuid()}", token,
            new { topic = "Nope", missionMarkdown = "", notesMarkdown = "" });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            "STUDY_WORKSPACE_NOT_FOUND",
            (await ApiClient.ReadJson(unknown)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Workspace_delete_cascades_every_study_child_table()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var create = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new { topic = "Cascade workspace" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var workspaceId = (await ApiClient.ReadJson(create)).GetProperty("id").GetGuid();

        var addResource = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/resources", token,
            new
            {
                kind = "knowledge",
                title = "Queue guide",
                url = "https://example.com/queues",
                notes = "At-least-once delivery.",
            });
        Assert.Equal(HttpStatusCode.Created, addResource.StatusCode);
        var resourceId = (await ApiClient.ReadJson(addResource)).GetProperty("id").GetGuid();

        RespondWithValidLesson(ai, resourceId);
        var lessonResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, lessonResponse.StatusCode);
        var lessonBody = await ApiClient.ReadJson(lessonResponse);
        var lessonId = lessonBody.GetProperty("id").GetGuid();
        var answers = lessonBody.GetProperty("quiz").EnumerateArray()
            .Select(question => new { questionId = question.GetProperty("id").GetString()!, selectedOptionIndex = 0 })
            .ToArray();

        var referenceResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/reference-docs/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, referenceResponse.StatusCode);
        var referenceId = (await ApiClient.ReadJson(referenceResponse)).GetProperty("id").GetGuid();

        var recordResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/learning-records", token,
            new { title = "Takeaway", bodyMarkdown = "Idempotency matters." });
        Assert.Equal(HttpStatusCode.Created, recordResponse.StatusCode);
        var recordId = (await ApiClient.ReadJson(recordResponse)).GetProperty("id").GetGuid();

        var attemptResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-lessons/{lessonId}/quiz-attempts", token,
            new { answers });
        Assert.Equal(HttpStatusCode.Created, attemptResponse.StatusCode);

        int skillAssessmentsBefore;
        int learningPlanBefore;
        List<Guid> workspaceLessonIds;
        await using (var db = factory.CreateDbContext())
        {
            skillAssessmentsBefore = await db.SkillAssessments.CountAsync(Ct);
            learningPlanBefore = await db.LearningPlanItems.CountAsync(Ct);
            Assert.Equal(1, await db.StudyWorkspaces.CountAsync(row => row.Id == workspaceId, Ct));
            Assert.Equal(1, await db.StudyResources.CountAsync(row => row.Id == resourceId, Ct));
            Assert.Equal(1, await db.StudyLessons.CountAsync(row => row.Id == lessonId, Ct));
            Assert.Equal(1, await db.StudyReferenceDocs.CountAsync(row => row.Id == referenceId, Ct));
            Assert.Equal(1, await db.StudyLearningRecords.CountAsync(row => row.Id == recordId, Ct));
            workspaceLessonIds = await db.StudyLessons.AsNoTracking()
                .Where(row => row.StudyWorkspaceId == workspaceId)
                .Select(row => row.Id)
                .ToListAsync(Ct);
            Assert.Equal([lessonId], workspaceLessonIds);
            Assert.Equal(
                1,
                await db.StudyQuizAttempts.CountAsync(
                    row => workspaceLessonIds.Contains(row.StudyLessonId), Ct));
        }

        var delete = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}", token), Ct);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            Assert.False(await db.StudyWorkspaces.AnyAsync(row => row.Id == workspaceId, Ct));
            Assert.Equal(0, await db.StudyResources.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            Assert.Equal(0, await db.StudyLessons.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            Assert.Equal(0, await db.StudyReferenceDocs.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            Assert.Equal(0, await db.StudyLearningRecords.CountAsync(row => row.StudyWorkspaceId == workspaceId, Ct));
            Assert.Equal(
                0,
                await db.StudyQuizAttempts.CountAsync(
                    row => workspaceLessonIds.Contains(row.StudyLessonId), Ct));
            Assert.Equal(skillAssessmentsBefore, await db.SkillAssessments.CountAsync(Ct));
            Assert.Equal(learningPlanBefore, await db.LearningPlanItems.CountAsync(Ct));
        }

        var deleteAgain = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}", token), Ct);
        Assert.Equal(HttpStatusCode.NotFound, deleteAgain.StatusCode);
        Assert.Equal(
            "STUDY_WORKSPACE_NOT_FOUND",
            (await ApiClient.ReadJson(deleteAgain)).GetProperty("code").GetString());
        var deleteUnknown = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{Guid.NewGuid()}", token), Ct);
        Assert.Equal(HttpStatusCode.NotFound, deleteUnknown.StatusCode);
        Assert.Equal(
            "STUDY_WORKSPACE_NOT_FOUND",
            (await ApiClient.ReadJson(deleteUnknown)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Study_workspace_generation_rename_delete_are_isolated_between_users()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: $"study-{Guid.NewGuid():N}-a@example.test");
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: $"study-{Guid.NewGuid():N}-b@example.test");
        var consentA = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, "/api/v1/settings/consent", tokenA,
            new { version = "2026-12-22-grounded-explainer" });
        Assert.Equal(HttpStatusCode.NoContent, consentA.StatusCode);

        var createA = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, "/api/v1/study-workspaces", tokenA,
            new { topic = "A private workspace", missionMarkdown = "A mission", notesMarkdown = "A notes" });
        Assert.Equal(HttpStatusCode.Created, createA.StatusCode);
        var workspaceA = (await ApiClient.ReadJson(createA)).GetProperty("id").GetGuid();

        var addResourceA = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceA}/resources", tokenA,
            new { kind = "knowledge", title = "A queue guide", url = "https://example.com/a", notes = "A notes." });
        Assert.Equal(HttpStatusCode.Created, addResourceA.StatusCode);
        var resourceA = (await ApiClient.ReadJson(addResourceA)).GetProperty("id").GetGuid();

        RespondWithValidLesson(ai, resourceA);
        var lessonA = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceA}/lessons/generate", tokenA, null);
        Assert.Equal(HttpStatusCode.Created, lessonA.StatusCode);
        var lessonAId = (await ApiClient.ReadJson(lessonA)).GetProperty("id").GetGuid();
        var referenceA = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceA}/reference-docs/generate", tokenA, null);
        Assert.Equal(HttpStatusCode.Created, referenceA.StatusCode);
        var recordA = await ApiClient.SendAsync(
            clientA, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceA}/learning-records", tokenA,
            new { title = "A record", bodyMarkdown = "A takeaway." });
        Assert.Equal(HttpStatusCode.Created, recordA.StatusCode);

        var callsAfterASetup = ai.CallCount;
        var aBeforeResponse = await clientA.GetAsync($"/api/v1/study-workspaces/{workspaceA}", Ct);
        Assert.Equal(HttpStatusCode.OK, aBeforeResponse.StatusCode);
        var aBefore = await ApiClient.ReadJson(aBeforeResponse);

        var getB = await clientB.GetAsync($"/api/v1/study-workspaces/{workspaceA}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, getB.StatusCode);
        Assert.Equal(
            "STUDY_WORKSPACE_NOT_FOUND",
            (await ApiClient.ReadJson(getB)).GetProperty("code").GetString());

        var renameB = await ApiClient.SendAsync(
            clientB, HttpMethod.Put, $"/api/v1/study-workspaces/{workspaceA}", tokenB,
            new { topic = "Hijacked", missionMarkdown = "Hijacked", notesMarkdown = "Hijacked" });
        Assert.Equal(HttpStatusCode.NotFound, renameB.StatusCode);
        Assert.Equal(
            "STUDY_WORKSPACE_NOT_FOUND",
            (await ApiClient.ReadJson(renameB)).GetProperty("code").GetString());

        var generateB = await ApiClient.SendAsync(
            clientB, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceA}/lessons/generate", tokenB, null);
        Assert.Equal(HttpStatusCode.NotFound, generateB.StatusCode);
        Assert.Equal(
            "STUDY_WORKSPACE_NOT_FOUND",
            (await ApiClient.ReadJson(generateB)).GetProperty("code").GetString());

        var deleteB = await ApiClient.SendAsync(
            clientB, HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceA}", tokenB, null);
        Assert.Equal(HttpStatusCode.NotFound, deleteB.StatusCode);
        Assert.Equal(
            "STUDY_WORKSPACE_NOT_FOUND",
            (await ApiClient.ReadJson(deleteB)).GetProperty("code").GetString());
        Assert.Equal(callsAfterASetup, ai.CallCount);

        var aAfter = await ApiClient.ReadJson(
            await clientA.GetAsync($"/api/v1/study-workspaces/{workspaceA}", Ct));
        Assert.Equal(aBefore.GetProperty("topic").GetString(), aAfter.GetProperty("topic").GetString());
        Assert.Equal(aBefore.GetProperty("missionMarkdown").GetString(), aAfter.GetProperty("missionMarkdown").GetString());
        Assert.Equal(aBefore.GetProperty("notesMarkdown").GetString(), aAfter.GetProperty("notesMarkdown").GetString());
        Assert.Equal(
            aBefore.GetProperty("resources").GetArrayLength(),
            aAfter.GetProperty("resources").GetArrayLength());
        Assert.Equal(
            aBefore.GetProperty("lessons").GetArrayLength(),
            aAfter.GetProperty("lessons").GetArrayLength());
        Assert.Equal(
            aBefore.GetProperty("referenceDocs").GetArrayLength(),
            aAfter.GetProperty("referenceDocs").GetArrayLength());
        Assert.Equal(
            aBefore.GetProperty("learningRecords").GetArrayLength(),
            aAfter.GetProperty("learningRecords").GetArrayLength());
        Assert.Equal(
            aBefore.GetProperty("updatedAt").GetDateTimeOffset(),
            aAfter.GetProperty("updatedAt").GetDateTimeOffset());

        var createB = await ApiClient.SendAsync(
            clientB, HttpMethod.Post, "/api/v1/study-workspaces", tokenB,
            new { topic = "B workspace" });
        Assert.Equal(HttpStatusCode.Created, createB.StatusCode);
        var workspaceB = (await ApiClient.ReadJson(createB)).GetProperty("id").GetGuid();
        var renameOwnB = await ApiClient.SendAsync(
            clientB, HttpMethod.Put, $"/api/v1/study-workspaces/{workspaceB}", tokenB,
            new { topic = "B renamed", missionMarkdown = "B mission", notesMarkdown = "B notes" });
        Assert.Equal(HttpStatusCode.OK, renameOwnB.StatusCode);
        Assert.Equal("B renamed", (await ApiClient.ReadJson(renameOwnB)).GetProperty("topic").GetString());
        var deleteOwnB = await clientB.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceB}", tokenB), Ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteOwnB.StatusCode);

        Assert.Equal(0, (await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/study-workspaces", Ct))).GetArrayLength());
        var listA = await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/study-workspaces", Ct));
        var summarizedA = Assert.Single(listA.EnumerateArray());
        Assert.Equal(workspaceA, summarizedA.GetProperty("id").GetGuid());

        var aFinalResponse = await clientA.GetAsync($"/api/v1/study-workspaces/{workspaceA}", Ct);
        Assert.Equal(HttpStatusCode.OK, aFinalResponse.StatusCode);
        var aFinal = await ApiClient.ReadJson(aFinalResponse);
        Assert.Equal("A private workspace", aFinal.GetProperty("topic").GetString());
        Assert.Equal(1, aFinal.GetProperty("resources").GetArrayLength());
        Assert.Equal(1, aFinal.GetProperty("lessons").GetArrayLength());
        Assert.Equal(1, aFinal.GetProperty("referenceDocs").GetArrayLength());
        Assert.Equal(1, aFinal.GetProperty("learningRecords").GetArrayLength());
        Assert.Contains(
            aFinal.GetProperty("lessons").EnumerateArray(),
            lesson => lesson.GetProperty("id").GetGuid() == lessonAId);
    }

    [Fact]
    public async Task Study_write_endpoints_require_authentication_and_antiforgery()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var create = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new { topic = "Auth workspace" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var workspaceId = (await ApiClient.ReadJson(create)).GetProperty("id").GetGuid();
        var generatePath = $"/api/v1/study-workspaces/{workspaceId}/lessons/generate";
        var renamePath = $"/api/v1/study-workspaces/{workspaceId}";

        using (var anonymous = host.CreateClient())
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await ApiClient.SendAsync(anonymous, HttpMethod.Post, generatePath, null, null)).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await ApiClient.SendAsync(
                    anonymous, HttpMethod.Put, renamePath, null,
                    new { topic = "Hijacked", missionMarkdown = "", notesMarkdown = "" })).StatusCode);
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await ApiClient.SendAsync(anonymous, HttpMethod.Delete, renamePath, null, null)).StatusCode);
        }

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ApiClient.SendAsync(client, HttpMethod.Post, generatePath, null, null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ApiClient.SendAsync(
                client, HttpMethod.Put, renamePath, null,
                new { topic = "Hijacked", missionMarkdown = "", notesMarkdown = "" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ApiClient.SendAsync(client, HttpMethod.Delete, renamePath, null, null)).StatusCode);

        var after = await ApiClient.ReadJson(await client.GetAsync(renamePath, Ct));
        Assert.Equal("Auth workspace", after.GetProperty("topic").GetString());
    }

    [Fact]
    public async Task Previous_ai_consent_is_outdated_and_blocks_generation_while_voice_stays_current()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (workspaceId, resourceId, _) = await SeedGenerationWorkspaceAsync();
        RespondWithValidLesson(ai, resourceId);

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-19-user-keys',
                    ai_consent_withdrawn_at = NULL, voice_consent_at = now(),
                    voice_consent_version = '2026-12-19-user-keys', voice_consent_withdrawn_at = NULL;
                """,
                Ct);
        }

        var settings = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings", Ct));
        Assert.Equal("outdated", settings.GetProperty("aiConsent").GetProperty("state").GetString());
        Assert.Equal("current", settings.GetProperty("voiceConsent").GetProperty("state").GetString());
        Assert.Equal("2026-12-19-user-keys", settings.GetProperty("voiceConsent").GetProperty("currentVersion").GetString());

        var bootstrap = await ApiClient.ReadJson(await client.GetAsync("/api/v1/bootstrap", Ct));
        Assert.Equal("outdated", bootstrap.GetProperty("aiConsentState").GetString());
        Assert.Equal("2026-12-22-grounded-explainer", bootstrap.GetProperty("consentVersion").GetString());
        Assert.Equal("current", bootstrap.GetProperty("voiceConsentState").GetString());
        Assert.Equal("2026-12-19-user-keys", bootstrap.GetProperty("voiceConsentVersion").GetString());

        var generate = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Forbidden, generate.StatusCode);
        Assert.Equal("CONSENT_REQUIRED", (await ApiClient.ReadJson(generate)).GetProperty("code").GetString());
        Assert.Equal(0, ai.CallCount);

        var workspaceResponse = await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct);
        Assert.Equal(HttpStatusCode.OK, workspaceResponse.StatusCode);
        var workspace = await ApiClient.ReadJson(workspaceResponse);
        Assert.Equal("Queue delivery", workspace.GetProperty("topic").GetString());

        await using (var db = factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET voice_consent_at = NULL, voice_consent_version = NULL, voice_consent_withdrawn_at = NULL",
                Ct);
        }
    }

    [Fact]
    public async Task Legacy_and_malformed_explain_back_lessons_read_safely()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var seededAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var workspaceId = Guid.NewGuid();
        var lessonIds = new Guid[5];
        await using (var db = factory.CreateDbContext())
        {
            var workspace = new StudyWorkspace
            {
                Id = workspaceId,
                Topic = "Queues",
                MissionMarkdown = "Mission",
                NotesMarkdown = "",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            var resource = new StudyResource
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = workspace.Id,
                Kind = "knowledge",
                Title = "Queue guide",
                Notes = "Notes",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.StudyWorkspaces.Add(workspace);
            db.StudyResources.Add(resource);
            for (var index = 0; index < lessonIds.Length; index++)
            {
                lessonIds[index] = Guid.NewGuid();
                db.StudyLessons.Add(new StudyLesson
                {
                    Id = lessonIds[index],
                    StudyWorkspaceId = workspace.Id,
                    LessonNumber = index + 1,
                    Title = $"Lesson {index + 1}",
                    MissionTie = "Tie",
                    OneWin = "Win",
                    BodyMarkdown = "Body",
                    Citations = "[]",
                    FollowUpReminder = "Review tomorrow.",
                    Quiz = "[]",
                    PromptVersion = "study-lesson-3",
                    ModelId = "test-reasoning",
                    InputHash = new string('d', 64),
                    CreatedAt = seededAt,
                    UpdatedAt = seededAt,
                });
            }

            await db.SaveChangesAsync(Ct);
            await db.Database.ExecuteSqlRawAsync(
                """
                UPDATE study_lessons SET explain_back = {0}::jsonb WHERE id = {1};
                UPDATE study_lessons SET explain_back = {2}::jsonb WHERE id = {3};
                UPDATE study_lessons SET explain_back = {4}::jsonb WHERE id = {5};
                UPDATE study_lessons SET explain_back = {6}::jsonb WHERE id = {7};
                """,
                [
                    "{}", lessonIds[1],
                    "null", lessonIds[2],
                    """[null,{"id":"x","prompt":"","keyPoints":null,"citations":[null]}]""", lessonIds[3],
                    """[{"id":" e1 ","prompt":" P ","keyPoints":["A","B"],"modelAnswer":" M ","citations":[null]}]""", lessonIds[4],
                ],
                Ct);
        }

        for (var index = 0; index < 4; index++)
        {
            var response = await client.GetAsync($"/api/v1/study-lessons/{lessonIds[index]}", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal(0, body.GetProperty("explainBack").GetArrayLength());
            Assert.Equal("study-lesson-3", body.GetProperty("promptVersion").GetString());
            Assert.Equal($"Lesson {index + 1}", body.GetProperty("title").GetString());
            Assert.Equal(0, body.GetProperty("quiz").GetArrayLength());
        }

        var sanitizedResponse = await client.GetAsync($"/api/v1/study-lessons/{lessonIds[4]}", Ct);
        Assert.Equal(HttpStatusCode.OK, sanitizedResponse.StatusCode);
        var sanitizedBody = await ApiClient.ReadJson(sanitizedResponse);
        var sanitizedPrompt = Assert.Single(sanitizedBody.GetProperty("explainBack").EnumerateArray());
        Assert.Equal("e1", sanitizedPrompt.GetProperty("id").GetString());
        Assert.Equal("P", sanitizedPrompt.GetProperty("prompt").GetString());
        Assert.Equal("M", sanitizedPrompt.GetProperty("modelAnswer").GetString());
        Assert.Equal(
            ["A", "B"],
            sanitizedPrompt.GetProperty("keyPoints").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Empty(sanitizedPrompt.GetProperty("citations").EnumerateArray());

        var workspaceResponse = await client.GetAsync($"/api/v1/study-workspaces/{workspaceId}", Ct);
        Assert.Equal(HttpStatusCode.OK, workspaceResponse.StatusCode);
        var workspaceBody = await ApiClient.ReadJson(workspaceResponse);
        var workspaceLessons = workspaceBody.GetProperty("lessons").EnumerateArray().ToList();
        Assert.Equal(5, workspaceLessons.Count);
        Assert.All(
            workspaceLessons.Take(4),
            lesson => Assert.Equal(0, lesson.GetProperty("explainBack").GetArrayLength()));
        Assert.Equal(
            "P",
            Assert.Single(workspaceLessons[4].GetProperty("explainBack").EnumerateArray()).GetProperty("prompt").GetString());
    }

    [Fact]
    public async Task Explain_back_lesson_exports_stored_json_string_and_is_removed()
    {
        var ai = new FakeAiProvider { ModelId = "test-reasoning" };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (workspaceId, resourceId, _) = await SeedGenerationWorkspaceAsync();
        RespondWithValidLesson(ai, resourceId);

        var generate = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, generate.StatusCode);

        var exportResponse = await client.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportResponse.StatusCode);
        var exportBody = await ApiClient.ReadJson(exportResponse);
        var exportedWorkspace = exportBody.GetProperty("studyWorkspaces")
            .EnumerateArray()
            .Single(workspace => workspace.GetProperty("id").GetGuid() == workspaceId);
        var exportedLesson = Assert.Single(exportedWorkspace.GetProperty("lessons").EnumerateArray());
        var explainBackValue = exportedLesson.GetProperty("explainBack");
        Assert.Equal(JsonValueKind.String, explainBackValue.ValueKind);
        var storedJson = explainBackValue.GetString();
        Assert.Contains("Explain how retries can create duplicates.", storedJson, StringComparison.Ordinal);
        var exportedPrompts = JsonSerializer.Deserialize<List<StoredStudyExplainBackPrompt>>(
            storedJson!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var exportedPrompt = Assert.Single(exportedPrompts);
        Assert.Equal("e1", exportedPrompt.Id);
        Assert.Equal(resourceId.ToString("D"), Assert.Single(exportedPrompt.Citations).SourceId);

        var delete = await client.SendAsync(
            NewRequest(HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}", token), Ct);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var afterDelete = await ApiClient.ReadJson(await client.GetAsync("/api/v1/account/export", Ct));
        Assert.Empty(afterDelete.GetProperty("studyWorkspaces").EnumerateArray());
        await using var check = factory.CreateDbContext();
        Assert.Equal(0, await check.StudyLessons.CountAsync(Ct));
    }

    private async Task<(Guid WorkspaceId, Guid ResourceId, DateTimeOffset UpdatedAt)> SeedGenerationWorkspaceAsync(
        DateTimeOffset? updatedAt = null)
    {
        await using var db = factory.CreateDbContext();
        var now = updatedAt ?? DateTimeOffset.UtcNow;
        var workspace = new StudyWorkspace
        {
            Id = Guid.NewGuid(),
            Topic = "Queue delivery",
            MissionMarkdown = "Lead reliable messaging.",
            NotesMarkdown = "Revisit retries.",
            CreatedAt = now,
            UpdatedAt = now,
        };
        var resource = new StudyResource
        {
            Id = Guid.NewGuid(),
            StudyWorkspaceId = workspace.Id,
            Kind = "knowledge",
            Title = "Queue guide",
            Url = "https://example.com/queues",
            Notes = "At-least-once delivery allows duplicates. Use idempotency keys.",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.StudyWorkspaces.Add(workspace);
        db.StudyResources.Add(resource);
        await db.SaveChangesAsync(Ct);
        return (workspace.Id, resource.Id, now);
    }

    private static void RespondWithValidLesson(FakeAiProvider ai, Guid resourceId)
    {
        ai.Respond = request => request.OperationId.StartsWith("study-lesson:", StringComparison.Ordinal)
            ? new StudyLessonModel(
                "Delivery semantics",
                "Ties delivery guarantees to reliable messaging.",
                "Explain one duplicate scenario.",
                "## Lesson\nUse idempotency keys.",
                resourceId.ToString("D"),
                [new StudyCitationModel(resourceId.ToString("D"))],
                "Review idempotency tomorrow.",
                [
                    new StudyQuizQuestionModel(
                        "What does at-least-once allow?", ["Duplicates", "No delivery", "Exactly once"], 0, "Retries can duplicate."),
                    new StudyQuizQuestionModel(
                        "Which key prevents duplicate effects?", ["Timestamp", "Idempotency key", "Session id"], 0, "Idempotency keys deduplicate."),
                ],
                ExplainBackFixture(resourceId))
            : new StudyReferenceModel(
                "Queue reference",
                "## Reference\n- At-least-once delivery",
                [new StudyCitationModel(resourceId.ToString("D"))]);
    }

    private static IReadOnlyList<StudyExplainBackPromptModel> ExplainBackFixture(Guid? sourceId = null) =>
    [
        new StudyExplainBackPromptModel(
            "Explain how retries can create duplicates.",
            ["Retries can send a message again.", "Idempotency keys prevent duplicate effects."],
            "The broker can retry a delivery, so one message can arrive twice. Use an idempotency key to stop duplicate effects.",
            sourceId is { } id ? [new StudyCitationModel(id.ToString("D"))] : null),
    ];

    private static StringContent JsonContent(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<HttpResponseMessage> SendBodyAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string token,
        HttpContent? content)
    {
        using var request = NewRequest(method, path, token);
        request.Content = content;
        return await client.SendAsync(request, Ct);
    }

    private static string Sha256Hex(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static string RationaleQuizJson() => JsonSerializer.Serialize(new[]
    {
        new StoredStudyQuizQuestion(
            "q1",
            "What does at-least-once mean?",
            ["Possible duplicates", "Never delivered", "Exactly once"],
            0,
            "It can retry deliveries.",
            ["Retries can repeat a message.", "Delivery still happens.", "Duplicates stay possible."]),
        new StoredStudyQuizQuestion(
            "q2", "Name the retry pattern.", ["No retry", "Exponential backoff", "Always fail"], 1, "Backoff spaces retries."),
    });

    private static string LegacyQuizJson() => JsonSerializer.Serialize(new[]
    {
        new StoredStudyQuizQuestion(
            "q1", "What does at-least-once mean?", ["Possible duplicates", "Never delivered", "Exactly once"], 0, "It can retry deliveries."),
        new StoredStudyQuizQuestion(
            "q2", "Name the retry pattern.", ["No retry", "Exponential backoff", "Always fail"], 1, "Backoff spaces retries."),
    });

    private async Task<(Guid WorkspaceId, Guid LessonId)> SeedQuizLessonAsync(string? quizJson = null)
    {
        await using var db = factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var workspace = new StudyWorkspace
        {
            Id = Guid.NewGuid(),
            Topic = "Queues",
            MissionMarkdown = "Mission",
            NotesMarkdown = "",
            CreatedAt = now,
            UpdatedAt = now,
        };
        var lesson = new StudyLesson
        {
            Id = Guid.NewGuid(),
            StudyWorkspaceId = workspace.Id,
            LessonNumber = 1,
            Title = "Delivery semantics",
            MissionTie = "Tie",
            OneWin = "Win",
            BodyMarkdown = "Body",
            Citations = "[]",
            FollowUpReminder = "Review tomorrow.",
            Quiz = quizJson ?? JsonSerializer.Serialize(new[]
            {
                new StoredStudyQuizQuestion(
                    "q1", "What does at-least-once mean?", ["Possible duplicates", "Never delivered", "Exactly once"], 0, "It can retry deliveries."),
                new StoredStudyQuizQuestion(
                    "q2", "Name the retry pattern.", ["No retry", "Exponential backoff", "Always fail"], 1, "Backoff spaces retries."),
            }),
            PromptVersion = "study-lesson-1",
            ModelId = "test-reasoning",
            InputHash = new string('b', 64),
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.StudyWorkspaces.Add(workspace);
        db.StudyLessons.Add(lesson);
        await db.SaveChangesAsync(Ct);
        return (workspace.Id, lesson.Id);
    }

    private async Task<(Guid WorkspaceId, Guid LessonId)> CreateGeneratedQuizLessonAsync(
        HttpClient client,
        string token,
        FakeAiProvider ai,
        string competencyKey)
    {
        var profileSelection = await ApiClient.SendAsync(
            client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
            new { profileKeys = new[] { "dotnet-backend-engineer" }, primaryProfileKey = "dotnet-backend-engineer" });
        Assert.Equal(HttpStatusCode.OK, profileSelection.StatusCode);

        var consent = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/settings/consent", token,
            new { version = "2026-12-22-grounded-explainer" });
        Assert.Equal(HttpStatusCode.NoContent, consent.StatusCode);

        var create = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/study-workspaces", token,
            new { careerProfileKey = "dotnet-backend-engineer", competencyKey });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var workspace = await ApiClient.ReadJson(create);
        var workspaceId = workspace.GetProperty("id").GetGuid();
        var primaryResourceId = workspace.GetProperty("resources")[0].GetProperty("id").GetGuid();

        ai.Respond = _ => new StudyLessonModel(
            "Competency lesson",
            "Ties the lesson to the selected competency.",
            "Explain one core idea.",
            "## Lesson\nGrounded in the seeded resources.",
            primaryResourceId.ToString("D"),
            [new StudyCitationModel(primaryResourceId.ToString("D"))],
            "Review tomorrow.",
            [
                new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1"),
                new StudyQuizQuestionModel("Q2", ["A", "B", "C"], 1, "E2"),
            ],
            ExplainBackFixture(primaryResourceId));

        var lessonResponse = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.Created, lessonResponse.StatusCode);
        var lessonId = (await ApiClient.ReadJson(lessonResponse)).GetProperty("id").GetGuid();
        return (workspaceId, lessonId);
    }

    private static string[] ReadStrings(JsonElement array) =>
        array.EnumerateArray().Select(item => item.GetString()!).ToArray();

    private static HttpRequestMessage NewRequest(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-CSRF-TOKEN", token);
        return request;
    }
}

