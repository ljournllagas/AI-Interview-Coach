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
            UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-19-user-keys',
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
                    ]);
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
                $"UPDATE app_settings SET ai_consent_version = '2026-12-19-user-keys' ", Ct);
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
                    ]);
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
        Assert.Equal("study-lesson-2", lessonBody.GetProperty("promptVersion").GetString());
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
            var ledger = await db.AiUsageLedger.AsNoTracking()
                .Where(row => row.OperationId.StartsWith(firstCall.OperationId))
                .ToListAsync(Ct);
            Assert.NotEmpty(ledger);
            Assert.Equal(interviewsBefore, await db.Interviews.CountAsync(Ct));
            Assert.Equal(skillAssessmentsBefore, await db.SkillAssessments.CountAsync(Ct));
            Assert.Equal(learningPlanBefore, await db.LearningPlanItems.CountAsync(Ct));
        }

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
            ]);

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
            db.StudyWorkspaces.Add(workspace);
            db.StudyResources.Add(resource);
            await db.SaveChangesAsync(Ct);
            workspaceId = workspace.Id;
            resourceId = resource.Id;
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
            ]);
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
            [new StudyQuizQuestionModel("Q1", ["A", "B", "C"], 0, "E1")]);
        var tooFewQuestions = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/study-workspaces/{workspaceId}/lessons/generate", token, null);
        Assert.Equal(HttpStatusCode.BadGateway, tooFewQuestions.StatusCode);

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
    }

    private static HttpRequestMessage NewRequest(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-CSRF-TOKEN", token);
        return request;
    }
}

