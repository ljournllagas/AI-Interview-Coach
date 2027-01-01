using System.Net;
using InterviewCoach.Api.Testing;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Content;
using InterviewCoach.Domain.Deletion;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.KnowledgeChecks;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Domain.Projects;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class TestResetEndpointTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM practice_drills;
            DELETE FROM study_workspaces;
            DELETE FROM interview_drill_progress;
            DELETE FROM interview_drill_drafts;
            DELETE FROM prep_bank_progress;
            DELETE FROM project_progress_items;
            DELETE FROM glossary_term_progress;
            DELETE FROM answer_coach_evaluations;
            DELETE FROM answer_coach_attempts;
            DELETE FROM review_completions;
            DELETE FROM content_reports;
            DELETE FROM prep_briefs;
            DELETE FROM skill_assessments;
            DELETE FROM coding_attempts;
            DELETE FROM learning_recommendation_sources;
            DELETE FROM learning_recommendations;
            DELETE FROM learning_plan_items;
            DELETE FROM interview_turn_hints;
            DELETE FROM interviews;
            DELETE FROM job_descriptions;
            DELETE FROM resumes;
            DELETE FROM document_analysis_cache;
            DELETE FROM deletion_tombstones;
            DELETE FROM audit_events;
            DELETE FROM ai_usage_ledger;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Coding_passes_are_seeded_for_the_signed_in_user_only_with_the_test_reset()
    {
        const string path = "/api/v1/test/coding-passes";
        using var host = factory.WithConfig(
            ("TestStorage:Enabled", "true"),
            ("TestReset:Enabled", "true"));
        var email = $"seed-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var keys = new[] { "top-k-tokens" };

        var seeded = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, new { challengeKeys = keys });
        Assert.Equal(HttpStatusCode.NoContent, seeded.StatusCode);
        var unknown = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, new { challengeKeys = new[] { "no-such" } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        var attempt = await db.CodingAttempts.IgnoreQueryFilters().SingleAsync(row => row.UserId == userId, Ct);
        Assert.Equal(("top-k-tokens", "ai-engineer", "python", "passed"),
            (attempt.ChallengeKey, attempt.CareerProfileKey, attempt.Language, attempt.Status));

        using var plain = factory.WithConfig();
        var (other, otherToken) = await ApiClient.SignedInAsync(plain, email: $"seed-{Guid.NewGuid():N}@example.test");
        var off = await ApiClient.SendAsync(other, HttpMethod.Post, path, otherToken, new { challengeKeys = keys });
        Assert.Equal(HttpStatusCode.NotFound, off.StatusCode);
    }

    [Fact]
    public async Task Reset_returns_204_twice_and_clears_mutable_state()
    {
        using var host = factory.WithConfig(
            ("TestStorage:Enabled", "true"),
            ("TestReset:Enabled", "true"));
        var storage = host.Services.GetRequiredService<InMemoryTestDocumentStorage>();
        const string objectKey = "resumes/11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222.pdf";
        await storage.WriteAsync(objectKey, [1, 2, 3], "application/pdf", Ct);

        var seededAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        int skillCount;
        int careerProfileCount;
        int careerProfileVersionCount;
        int competencyCount;
        int profileCompetencyCount;
        int competencySkillCount;
        int dataProtectionCount;

        await using (var db = factory.CreateDbContext())
        {
            var profileRow = await db.CareerProfiles.SingleAsync(
                row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            var version = await db.CareerProfileVersions
                .FirstAsync(row => row.CareerProfileId == profileRow.Id, Ct);
            var skillId = await db.SkillCatalog.AsNoTracking().Select(row => row.Id).FirstAsync(Ct);

            var job = new JobDescription
            {
                Id = Guid.NewGuid(),
                Title = "Engineer",
                Status = "active",
                LatestVersionNumber = 1,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.JobDescriptions.Add(job);
            var jobVersion = new JobDescriptionVersion
            {
                Id = Guid.NewGuid(),
                JobDescriptionId = job.Id,
                VersionNumber = 1,
                RawText = "text",
                AnalysisStatus = AnalysisStatuses.Completed,
                TextHash = new string('a', 64),
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.JobDescriptionVersions.Add(jobVersion);

            var resume = new Resume
            {
                Id = Guid.NewGuid(),
                DisplayName = "cv",
                Status = "active",
                LatestVersionNumber = 1,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.Resumes.Add(resume);
            db.ResumeVersions.Add(new ResumeVersion
            {
                Id = Guid.NewGuid(),
                ResumeId = resume.Id,
                R2ObjectKey = objectKey,
                VersionNumber = 1,
                OriginalFileName = "cv.pdf",
                ContentType = "application/pdf",
                FileSizeBytes = 3,
                FileHash = new string('b', 64),
                ExtractionStatus = "completed",
                AnalysisStatus = AnalysisStatuses.Completed,
                TextHash = new string('c', 64),
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });

            var interview = new Interview
            {
                Id = Guid.NewGuid(),
                Status = InterviewStatuses.Active,
                CareerProfileKey = profileRow.ProfileKey,
                CareerProfileId = profileRow.Id,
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
                LastCheckpointAt = seededAt,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.Interviews.Add(interview);
            var turnId = Guid.NewGuid();
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = interview.Id,
                Sequence = 1,
                Question = "Q",
                CompetencyKey = "c",
                QuestionType = "opening",
                CreatedAt = seededAt,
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
                CreatedAt = seededAt,
            });
            db.ScoreChecks.Add(new ScoreCheck
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                TurnId = turnId,
                Reason = "other",
                FirstScores = "{}",
                SecondScores = "{}",
                FirstModelId = "test-economy",
                FirstPromptVersion = "prompt",
                Agreement = "not_comparable",
                ModelId = "test-economy",
                PromptVersion = "prompt",
                CreatedAt = seededAt,
            });
            db.ContentReports.Add(new ContentReport
            {
                Id = Guid.NewGuid(),
                ContentType = "glossary_term",
                ContentId = "term",
                Reason = "wrong",
                CreatedAt = seededAt,
            });

            var briefId = Guid.NewGuid();
            db.PrepBriefs.Add(new PrepBrief
            {
                Id = briefId,
                JobDescriptionVersionId = jobVersion.Id,
                CareerProfileId = profileRow.Id,
                InputHash = new string('d', 64),
                PromptVersion = "prep-brief-4",
                ModelId = "test-reasoning",
                Content = """{"summary":"Temp.","requirements":[],"gaps":[],"likelyQuestions":[],"studyActions":[]}""",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.PracticeDrills.Add(new PracticeDrill
            {
                Id = Guid.NewGuid(),
                SourcePrepBriefId = briefId,
                SourceQuestionIndex = 0,
                CareerProfileId = profileRow.Id,
                CareerProfileVersionId = version.Id,
                Question = "Explain caching.",
                CompetencyKey = "prep-brief",
                QuestionType = "technical",
                TargetLevel = InterviewTargetLevels.AiAssessed,
                JudgedLevel = InterviewTargetLevels.Mid,
                Status = PracticeDrillStatuses.Ready,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.SkillAssessments.Add(new SkillAssessment
            {
                Id = Guid.NewGuid(),
                CareerProfileId = profileRow.Id,
                SkillId = skillId,
                Source = "manual",
                Proficiency = "advanced",
                Explanation = "Manual override.",
                AssessedAt = seededAt,
                CreatedAt = seededAt,
            });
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
                CreatedAt = seededAt,
            });
            db.InterviewDrillProgress.Add(new InterviewDrillProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                DrillId = "ai-rag-retrieval-quality",
                CompetencyKey = "ai.retrieval-search",
                Rating = InterviewDrillRatings.Solid,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.InterviewDrillDrafts.Add(new InterviewDrillDraft
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                DrillId = "ai-rag-retrieval-quality",
                AnswerDraft = "Seeded draft.",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.ProjectProgressItems.Add(new ProjectProgressItem
            {
                Id = Guid.NewGuid(),
                ProjectKey = "dotnet-loan-desk",
                ItemId = "s1-1",
                Kind = ProjectProgressItem.Check,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.Certificates.Add(new Certificate
            {
                Id = Guid.NewGuid(),
                CareerProfileKey = "ai-engineer",
                HolderName = "Ada",
                Code = "AAAA-BBBB-CCCC-DDDD",
                RulesVersion = 1,
                IssuedAt = seededAt,
            });
            db.KnowledgeCheckAttempts.Add(new KnowledgeCheckAttempt
            {
                Id = Guid.NewGuid(),
                CareerProfileKey = "ai-engineer",
                StartedAt = seededAt,
            });
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "dotnet-backend-engineer",
                ProfileVersion = 3,
                QuestionId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
                CompetencyKey = "dotnet.csharp-type-system",
                Rating = PrepBankRatings.NeedsPractice,
                AnswerDraft = "Saved practice draft.",
                Saved = true,
                RatedAt = seededAt,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "learning_plan",
                ItemKey = Guid.NewGuid().ToString("D"),
                CompletedAt = seededAt,
                NextReviewAt = seededAt.AddDays(1),
            });
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "coding_attempt",
                ItemKey = "dotnet-backend-engineer:distinct-in-order",
                CompletedAt = seededAt,
                NextReviewAt = seededAt.AddDays(2),
            });
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "practice_drill",
                ItemKey = Guid.NewGuid().ToString("D").ToLowerInvariant(),
                CompletedAt = seededAt,
                NextReviewAt = seededAt.AddDays(2),
            });
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = "ai-llm-mechanics",
                Rating = GlossaryTermRatings.NeedsPractice,
                RatedAt = seededAt,
                Saved = true,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.AnswerCoachEvaluations.Add(SeedAnswerCoachEvaluation(seededAt));
            db.AnswerCoachAttempts.Add(new AnswerCoachAttempt
            {
                Source = "prep_bank",
                ProfileKey = "dotnet-backend-engineer",
                SourceItemId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
                ProfileVersion = 3,
                TargetLevel = "junior",
                JudgedLevel = "junior",
                Answer = "Saved answer.",
                Evaluation = "{}",
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = seededAt,
            });

            var recommendationId = Guid.NewGuid();
            db.LearningRecommendations.Add(new LearningRecommendation
            {
                Id = recommendationId,
                CareerProfileId = profileRow.Id,
                CompetencyKey = "c",
                SkillId = skillId,
                DedupeKey = new string('e', 64),
                Title = "Delete me",
                Activity = "Activity.",
                Rationale = "Rationale.",
                RecurrenceCount = 1,
                Status = "active",
                SourceInterviewId = interview.Id,
                LastSourceInterviewId = interview.Id,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.LearningRecommendationSources.Add(new LearningRecommendationSource
            {
                RecommendationId = recommendationId,
                InterviewId = interview.Id,
                CreatedAt = seededAt,
            });
            db.LearningPlanItems.Add(new LearningPlanItem
            {
                Id = Guid.NewGuid(),
                CareerProfileId = profileRow.Id,
                CompetencyKey = "dotnet.async-concurrency",
                Status = "active",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            var studyWorkspace = new StudyWorkspace
            {
                Id = Guid.NewGuid(),
                Topic = "Guided study",
                MissionMarkdown = "Mission.",
                NotesMarkdown = "Notes.",
                CareerProfileId = profileRow.Id,
                CompetencyKey = "dotnet.async-concurrency",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            };
            db.StudyWorkspaces.Add(studyWorkspace);
            db.StudyResources.Add(new StudyResource
            {
                Id = Guid.NewGuid(),
                StudyWorkspaceId = studyWorkspace.Id,
                Kind = "knowledge",
                Title = "Resource",
                Notes = "Notes.",
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            var studyLessonId = Guid.NewGuid();
            db.StudyLessons.Add(new StudyLesson
            {
                Id = studyLessonId,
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
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.StudyExplainBackAttempts.Add(new StudyExplainBackAttempt
            {
                Id = Guid.NewGuid(),
                StudyLessonId = studyLessonId,
                PromptId = "e1",
                Explanation = "Saved attempt.",
                CheckedKeyPoints = "[0]",
                CheckedCount = 1,
                KeyPointCount = 2,
                CreatedAt = seededAt,
            });
            db.DocumentAnalysisCache.Add(new DocumentAnalysisCacheEntry
            {
                Id = Guid.NewGuid(),
                Kind = "resume",
                TextHash = new string('c', 64),
                ParserVersion = "parser",
                PromptVersion = "prompt",
                ModelId = "test-economy",
                Analysis = "{}",
                Edited = false,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            db.DeletionTombstones.Add(new DeletionTombstone
            {
                Id = Guid.NewGuid(),
                EntityType = "interview",
                EntityId = Guid.NewGuid().ToString(),
                DeletedAt = seededAt,
            });
            db.AuditEvents.Add(new AuditEvent
            {
                Id = Guid.NewGuid(),
                EventType = "auth.sign_in",
                CreatedAt = seededAt,
            });
            db.DataProtectionKeys.Add(new DataProtectionKey
            {
                FriendlyName = "test-reset",
                Xml = "<key/>",
            });

            var profile = await db.DeveloperProfiles.SingleAsync(Ct);
            profile.DisplayName = "Ada";
            profile.CurrentRole = "Engineer";
            profile.YearsExperience = 5;
            profile.DefaultTargetLevel = "mid";
            profile.UpdatedAt = seededAt;

            var settings = await db.AppSettings.SingleAsync(Ct);
            settings.ThemePreference = "dark";
            settings.MonthlyBudgetPhp = 500m;
            settings.DefaultDurationMinutes = 45;
            settings.AiConsentAt = seededAt;
            settings.AiConsentVersion = "2026-12-24-leaderboards";
            settings.AiConsentWithdrawnAt = seededAt;
            settings.VoiceConsentAt = seededAt;
            settings.VoiceConsentVersion = "2026-12-19-user-keys";
            settings.VoiceConsentWithdrawnAt = seededAt;
            settings.UpdatedAt = seededAt;

            await db.SaveChangesAsync(Ct);
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO ai_usage_ledger (
                    id, user_id, operation_id, task_alias, provider, model_id, input_tokens, output_tokens,
                    thinking_tokens, estimated_cost_usd, fx_php_per_usd, estimated_cost_php, reservation_status,
                    rate_card_version, usage_metadata, created_at, reconciled_at)
                VALUES ({Guid.NewGuid()}, {AppDbContext.LegacyOwnerId}, {Guid.NewGuid().ToString()}, 'interview.reservation',
                    'google_gemini', 'test-reasoning', 0, 0, 0, 0.1, 56.5, 5.65, 'reserved',
                    'test-card', jsonb_build_object(), {seededAt}, NULL)
                """,
                Ct);

            skillCount = await db.SkillCatalog.CountAsync(Ct);
            careerProfileCount = await db.CareerProfiles.CountAsync(Ct);
            careerProfileVersionCount = await db.CareerProfileVersions.CountAsync(Ct);
            competencyCount = await db.CareerCompetencies.CountAsync(Ct);
            profileCompetencyCount = await db.ProfileCompetencies.CountAsync(Ct);
            competencySkillCount = await db.ProfileCompetencySkills.CountAsync(Ct);
            dataProtectionCount = await db.DataProtectionKeys.CountAsync(Ct);
        }

        using var client = Client(host);

        var first = await client.PostAsync("/api/v1/test/reset", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        var second = await client.PostAsync("/api/v1/test/reset", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            Assert.False(await db.PracticeDrills.AnyAsync(Ct));
            Assert.False(await db.PrepBriefs.AnyAsync(Ct));
            Assert.False(await db.SkillAssessments.AnyAsync(Ct));
            Assert.False(await db.CodingAttempts.AnyAsync(Ct));
            Assert.False(await db.InterviewDrillProgress.AnyAsync(Ct));
            Assert.False(await db.InterviewDrillDrafts.AnyAsync(Ct));
            Assert.False(await db.PrepBankProgress.AnyAsync(Ct));
            Assert.False(await db.ProjectProgressItems.AnyAsync(Ct));
            Assert.False(await db.Certificates.AnyAsync(Ct));
            Assert.False(await db.KnowledgeCheckAttempts.AnyAsync(Ct));
            Assert.False(await db.GlossaryTermProgresses.AnyAsync(Ct));
            Assert.False(await db.AnswerCoachEvaluations.AnyAsync(Ct));
            Assert.False(await db.AnswerCoachAttempts.AnyAsync(Ct));
            Assert.False(await db.ReviewCompletions.AnyAsync(Ct));
            Assert.False(await db.ScoreChecks.AnyAsync(Ct));
            Assert.False(await db.ContentReports.AnyAsync(Ct));
            var remainingWeakEvidenceCompletions = await db.Database
                .SqlQuery<string>(
                    $"SELECT source FROM review_completions WHERE source IN ('coding_attempt','practice_drill')")
                .ToListAsync(Ct);
            Assert.Empty(remainingWeakEvidenceCompletions);
            Assert.False(await db.LearningRecommendationSources.AnyAsync(Ct));
            Assert.False(await db.LearningRecommendations.AnyAsync(Ct));
            Assert.False(await db.LearningPlanItems.AnyAsync(Ct));
            Assert.False(await db.StudyWorkspaces.AnyAsync(Ct));
            Assert.False(await db.StudyResources.AnyAsync(Ct));
            Assert.False(await db.StudyLessons.AnyAsync(Ct));
            Assert.False(await db.StudyExplainBackAttempts.AnyAsync(Ct));
            Assert.False(await db.Interviews.AnyAsync(Ct));
            Assert.False(await db.InterviewTurnHints.AnyAsync(Ct));
            Assert.False(await db.InterviewTurns.AnyAsync(Ct));
            Assert.False(await db.JobDescriptions.AnyAsync(Ct));
            Assert.False(await db.JobDescriptionVersions.AnyAsync(Ct));
            Assert.False(await db.Resumes.AnyAsync(Ct));
            Assert.False(await db.ResumeVersions.AnyAsync(Ct));
            Assert.False(await db.DocumentAnalysisCache.AnyAsync(Ct));
            Assert.False(await db.DeletionTombstones.AnyAsync(Ct));
            Assert.False(await db.AuditEvents.AnyAsync(Ct));
            Assert.False(await db.AiUsageLedger.AnyAsync(Ct));

            var settings = await db.AppSettings.SingleAsync(Ct);
            Assert.Equal("system", settings.ThemePreference);
            Assert.Equal(1000m, settings.MonthlyBudgetPhp);
            Assert.Equal(30, settings.DefaultDurationMinutes);
            Assert.Null(settings.AiConsentAt);
            Assert.Null(settings.AiConsentVersion);
            Assert.Null(settings.AiConsentWithdrawnAt);
            Assert.Null(settings.VoiceConsentAt);
            Assert.Null(settings.VoiceConsentVersion);
            Assert.Null(settings.VoiceConsentWithdrawnAt);
            Assert.True(settings.UpdatedAt > seededAt);

            var profile = await db.DeveloperProfiles.SingleAsync(Ct);
            Assert.Null(profile.DisplayName);
            Assert.Null(profile.CurrentRole);
            Assert.Null(profile.YearsExperience);
            Assert.Null(profile.DefaultTargetLevel);
            Assert.True(profile.UpdatedAt > seededAt);

            Assert.Equal(skillCount, await db.SkillCatalog.CountAsync(Ct));
            Assert.Equal(careerProfileCount, await db.CareerProfiles.CountAsync(Ct));
            Assert.Equal(careerProfileVersionCount, await db.CareerProfileVersions.CountAsync(Ct));
            Assert.Equal(competencyCount, await db.CareerCompetencies.CountAsync(Ct));
            Assert.Equal(profileCompetencyCount, await db.ProfileCompetencies.CountAsync(Ct));
            Assert.Equal(competencySkillCount, await db.ProfileCompetencySkills.CountAsync(Ct));
            Assert.Equal(dataProtectionCount, await db.DataProtectionKeys.CountAsync(Ct));
            Assert.True(await db.DataProtectionKeys.AnyAsync(row => row.FriendlyName == "test-reset", Ct));
        }

        Assert.Null(await storage.ReadAsync(objectKey, 1024, Ct));
    }

    [Theory]
    [InlineData("TestAuth:Enabled")]
    [InlineData("TestReset:Enabled")]
    [InlineData("TestStorage:Enabled")]
    public async Task Reset_is_not_mapped_when_any_test_flag_is_disabled(string disabledKey)
    {
        var settings = new Dictionary<string, string?>
        {
            ["TestAuth:Enabled"] = "true",
            ["TestReset:Enabled"] = "true",
            ["TestStorage:Enabled"] = "true",
        };
        settings[disabledKey] = "false";
        using var host = factory.WithConfig(settings.Select(pair => (pair.Key, pair.Value)).ToArray());
        using var client = Client(host);

        using var response = await client.PostAsync("/api/v1/test/reset", null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Reset_is_not_mapped_in_production()
    {
        using var host = factory
            .WithConfig(
                ("TestAuth:Enabled", "true"),
                ("TestReset:Enabled", "true"),
                ("TestStorage:Enabled", "true"),
                ("Origin:SharedSecret", "s3cret"))
            .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = Client(host);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/test/reset");
        request.Headers.Add("X-Origin-Auth", "s3cret");

        using var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Test_storage_registration_supports_document_operations()
    {
        using var host = factory.WithConfig(
            ("TestStorage:Enabled", "true"),
            ("TestReset:Enabled", "true"));
        var concrete = host.Services.GetRequiredService<InMemoryTestDocumentStorage>();
        var storage = host.Services.GetRequiredService<IDocumentStorage>();
        Assert.Same(concrete, storage);

        var upload = storage.CreateUploadUrl("key", "application/pdf", TimeSpan.FromMinutes(5));
        Assert.Equal("/api/v1/test-storage/key", upload.Url);

        byte[] content = [1, 2, 3];
        await storage.WriteAsync("key", content, "application/pdf", Ct);
        var read = await storage.ReadAsync("key", 10, Ct);
        Assert.NotNull(read);
        Assert.Equal(3, read.SizeBytes);
        Assert.Equal(content, read.Content);

        var limited = await storage.ReadAsync("key", 2, Ct);
        Assert.NotNull(limited);
        Assert.Equal(3, limited.SizeBytes);
        Assert.Null(limited.Content);

        await storage.CopyAsync("key", "copy", Ct);
        Assert.NotNull(await storage.ReadAsync("copy", 10, Ct));

        await storage.DeleteAsync("key", Ct);
        await storage.DeleteAsync("key", Ct);
        Assert.Null(await storage.ReadAsync("key", 10, Ct));
        Assert.NotNull(await storage.ReadAsync("copy", 10, Ct));

        concrete.Reset();
        Assert.Null(await storage.ReadAsync("copy", 10, Ct));
    }

    [Fact]
    public async Task Test_storage_put_is_not_mapped_when_disabled()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        using var content = new ByteArrayContent([1, 2, 3]);

        using var response = await client.PutAsync(
            $"/api/v1/test-storage/incoming/{Guid.NewGuid():D}", content, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Test_storage_put_is_not_mapped_in_production()
    {
        using var host = factory
            .WithConfig(
                ("TestStorage:Enabled", "true"),
                ("Origin:SharedSecret", "s3cret"))
            .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = Client(host);
        using var request = new HttpRequestMessage(
            HttpMethod.Put, $"/api/v1/test-storage/incoming/{Guid.NewGuid():D}");
        request.Headers.Add("X-Origin-Auth", "s3cret");
        request.Content = new ByteArrayContent([1, 2, 3]);

        using var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Test_storage_put_stores_incoming_bytes_rejects_other_keys_and_limits_size()
    {
        using var host = factory.WithConfig(("TestStorage:Enabled", "true"));
        using var client = Client(host);
        var storage = host.Services.GetRequiredService<InMemoryTestDocumentStorage>();
        byte[] content = [1, 2, 3, 4];
        var key = $"incoming/{Guid.NewGuid():D}";

        using (var upload = new ByteArrayContent(content))
        using (var response = await client.PutAsync($"/api/v1/test-storage/{key}", upload, Ct))
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        var stored = await storage.ReadAsync(key, 10, Ct);
        Assert.NotNull(stored);
        Assert.Equal(content, stored.Content);

        using (var other = new ByteArrayContent([9]))
        using (var response = await client.PutAsync("/api/v1/test-storage/not-incoming/key", other, Ct))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        using (var emptySuffix = new ByteArrayContent([9]))
        using (var response = await client.PutAsync("/api/v1/test-storage/incoming/", emptySuffix, Ct))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        using (var traversal = new ByteArrayContent([9]))
        using (var response = await client.PutAsync(
            "/api/v1/test-storage/incoming/%2E%2E/resumes/object", traversal, Ct))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        var oversizedKey = $"incoming/{Guid.NewGuid():D}";
        using (var oversized = new ByteArrayContent(new byte[DocumentLimits.MaxFileBytes + 1]))
        using (var response = await client.PutAsync($"/api/v1/test-storage/{oversizedKey}", oversized, Ct))
        {
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        }

        Assert.Null(await storage.ReadAsync(oversizedKey, DocumentLimits.MaxFileBytes + 1, Ct));
    }

    private static AnswerCoachEvaluation SeedAnswerCoachEvaluation(DateTimeOffset seededAt) =>
        new()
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
            EvaluatedAt = seededAt,
            CreatedAt = seededAt,
            UpdatedAt = seededAt,
        };

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
}



