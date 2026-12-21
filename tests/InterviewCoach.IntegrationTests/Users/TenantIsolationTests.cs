using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InterviewCoach.IntegrationTests.Users;

[Collection("api")]
public sealed class TenantIsolationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Second_user_cannot_reach_first_users_documents_interviews_study_progress_selections_or_key()
    {
        var verifier = new FakeGeminiKeyVerifier();
        var ai = new FakeAiProvider
        {
            Respond = _ => new JobDescriptionAnalysis("Backend Engineer", null, "Build APIs.", "mid", [], [], []),
        };
        using var host = factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IGeminiKeyVerifier>();
                services.AddSingleton<IGeminiKeyVerifier>(verifier);
            }));
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: "tenant-isolation-a@example.test");
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: "tenant-isolation-b@example.test");

        await using var globalDb = factory.CreateDbContext();
        var userA = await globalDb.Users.SingleAsync(row => row.Email == "tenant-isolation-a@example.test", Ct);
        var userB = await globalDb.Users.SingleAsync(row => row.Email == "tenant-isolation-b@example.test", Ct);

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientA, HttpMethod.Put, "/api/v1/career-profile-selections", tokenA,
            new { profileKeys = new[] { "dotnet-backend-engineer", "ai-engineer" }, primaryProfileKey = "ai-engineer" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientB, HttpMethod.Put, "/api/v1/career-profile-selections", tokenB,
            new { profileKeys = new[] { "dotnet-backend-engineer" }, primaryProfileKey = "dotnet-backend-engineer" })).StatusCode);
        var selectionsA = await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/career-profile-selections", Ct));
        var selectionsB = await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/career-profile-selections", Ct));
        Assert.Equal(2, selectionsA.GetProperty("profiles").GetArrayLength());
        Assert.Equal("ai-engineer", selectionsA.GetProperty("profiles").EnumerateArray()
            .Single(row => row.GetProperty("isPrimary").GetBoolean()).GetProperty("profileKey").GetString());
        Assert.Equal(1, selectionsB.GetProperty("profiles").GetArrayLength());
        Assert.Equal("dotnet-backend-engineer", selectionsB.GetProperty("profiles")[0].GetProperty("profileKey").GetString());

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientA, HttpMethod.Put, "/api/v1/settings/gemini-key", tokenA,
            new { apiKey = "AIza-tenant-a-secret-1111" })).StatusCode);
        Assert.Equal("active", (await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/settings/gemini-key", Ct))).GetProperty("state").GetString());
        Assert.Equal("missing", (await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/settings/gemini-key", Ct))).GetProperty("state").GetString());
        var bootstrapB = await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/bootstrap", Ct));
        Assert.Equal("missing", bootstrapB.GetProperty("aiAccess").GetProperty("keyState").GetString());
        Assert.Equal(JsonValueKind.Null, bootstrapB.GetProperty("aiAccess").GetProperty("tier").ValueKind);

        const string sharedText = "Identical job text used to prove per-user analysis cache isolation.";
        var createdA = await ApiClient.SendAsync(clientA, HttpMethod.Post, "/api/v1/job-descriptions", tokenA, new { text = sharedText });
        var createdB = await ApiClient.SendAsync(clientB, HttpMethod.Post, "/api/v1/job-descriptions", tokenB, new { text = sharedText });
        Assert.Equal(HttpStatusCode.Created, createdA.StatusCode);
        Assert.Equal(HttpStatusCode.Created, createdB.StatusCode);
        var documentA = await ApiClient.ReadJson(createdA);
        var documentB = await ApiClient.ReadJson(createdB);
        var jobA = documentA.GetProperty("id").GetGuid();
        var jobB = documentB.GetProperty("id").GetGuid();
        Assert.NotEqual(jobA, jobB);
        Assert.Equal("completed", documentA.GetProperty("latestVersion").GetProperty("analysisStatus").GetString());
        Assert.Equal("completed", documentB.GetProperty("latestVersion").GetProperty("analysisStatus").GetString());
        Assert.Equal(1, (await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/job-descriptions", Ct))).GetArrayLength());
        Assert.Equal(1, (await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/job-descriptions", Ct))).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/job-descriptions/{jobA}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Put, $"/api/v1/job-descriptions/{jobA}", tokenB,
            new { title = "Taken over" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Delete, $"/api/v1/job-descriptions/{jobA}", tokenB,
            new { confirm = "DELETE" })).StatusCode);

        var study = await ApiClient.SendAsync(clientA, HttpMethod.Post, "/api/v1/study-workspaces", tokenA,
            new { topic = "A private study workspace" });
        Assert.Equal(HttpStatusCode.Created, study.StatusCode);
        var studyId = (await ApiClient.ReadJson(study)).GetProperty("id").GetGuid();
        var studyBefore = await ApiClient.ReadJson(await clientA.GetAsync($"/api/v1/study-workspaces/{studyId}", Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/study-workspaces/{studyId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Put, $"/api/v1/study-workspaces/{studyId}", tokenB,
            new { topic = "Hijacked" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Post, $"/api/v1/study-workspaces/{studyId}/lessons/generate", tokenB, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Delete, $"/api/v1/study-workspaces/{studyId}", tokenB, null)).StatusCode);
        var studyAfterResponse = await clientA.GetAsync($"/api/v1/study-workspaces/{studyId}", Ct);
        Assert.Equal(HttpStatusCode.OK, studyAfterResponse.StatusCode);
        var studyAfter = await ApiClient.ReadJson(studyAfterResponse);
        Assert.Equal(studyBefore.GetProperty("topic").GetString(), studyAfter.GetProperty("topic").GetString());
        Assert.Equal(studyBefore.GetProperty("resources").GetArrayLength(), studyAfter.GetProperty("resources").GetArrayLength());
        Assert.Equal(studyBefore.GetProperty("lessons").GetArrayLength(), studyAfter.GetProperty("lessons").GetArrayLength());
        Assert.Equal(0, (await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/study-workspaces", Ct))).GetArrayLength());

        var skillsA = await ApiClient.ReadJson(await clientA.GetAsync(
            "/api/v1/progress/skills?careerProfileKey=dotnet-backend-engineer", Ct));
        var skillId = skillsA.GetProperty("skills")[0].GetProperty("id").GetGuid();
        var manual = await ApiClient.SendAsync(clientA, HttpMethod.Put,
            $"/api/v1/progress/skills/{skillId}/manual-level", tokenA, new
            {
                careerProfileKey = "dotnet-backend-engineer",
                proficiency = "advanced",
                explanation = "A private manual assessment.",
            });
        Assert.Equal(HttpStatusCode.OK, manual.StatusCode);
        var skillsAfterA = await ApiClient.ReadJson(await clientA.GetAsync(
            "/api/v1/progress/skills?careerProfileKey=dotnet-backend-engineer", Ct));
        var skillsAfterB = await ApiClient.ReadJson(await clientB.GetAsync(
            "/api/v1/progress/skills?careerProfileKey=dotnet-backend-engineer", Ct));
        Assert.Contains(skillsAfterA.GetProperty("skills").EnumerateArray(), skill =>
            skill.GetProperty("id").GetGuid() == skillId
            && skill.GetProperty("proficiency").GetString() == "advanced"
            && skill.GetProperty("manualExplanation").GetString() == "A private manual assessment.");
        Assert.Contains(skillsAfterB.GetProperty("skills").EnumerateArray(), skill =>
            skill.GetProperty("id").GetGuid() == skillId
            && skill.GetProperty("proficiency").ValueKind == JsonValueKind.Null
            && skill.GetProperty("manualExplanation").ValueKind == JsonValueKind.Null);

        var interviewId = await SeedReadyInterviewAsync(userA.Id);
        var interviewsA = await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/interviews", Ct));
        Assert.Equal(1, interviewsA.GetArrayLength());
        Assert.Equal(interviewId, interviewsA[0].GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync($"/api/v1/interviews/{interviewId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync($"/api/v1/interviews/{interviewId}/transcript", Ct)).StatusCode);

        Assert.Equal(0, (await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/interviews", Ct))).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/interviews/{interviewId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/interviews/{interviewId}/transcript", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/interviews/{interviewId}/report", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Post,
            $"/api/v1/interviews/{interviewId}/pause", tokenB, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Delete,
            $"/api/v1/interviews/{interviewId}", tokenB, null)).StatusCode);
        var hintText = "Tenant A private learning hint.";
        await SeedTurnWithHintAsync(userA.Id, interviewId, hintText);
        var transcriptA = await ApiClient.ReadJson(
            await clientA.GetAsync($"/api/v1/interviews/{interviewId}/transcript", Ct));
        Assert.Contains(
            transcriptA.GetProperty("turns")[0].GetProperty("hints").EnumerateArray(),
            hint => hint.GetProperty("text").GetString() == hintText);
        var exportWithHintA = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Contains(hintText, await exportWithHintA.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        var exportWithHintB = await clientB.GetAsync("/api/v1/account/export", Ct);
        Assert.DoesNotContain(hintText, await exportWithHintB.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        _ = userB;
    }

    private async Task SeedTurnWithHintAsync(Guid userId, Guid interviewId, string hintText)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var now = DateTimeOffset.UtcNow;
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = 1,
            Question = "Question?",
            CompetencyKey = "c",
            QuestionType = "concept",
            CreatedAt = now,
        };
        db.InterviewTurns.Add(turn);
        db.InterviewTurnHints.Add(new InterviewTurnHint
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            TurnId = turn.Id,
            HintId = Guid.NewGuid(),
            Level = 1,
            Text = hintText,
            PromptVersion = "interview-hint-1",
            ModelId = "test-economy",
            CreatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<Guid> SeedReadyInterviewAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
        var version = await db.CareerProfileVersions.FirstAsync(
            row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber, Ct);
        var now = DateTimeOffset.UtcNow;
        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = InterviewStatuses.Ready,
            CareerProfileKey = profile.ProfileKey,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = version.Id,
            ProfileVersionNumber = version.VersionNumber,
            RubricVersion = version.RubricVersion,
            Mode = InterviewModes.Interview,
            Channel = InterviewChannels.Text,
            TargetLevel = InterviewTargetLevels.Mid,
            StartingLevel = InterviewTargetLevels.Mid,
            TargetRoleTitle = "Engineer",
            DurationLimitMinutes = 30,
            Plan = "{}",
            LastCheckpointAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Interviews.Add(interview);
        await db.SaveChangesAsync(Ct);
        return interview.Id;
    }
}
