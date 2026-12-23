using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Domain.Deletion;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Study;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Deletion;

[Collection("api")]
public sealed class AllDataDeletionTests(ApiFactory factory) : DeletionTestBase(factory)
{
    [Fact]
    public async Task Delete_all_empties_user_data_and_keeps_integrity_records()
    {
        Guid reservationId = Guid.NewGuid();
        Guid resumeId;
        int skillCount;
        int profileCount;
        await using (var db = Factory.CreateDbContext())
        {
            await SeedReservationAsync(db, reservationId);
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = "top-k-tokens",
                Language = "python",
                CareerProfileKey = "ai-engineer",
                Code = "x = 1",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{}",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            var interview = await SeedInterviewAsync(
                db, InterviewStatuses.Active, reservationEntryId: reservationId);
            var turnId = Guid.NewGuid();
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = interview.Id,
                Sequence = 1,
                Question = "Q",
                CompetencyKey = "c",
                QuestionType = "opening",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            db.InterviewTurnHints.Add(new InterviewTurnHint
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                TurnId = turnId,
                HintId = Guid.NewGuid(),
                Level = 1,
                Text = "A saved hint.",
                PromptVersion = "interview-hint-1",
                ModelId = "test-economy",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            var profileRow = await db.CareerProfiles.SingleAsync(
                row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var skillId = await db.SkillCatalog.AsNoTracking().Select(row => row.Id).FirstAsync(Ct);
            var progressNow = DateTimeOffset.UtcNow;
            db.SkillAssessments.AddRange(
                new SkillAssessment
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profileRow.Id,
                    SkillId = skillId,
                    Source = "manual",
                    Proficiency = "advanced",
                    Explanation = "Manual override.",
                    AssessedAt = progressNow,
                    CreatedAt = progressNow,
                },
                new SkillAssessment
                {
                    Id = Guid.NewGuid(),
                    InterviewId = interview.Id,
                    TurnId = turnId,
                    CareerProfileId = profileRow.Id,
                    SkillId = skillId,
                    CompetencyKey = "c",
                    Source = "ai",
                    Proficiency = "intermediate",
                    Confidence = "medium",
                    Evidence = "Evidence.",
                    AssessedAt = progressNow,
                    CreatedAt = progressNow,
                });
            var recommendationId = Guid.NewGuid();
            db.LearningRecommendations.Add(new LearningRecommendation
            {
                Id = recommendationId,
                CareerProfileId = profileRow.Id,
                CompetencyKey = "c",
                SkillId = skillId,
                DedupeKey = new string('d', 64),
                Title = "Delete me",
                Activity = "Activity.",
                Rationale = "Rationale.",
                RecurrenceCount = 1,
                Status = "active",
                SourceInterviewId = interview.Id,
                LastSourceInterviewId = interview.Id,
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });
            db.LearningRecommendationSources.Add(new LearningRecommendationSource
            {
                RecommendationId = recommendationId,
                InterviewId = interview.Id,
                CreatedAt = progressNow,
            });
            db.LearningPlanItems.Add(new LearningPlanItem
            {
                Id = Guid.NewGuid(),
                CareerProfileId = profileRow.Id,
                CompetencyKey = "c",
                Status = "active",
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });
            var studyWorkspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "Guided study",
                MissionMarkdown = "Mission.",
                NotesMarkdown = "Notes.",
                CareerProfileId = profileRow.Id,
                CompetencyKey = "c",
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            };
            db.StudyWorkspaces.Add(studyWorkspace);
            db.StudyResources.Add(new StudyResource
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = studyWorkspace.Id,
                Kind = "knowledge",
                Title = "Resource",
                Notes = "Notes.",
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });
            db.StudyLessons.Add(new StudyLesson
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = studyWorkspace.Id,
                LessonNumber = 1,
                Title = "Stored lesson",
                MissionTie = "Tie.",
                OneWin = "Win.",
                BodyMarkdown = "Body.",
                Citations = "[]",
                FollowUpReminder = "Reminder.",
                Quiz = "[]",
                ExplainBack = """[{"id":"e1","prompt":"Prompt","keyPoints":["A","B"],"modelAnswer":"Answer","citations":[]}]""",
                PromptVersion = "study-lesson-4",
                ModelId = "test-reasoning",
                InputHash = new string('c', 64),
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });
            await SeedJobDescriptionAsync(db, Hash('a'));
            resumeId = await SeedResumeAsync(db, Hash('b'));
            await SeedCacheAsync(db, "resume", Hash('b'));
            db.DeletionTombstones.Add(new DeletionTombstone
            {
                Id = Guid.NewGuid(),
                EntityType = "interview",
                EntityId = Guid.NewGuid().ToString(),
                DeletedAt = DateTimeOffset.UtcNow,
            });
            db.AuditEvents.Add(new AuditEvent
            {
                Id = Guid.NewGuid(),
                EventType = "auth.sign_in",
                CreatedAt = DateTimeOffset.UtcNow,
            });
            db.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = "test", Xml = "<key/>" });
            db.InterviewDrillProgress.Add(new InterviewDrillProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                DrillId = "ai-rag-retrieval-quality",
                CompetencyKey = "ai.retrieval-search",
                Rating = InterviewDrillRatings.Solid,
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "dotnet-backend-engineer",
                ProfileVersion = 3,
                QuestionId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
                CompetencyKey = "dotnet.csharp-type-system",
                Rating = PrepBankRatings.NeedsPractice,
                AnswerDraft = "Delete this draft.",
                Saved = true,
                RatedAt = progressNow,
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "drill",
                ItemKey = "ai-engineer:ai-rag-retrieval-quality",
                CompletedAt = progressNow,
                NextReviewAt = progressNow.AddDays(2),
            });
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = "ai-llm-mechanics",
                Rating = GlossaryTermRatings.NeedsPractice,
                RatedAt = progressNow,
                Saved = true,
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = Guid.NewGuid(),
                Source = "prep_bank",
                ProfileKey = "dotnet-backend-engineer",
                ProfileVersion = 3,
                SourceItemId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
                CompetencyKey = "dotnet.csharp-type-system",
                CompetencyDisplayName = "C# type system",
                Question = "Question",
                TargetLevel = "junior",
                JudgedLevel = "junior",
                Answer = "Saved answer.",
                AnswerId = Guid.NewGuid(),
                Evaluation =
                    "{\"dimensions\":[{\"key\":\"technical_accuracy\",\"displayName\":\"Technical Accuracy\",\"score\":8,\"assessed\":true,\"evidence\":\"Evidence.\"}],"
                    + "\"strengths\":[],\"weaknesses\":[],\"improvedAnswer\":\"Better.\"}",
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = progressNow,
                CreatedAt = progressNow,
                UpdatedAt = progressNow,
            });

            var profile = await db.DeveloperProfiles.SingleAsync(Ct);
            profile.DisplayName = "Ada";
            profile.CurrentRole = "Engineer";
            profile.YearsExperience = 5;
            profile.DefaultTargetLevel = "mid";

            var settings = await db.AppSettings.SingleAsync(Ct);
            settings.ThemePreference = "dark";
            settings.MonthlyBudgetPhp = 500;
            settings.DefaultDurationMinutes = 45;
            settings.AiConsentAt = DateTimeOffset.UtcNow;
            settings.AiConsentVersion = "2026-12-22-grounded-explainer";
            settings.VoiceConsentAt = DateTimeOffset.UtcNow;
            settings.VoiceConsentVersion = "2026-12-19-user-keys";
            settings.VoiceConsentWithdrawnAt = DateTimeOffset.UtcNow;
            settings.TourSeenAt = DateTimeOffset.UtcNow;
            settings.WhatsNewSeenId = "2026-12-product-tour";
            await db.SaveChangesAsync(Ct);

            skillCount = await db.SkillCatalog.CountAsync(Ct);
            profileCount = await db.CareerProfiles.CountAsync(Ct);
        }

        var resumeObject = Assert.Single(Storage.Objects.Keys);
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.Interviews.AnyAsync(Ct));
        Assert.False(await check.InterviewTurnHints.AnyAsync(Ct));
        Assert.False(await check.InterviewTurns.AnyAsync(Ct));
        Assert.False(await check.SkillAssessments.AnyAsync(Ct));
        Assert.False(await check.LearningRecommendations.AnyAsync(Ct));
        Assert.False(await check.LearningPlanItems.AnyAsync(Ct));
        Assert.False(await check.StudyWorkspaces.AnyAsync(Ct));
        Assert.False(await check.StudyResources.AnyAsync(Ct));
        Assert.False(await check.StudyLessons.AnyAsync(Ct));
        Assert.False(await check.LearningRecommendationSources.AnyAsync(Ct));
        Assert.False(await check.CodingAttempts.AnyAsync(Ct));
        Assert.False(await check.InterviewDrillProgress.AnyAsync(Ct));
        Assert.False(await check.PrepBankProgress.AnyAsync(Ct));
        Assert.False(await check.GlossaryTermProgresses.AnyAsync(Ct));
        Assert.False(await check.AnswerCoachEvaluations.AnyAsync(Ct));
        Assert.False(await check.ReviewCompletions.AnyAsync(Ct));
        Assert.False(await check.JobDescriptions.AnyAsync(Ct));
        Assert.False(await check.JobDescriptionVersions.AnyAsync(Ct));
        Assert.False(await check.Resumes.AnyAsync(row => row.Id == resumeId, Ct));
        Assert.False(await check.ResumeVersions.AnyAsync(Ct));
        Assert.False(await check.DocumentAnalysisCache.AnyAsync(Ct));
        Assert.False(Storage.Objects.ContainsKey(resumeObject));

        var reservation = await check.AiUsageLedger.SingleAsync(entry => entry.Id == reservationId, Ct);
        Assert.Equal("released", reservation.ReservationStatus);

        Assert.True(await check.DeletionTombstones.AnyAsync(tombstone => tombstone.EntityType == "interview", Ct));
        var tombstone = await check.DeletionTombstones.SingleAsync(entry => entry.EntityType == "all", Ct);
        Assert.StartsWith($"deletion-ledger/{tombstone.DeletedAt:yyyy}/{tombstone.DeletedAt:MM}/all/", tombstone.R2LedgerKey);
        using var payload = JsonDocument.Parse(Storage.Objects[tombstone.R2LedgerKey!]);
        Assert.Equal("all", payload.RootElement.GetProperty("entityType").GetString());
        Assert.Equal(tombstone.EntityId, payload.RootElement.GetProperty("entityId").GetString());
        Assert.True(await check.AuditEvents.AnyAsync(entry => entry.EventType == "auth.sign_in", Ct));
        Assert.True(await check.AuditEvents.AnyAsync(entry => entry.EventType == "data.deleted", Ct));

        var emptyProfile = await check.DeveloperProfiles.SingleAsync(Ct);
        Assert.Null(emptyProfile.DisplayName);
        Assert.Null(emptyProfile.CurrentRole);
        Assert.Null(emptyProfile.YearsExperience);
        Assert.Null(emptyProfile.DefaultTargetLevel);

        var resetSettings = await check.AppSettings.SingleAsync(Ct);
        Assert.Equal("system", resetSettings.ThemePreference);
        Assert.Equal(1000m, resetSettings.MonthlyBudgetPhp);
        Assert.Equal(30, resetSettings.DefaultDurationMinutes);
        Assert.Null(resetSettings.AiConsentAt);
        Assert.Null(resetSettings.AiConsentVersion);
        Assert.Null(resetSettings.AiConsentWithdrawnAt);
        Assert.Null(resetSettings.VoiceConsentAt);
        Assert.Null(resetSettings.VoiceConsentVersion);
        Assert.Null(resetSettings.VoiceConsentWithdrawnAt);
        Assert.Null(resetSettings.TourSeenAt);
        Assert.Null(resetSettings.WhatsNewSeenId);

        Assert.Equal(skillCount, await check.SkillCatalog.CountAsync(Ct));
        Assert.Equal(profileCount, await check.CareerProfiles.CountAsync(Ct));
        Assert.True(await check.DataProtectionKeys.AnyAsync(Ct));
    }

    [Fact]
    public async Task Wrong_confirm_is_400_and_writes_nothing()
    {
        Guid interviewId;
        int skillCount;
        await using (var db = Factory.CreateDbContext())
        {
            interviewId = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
            skillCount = await db.SkillCatalog.CountAsync(Ct);
        }

        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        foreach (var body in new object[] { new { confirm = "delete" }, new { } })
        {
            var response = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await ApiClient.ReadJson(response);
            Assert.Equal("CONFIRMATION_REQUIRED", problem.GetProperty("code").GetString());
            Assert.Equal("Type DELETE to confirm.", problem.GetProperty("detail").GetString());
        }

        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Interviews.AnyAsync(row => row.Id == interviewId, Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Empty(Storage.Objects);
        Assert.Equal(skillCount, await check.SkillCatalog.CountAsync(Ct));
    }

    [Fact]
    public async Task Tombstone_write_failure_is_502_and_touches_nothing()
    {
        Guid reservationId = Guid.NewGuid();
        Guid interviewId;
        await using (var db = Factory.CreateDbContext())
        {
            await SeedReservationAsync(db, reservationId);
            interviewId = (await SeedInterviewAsync(
                db, InterviewStatuses.Active, reservationEntryId: reservationId)).Id;
        }

        Storage.FailWrites = true;
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(
            "DELETION_TOMBSTONE_FAILED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Interviews.AnyAsync(row => row.Id == interviewId, Ct));
        Assert.Equal(
            "reserved", (await check.AiUsageLedger.SingleAsync(entry => entry.Id == reservationId, Ct)).ReservationStatus);
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Empty(Storage.Objects);
    }

    [Fact]
    public async Task Object_delete_failure_is_502_and_keeps_rows()
    {
        Guid interviewId;
        await using (var db = Factory.CreateDbContext())
        {
            interviewId = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
            await SeedResumeAsync(db, Hash('a'));
        }

        Storage.FailDeletes = true;
        using var host = Host();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(
            "DELETION_STORAGE_FAILED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        await using var check = Factory.CreateDbContext();
        Assert.True(await check.Interviews.AnyAsync(row => row.Id == interviewId, Ct));
        Assert.True(await check.Resumes.AnyAsync(Ct));
        Assert.False(await check.DeletionTombstones.AnyAsync(Ct));
        Assert.Equal(2, Storage.Objects.Count); // the resume file plus the accepted orphan tombstone
    }
}


