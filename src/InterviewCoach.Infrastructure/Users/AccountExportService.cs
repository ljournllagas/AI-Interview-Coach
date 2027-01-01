using System.Text.Json;
using InterviewCoach.Application.Auth;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.KnowledgeChecks;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Users;

public sealed class AccountExportService(
    AppDbContext db,
    ICurrentUser currentUser,
    LeaderboardReadService leaderboards,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<byte[]> ExportAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.AsNoTracking().FirstAsync(row => row.Id == userId, ct);
        var profile = await db.DeveloperProfiles.AsNoTracking().FirstAsync(ct);
        var settings = await db.AppSettings.AsNoTracking().FirstAsync(ct);
        var selections = await (
            from selection in db.UserCareerProfiles.AsNoTracking()
            join careerProfile in db.CareerProfiles.AsNoTracking()
                on selection.CareerProfileId equals careerProfile.Id
            orderby careerProfile.ProfileKey
            select new
            {
                profileKey = careerProfile.ProfileKey,
                isPrimary = selection.IsPrimary,
                selectedAt = selection.SelectedAt,
            }).ToListAsync(ct);
        var key = await db.UserGeminiApiKeys.AsNoTracking().FirstOrDefaultAsync(ct);
        var keyMetadata = GeminiKeyMetadataPolicy.Build(user, key);
        var jobDescriptions = await db.JobDescriptions.AsNoTracking()
            .OrderBy(row => row.CreatedAt)
            .Select(row => new
            {
                row.Id,
                row.Title,
                row.Company,
                row.Status,
                row.LatestVersionNumber,
                row.CreatedAt,
                row.UpdatedAt,
                versions = db.JobDescriptionVersions.AsNoTracking()
                    .Where(version => version.JobDescriptionId == row.Id)
                    .OrderBy(version => version.VersionNumber)
                    .Select(version => new
                    {
                        version.Id,
                        version.VersionNumber,
                        version.RawText,
                        version.Analysis,
                        version.AnalysisStatus,
                        version.AnalysisEdited,
                        version.TextHash,
                        version.ParserVersion,
                        version.PromptVersion,
                        version.ModelId,
                        version.UsedAt,
                        version.CreatedAt,
                        version.UpdatedAt,
                    }).ToList(),
            }).ToListAsync(ct);
        var resumes = await db.Resumes.AsNoTracking()
            .OrderBy(row => row.CreatedAt)
            .Select(row => new
            {
                row.Id,
                row.DisplayName,
                row.Status,
                row.LatestVersionNumber,
                row.CreatedAt,
                row.UpdatedAt,
                versions = db.ResumeVersions.AsNoTracking()
                    .Where(version => version.ResumeId == row.Id)
                    .OrderBy(version => version.VersionNumber)
                    .Select(version => new
                    {
                        version.Id,
                        version.VersionNumber,
                        version.OriginalFileName,
                        version.ContentType,
                        version.FileSizeBytes,
                        version.FileHash,
                        version.ExtractedText,
                        version.ExtractionStatus,
                        version.ExtractionError,
                        version.Analysis,
                        version.AnalysisStatus,
                        version.AnalysisEdited,
                        version.TextHash,
                        version.ParserVersion,
                        version.PromptVersion,
                        version.ModelId,
                        version.UsedAt,
                        version.CreatedAt,
                        version.UpdatedAt,
                    }).ToList(),
            }).ToListAsync(ct);
        var interviews = await db.Interviews.AsNoTracking()
            .OrderBy(row => row.CreatedAt)
            .Select(row => new
            {
                row.Id,
                row.Status,
                row.CareerProfileKey,
                row.ProfileVersionNumber,
                row.RubricVersion,
                row.Mode,
                row.Channel,
                row.Format,
                row.TargetLevel,
                row.StartingLevel,
                row.TargetRoleTitle,
                row.DurationLimitMinutes,
                row.Plan,
                row.ActiveSeconds,
                row.StartedAt,
                row.EndedAt,
                row.AbandonedAt,
                row.ExpiredAt,
                row.CreatedAt,
                row.UpdatedAt,
                turns = db.InterviewTurns.AsNoTracking()
                    .Where(turn => turn.InterviewId == row.Id)
                    .OrderBy(turn => turn.Sequence)
                    .Select(turn => new
                    {
                        turn.Id,
                        turn.Sequence,
                        turn.Question,
                        turn.Answer,
                        turn.CompetencyKey,
                        turn.IsFollowUp,
                        turn.QuestionType,
                        turn.DesignStage,
                        turn.AnswerBoard,
                        turn.CreatedAt,
                        turn.AnsweredAt,
                        hints = db.InterviewTurnHints.AsNoTracking()
                            .Where(hint => hint.TurnId == turn.Id)
                            .OrderBy(hint => hint.Level)
                            .ThenBy(hint => hint.Id)
                            .Select(hint => new
                            {
                                hint.Id,
                                hint.HintId,
                                hint.Level,
                                hint.Text,
                                hint.PromptVersion,
                                hint.ModelId,
                                hint.CreatedAt,
                            }).ToList(),
                    }).ToList(),
                transcriptSegments = db.TranscriptSegments.AsNoTracking()
                    .Where(segment => segment.InterviewId == row.Id)
                    .OrderBy(segment => segment.TurnIndex)
                    .ThenBy(segment => segment.Direction)
                    .ThenBy(segment => segment.Sequence)
                    .Select(segment => new
                    {
                        segment.Id,
                        segment.SegmentId,
                        segment.TurnIndex,
                        segment.Direction,
                        segment.Sequence,
                        segment.Text,
                        segment.IsFinal,
                        segment.CreatedAt,
                    }).ToList(),
                evaluations = db.AnswerEvaluations.AsNoTracking()
                    .Where(evaluation => evaluation.InterviewId == row.Id)
                    .Select(evaluation => new
                    {
                        evaluation.Id,
                        evaluation.TurnId,
                        evaluation.JudgedLevel,
                        evaluation.RubricVersion,
                        evaluation.Scores,
                        evaluation.Directive,
                        evaluation.ModelId,
                        evaluation.PromptVersion,
                        evaluation.CreatedAt,
                        evaluation.UpdatedAt,
                    }).ToList(),
                reports = db.InterviewReports.AsNoTracking()
                    .Where(report => report.InterviewId == row.Id)
                    .OrderBy(report => report.Version)
                    .Select(report => new
                    {
                        report.Id,
                        report.Version,
                        report.Status,
                        report.Report,
                        report.CoveragePartial,
                        report.AssessedLevel,
                        report.ModelId,
                        report.PromptVersion,
                        report.CreatedAt,
                        report.UpdatedAt,
                    }).ToList(),
            }).ToListAsync(ct);
        var practiceDrills = await db.PracticeDrills.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var prepBriefs = await db.PrepBriefs.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var codingAttempts = await db.CodingAttempts.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var skillAssessments = await db.SkillAssessments.AsNoTracking().OrderBy(row => row.AssessedAt).ToListAsync(ct);
        var recommendations = await db.LearningRecommendations.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var learningPlanItems = await db.LearningPlanItems.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var studyWorkspaces = await db.StudyWorkspaces.AsNoTracking()
            .OrderBy(row => row.CreatedAt)
            .Select(row => new
            {
                row.Id,
                row.Topic,
                row.MissionMarkdown,
                row.NotesMarkdown,
                row.CareerProfileId,
                row.CompetencyKey,
                row.CreatedAt,
                row.UpdatedAt,
                resources = db.StudyResources.AsNoTracking()
                    .Where(resource => resource.StudyWorkspaceId == row.Id).ToList(),
                lessons = db.StudyLessons.AsNoTracking()
                    .Where(lesson => lesson.StudyWorkspaceId == row.Id).ToList(),
                referenceDocs = db.StudyReferenceDocs.AsNoTracking()
                    .Where(doc => doc.StudyWorkspaceId == row.Id).ToList(),
                learningRecords = db.StudyLearningRecords.AsNoTracking()
                    .Where(record => record.StudyWorkspaceId == row.Id).ToList(),
            }).ToListAsync(ct);
        var quizAttempts = await db.StudyQuizAttempts.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var explainBackAttempts = await db.StudyExplainBackAttempts.AsNoTracking()
            .OrderBy(row => row.CreatedAt)
            .ToListAsync(ct);
        var drillProgress = await db.InterviewDrillProgress.AsNoTracking().ToListAsync(ct);
        var interviewDrillProgress = drillProgress
            .OrderBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.DrillId, StringComparer.Ordinal)
            .ToList();
        var drillDraftRows = await db.InterviewDrillDrafts.AsNoTracking().ToListAsync(ct);
        var interviewDrillDrafts = drillDraftRows
            .OrderBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.DrillId, StringComparer.Ordinal)
            .ToList();
        var projectRows = await db.ProjectProgressItems.AsNoTracking().ToListAsync(ct);
        var projectProgressItems = projectRows
            .OrderBy(row => row.ProjectKey, StringComparer.Ordinal)
            .ThenBy(row => row.ItemId, StringComparer.Ordinal)
            .ToList();
        var knowledgeRows = await db.KnowledgeCheckAttempts.AsNoTracking()
            .OrderBy(row => row.StartedAt)
            .ToListAsync(ct);
        var knowledgeCheckAttempts = knowledgeRows.Select(ExportAttempt).ToList();
        var certificates = await db.Certificates.AsNoTracking()
            .OrderBy(row => row.IssuedAt)
            .Select(row => new
            {
                row.Id,
                row.Kind,
                row.CareerProfileKey,
                row.TargetLevel,
                row.HolderName,
                row.Code,
                row.Facts,
                row.RulesVersion,
                row.IssuedAt,
            }).ToListAsync(ct);
        var prepBankRows = await db.PrepBankProgress.AsNoTracking().ToListAsync(ct);
        var prepBankProgress = prepBankRows
            .OrderBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.QuestionId, StringComparer.Ordinal)
            .ToList();
        var glossaryRows = await db.GlossaryTermProgresses.AsNoTracking().ToListAsync(ct);
        var glossaryTermProgress = glossaryRows
            .OrderBy(row => row.TermId, StringComparer.Ordinal)
            .ToList();
        var answerCoachRows = await db.AnswerCoachEvaluations.AsNoTracking().ToListAsync(ct);
        var answerCoachEvaluations = answerCoachRows
            .OrderBy(row => row.Source, StringComparer.Ordinal)
            .ThenBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.SourceItemId, StringComparer.Ordinal)
            .ToList();
        var jobInterviews = await db.JobInterviews.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var jobInterviewQuestions = await db.JobInterviewQuestions.AsNoTracking()
            .OrderBy(row => row.JobInterviewId)
            .ThenBy(row => row.Sequence)
            .ToListAsync(ct);
        var reviewCompletions = await db.ReviewCompletions.AsNoTracking().ToListAsync(ct);
        reviewCompletions = reviewCompletions
            .OrderBy(row => row.Source, StringComparer.Ordinal)
            .ThenBy(row => row.ItemKey, StringComparer.Ordinal)
            .ToList();
        // Projected without user ids: a block or a report row names another user (R43).
        var leaderboardMember = await db.LeaderboardMembers.AsNoTracking()
            .Select(row => new
            {
                row.PublicId,
                row.NameOption,
                row.GeneratedName,
                row.Nickname,
                row.Visible,
                row.NoticeSeenAt,
                row.NameChangeCount,
                row.NameChangeWindowStart,
                row.BlockedNicknames,
                row.GoogleNameBlocked,
                row.EmailBlocked,
                row.NameResetPending,
                row.CreatedAt,
                row.UpdatedAt,
            }).FirstOrDefaultAsync(ct);
        var leaderboardProfileVisibility = await db.LeaderboardProfileVisibility.AsNoTracking()
            .OrderBy(row => row.CareerProfileKey)
            .Select(row => new { row.CareerProfileKey, row.Visible })
            .ToListAsync(ct);
        var scoreEvents = await db.ScoreEvents.AsNoTracking()
            .OrderBy(row => row.EarnedAt)
            .Select(row => new
            {
                row.Id,
                row.CareerProfileKey,
                row.Source,
                row.SourceKey,
                row.InterviewId,
                row.TargetLevel,
                row.Points,
                row.WeekStart,
                row.EarnedAt,
            }).ToListAsync(ct);
        var codingSolutionViews = await db.CodingSolutionOpens.AsNoTracking()
            .OrderBy(row => row.FirstViewedAt)
            .Select(row => new { row.CareerProfileKey, row.ChallengeKey, row.FirstViewedAt })
            .ToListAsync(ct);
        var leaderboardNameReports = await db.LeaderboardNameReports.AsNoTracking()
            .OrderBy(row => row.CreatedAt)
            .Select(row => new { row.ReportedName, row.CreatedAt })
            .ToListAsync(ct);
        var kudosSent = await db.LeaderboardKudos.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var follows = await db.LeaderboardFollows.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var blocks = await db.LeaderboardBlocks.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var challenges = await db.RivalChallenges.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.UserId == userId || row.ReceiverUserId == userId)
            .OrderBy(row => row.CreatedAt)
            .ToListAsync(ct);
        var others = await leaderboards.OtherMembersAsync(
            [
                .. kudosSent.Select(row => row.ReceiverUserId),
                .. follows.Select(row => row.FollowedUserId),
                .. blocks.Select(row => row.BlockedUserId),
                .. challenges.Select(row => row.UserId == userId ? row.ReceiverUserId : row.UserId),
            ], ct);
        var blockedPairs = await leaderboards.BlockedPairsAsync(userId, ct);
        string Shown(Guid id) => others.GetValueOrDefault(id)?.Name ?? LeaderboardReadService.HiddenMember;
        // The other member of a block is never told (R42), so only the user's own block list names a blocked pair.
        string NameOf(Guid id) => blockedPairs.Contains(id) ? LeaderboardReadService.HiddenMember : Shown(id);
        var now = clock.GetUtcNow();
        var leaderboardKudosSent = kudosSent.Select(row =>
            new { row.CareerProfileKey, row.WeekStart, row.CreatedAt, Name = NameOf(row.ReceiverUserId) });
        var leaderboardFollows = follows.Select(row => new { row.CreatedAt, Name = NameOf(row.FollowedUserId) });
        var leaderboardBlocks = blocks.Select(row => new { row.CreatedAt, Name = Shown(row.BlockedUserId) });
        var rivalChallenges = challenges.Select(row =>
        {
            var sent = row.UserId == userId;
            return new
            {
                Direction = sent ? "sent" : "received",
                Name = NameOf(sent ? row.ReceiverUserId : row.UserId),
                row.CareerProfileKey,
                row.ChallengeKey,
                Status = RivalChallengeService.StatusAt(row, now),
                row.CreatedAt,
                row.ExpiresAt,
                row.ResolvedAt,
            };
        });
        var usageLedger = await db.AiUsageLedger.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var answerCoachAttemptRows = await db.AnswerCoachAttempts.AsNoTracking().ToListAsync(ct);
        var answerCoachAttempts = answerCoachAttemptRows
            .OrderBy(row => row.Source, StringComparer.Ordinal)
            .ThenBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.SourceItemId, StringComparer.Ordinal)
            .ThenBy(row => row.EvaluatedAt)
            .ThenBy(row => row.Id)
            .ToList();
        var scoreChecks = await db.ScoreChecks.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var contentReports = await db.ContentReports.AsNoTracking().OrderBy(row => row.CreatedAt).ToListAsync(ct);
        var auditEvents = await db.AuditEvents.AsNoTracking()
            .Where(row => row.UserId == userId)
            .OrderBy(row => row.CreatedAt)
            .ToListAsync(ct);

        var export = new
        {
            exportedAt = clock.GetUtcNow(),
            account = new
            {
                user.Email,
                user.CreatedAt,
                user.OnboardingCompletedAt,
                user.IsLegacyOwner,
                user.GoogleName,
            },
            developerProfile = profile,
            settings = new
            {
                settings.ThemePreference,
                settings.MonthlyBudgetPhp,
                settings.DefaultDurationMinutes,
                settings.AiConsentAt,
                settings.AiConsentVersion,
                settings.AiConsentWithdrawnAt,
                settings.VoiceConsentAt,
                settings.VoiceConsentVersion,
                settings.VoiceConsentWithdrawnAt,
                settings.TourSeenAt,
                settings.WhatsNewSeenId,
                settings.UpdatedAt,
            },
            careerProfileSelections = selections,
            geminiKey = keyMetadata,
            jobDescriptions,
            resumes,
            interviews,
            practiceDrills,
            prepBriefs,
            codingAttempts,
            skillAssessments,
            learningRecommendations = recommendations,
            learningPlanItems,
            jobInterviews,
            jobInterviewQuestions,
            studyWorkspaces,
            studyQuizAttempts = quizAttempts,
            studyExplainBackAttempts = explainBackAttempts,
            interviewDrillProgress,
            interviewDrillDrafts,
            projectProgressItems,
            knowledgeCheckAttempts,
            certificates,
            prepBankProgress,
            glossaryTermProgress,
            answerCoachEvaluations,
            reviewCompletions,
            leaderboardMember,
            leaderboardProfileVisibility,
            scoreEvents,
            codingSolutionViews,
            leaderboardNameReports,
            leaderboardKudosSent,
            leaderboardFollows,
            leaderboardBlocks,
            rivalChallenges,
            usageLedger,
            answerCoachAttempts,
            scoreChecks,
            contentReports,
            auditEvents,
        };

        return JsonSerializer.SerializeToUtf8Bytes(export, JsonOptions);
    }

    private static object ExportAttempt(KnowledgeCheckAttempt row)
    {
        var paper = JsonSerializer.Deserialize<AttemptPaper>(row.Questions, JsonOptions)!;
        return new
        {
            row.Id,
            row.CareerProfileKey,
            paper.ProfileName,
            row.StartedAt,
            row.SubmittedAt,
            row.CorrectCount,
            answers = JsonSerializer.Deserialize<Dictionary<string, int>>(row.Answers, JsonOptions),
            // An open attempt must not give away its correct options or explanations.
            questions = paper.Questions.Select(question => row.SubmittedAt is null
                ? (object)new
                {
                    question.Id,
                    question.CompetencyKey,
                    question.CompetencyName,
                    question.Text,
                    question.Options,
                    question.Source,
                }
                : question).ToList(),
        };
    }
}
