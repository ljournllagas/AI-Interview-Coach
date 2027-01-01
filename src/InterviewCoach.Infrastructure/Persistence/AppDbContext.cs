using System.Data;
using System.Data.Common;
using System.Reflection;
using InterviewCoach.Application.Auth;
using InterviewCoach.Domain.Ai;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.Domain.KnowledgeChecks;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Content;
using InterviewCoach.Domain.Deletion;
using InterviewCoach.Domain.DeveloperProfiles;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Projects;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Study;
using InterviewCoach.Domain.Users;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext, IDataProtectionKeyContext
{
    public static readonly Guid LegacyOwnerId = new("00000000-0000-0000-0000-000000000001");

    private static readonly (Type Child, string Fk, string ParentTable)[] ParentRelations =
    [
        (typeof(JobDescriptionVersion), nameof(JobDescriptionVersion.JobDescriptionId), "job_descriptions"),
        (typeof(ResumeVersion), nameof(ResumeVersion.ResumeId), "resumes"),
        (typeof(Interview), nameof(Interview.JobDescriptionVersionId), "job_description_versions"),
        (typeof(Interview), nameof(Interview.ResumeVersionId), "resume_versions"),
        (typeof(InterviewTurn), nameof(InterviewTurn.InterviewId), "interviews"),
        (typeof(TranscriptSegment), nameof(TranscriptSegment.InterviewId), "interviews"),
        (typeof(AnswerEvaluation), nameof(AnswerEvaluation.InterviewId), "interviews"),
        (typeof(AnswerEvaluation), nameof(AnswerEvaluation.TurnId), "interview_turns"),
        (typeof(InterviewTurnHint), nameof(InterviewTurnHint.InterviewId), "interviews"),
        (typeof(InterviewTurnHint), nameof(InterviewTurnHint.TurnId), "interview_turns"),
        (typeof(ScoreCheck), nameof(ScoreCheck.InterviewId), "interviews"),
        (typeof(ScoreCheck), nameof(ScoreCheck.TurnId), "interview_turns"),
        (typeof(InterviewReport), nameof(InterviewReport.InterviewId), "interviews"),
        (typeof(PracticeDrill), nameof(PracticeDrill.SourceInterviewId), "interviews"),
        (typeof(PracticeDrill), nameof(PracticeDrill.SourceTurnId), "interview_turns"),
        (typeof(PracticeDrill), nameof(PracticeDrill.SourcePrepBriefId), "prep_briefs"),
        (typeof(PracticeDrill), nameof(PracticeDrill.SourceJobInterviewQuestionId), "job_interview_questions"),
        (typeof(PrepBrief), nameof(PrepBrief.JobDescriptionVersionId), "job_description_versions"),
        (typeof(PrepBrief), nameof(PrepBrief.ResumeVersionId), "resume_versions"),
        (typeof(LearningRecommendation), nameof(LearningRecommendation.SourceInterviewId), "interviews"),
        (typeof(LearningRecommendation), nameof(LearningRecommendation.LastSourceInterviewId), "interviews"),
        (typeof(LearningRecommendationSource), nameof(LearningRecommendationSource.RecommendationId), "learning_recommendations"),
        (typeof(LearningRecommendationSource), nameof(LearningRecommendationSource.InterviewId), "interviews"),
        (typeof(SkillAssessment), nameof(SkillAssessment.InterviewId), "interviews"),
        (typeof(SkillAssessment), nameof(SkillAssessment.TurnId), "interview_turns"),
        (typeof(StudyResource), nameof(StudyResource.StudyWorkspaceId), "study_workspaces"),
        (typeof(StudyLesson), nameof(StudyLesson.StudyWorkspaceId), "study_workspaces"),
        (typeof(StudyLesson), nameof(StudyLesson.PrimaryResourceId), "study_resources"),
        (typeof(StudyReferenceDoc), nameof(StudyReferenceDoc.StudyWorkspaceId), "study_workspaces"),
        (typeof(StudyLearningRecord), nameof(StudyLearningRecord.StudyWorkspaceId), "study_workspaces"),
        (typeof(StudyQuizAttempt), nameof(StudyQuizAttempt.StudyLessonId), "study_lessons"),
        (typeof(StudyExplainBackAttempt), nameof(StudyExplainBackAttempt.StudyLessonId), "study_lessons"),
        (typeof(ScoreEvent), nameof(ScoreEvent.InterviewId), "interviews"),
        (typeof(JobInterview), nameof(JobInterview.JobDescriptionId), "job_descriptions"),
        (typeof(JobInterviewQuestion), nameof(JobInterviewQuestion.JobInterviewId), "job_interviews"),
    ];

    private readonly ICurrentUser currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
        : base(options)
    {
        this.currentUser = currentUser;
    }

    public Guid? CurrentUserId
    {
        get
        {
            var id = currentUser.UserId;
            return id;
        }
    }

    public Guid RequireUserId() =>
        CurrentUserId ?? throw new InvalidOperationException("No user context is available.");

    private Guid? FilterUserId =>
        UserContext.IsSet ? UserContext.CurrentUserId : LegacyOwnerId;

    public DbSet<User> Users => Set<User>();

    public DbSet<UserCareerProfile> UserCareerProfiles => Set<UserCareerProfile>();

    public DbSet<UserGeminiApiKey> UserGeminiApiKeys => Set<UserGeminiApiKey>();

    public DbSet<AppSettings> AppSettings => Set<AppSettings>();

    public DbSet<DeveloperProfile> DeveloperProfiles => Set<DeveloperProfile>();

    public DbSet<AiUsageLedgerEntry> AiUsageLedger => Set<AiUsageLedgerEntry>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<DeletionTombstone> DeletionTombstones => Set<DeletionTombstone>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<CareerProfile> CareerProfiles => Set<CareerProfile>();

    public DbSet<CareerProfileVersion> CareerProfileVersions => Set<CareerProfileVersion>();

    public DbSet<CareerCompetency> CareerCompetencies => Set<CareerCompetency>();

    public DbSet<ProfileCompetency> ProfileCompetencies => Set<ProfileCompetency>();

    public DbSet<SkillCatalogEntry> SkillCatalog => Set<SkillCatalogEntry>();

    public DbSet<ProfileCompetencySkill> ProfileCompetencySkills => Set<ProfileCompetencySkill>();

    public DbSet<JobDescription> JobDescriptions => Set<JobDescription>();

    public DbSet<JobDescriptionVersion> JobDescriptionVersions => Set<JobDescriptionVersion>();

    public DbSet<Resume> Resumes => Set<Resume>();

    public DbSet<ResumeVersion> ResumeVersions => Set<ResumeVersion>();

    public DbSet<DocumentAnalysisCacheEntry> DocumentAnalysisCache => Set<DocumentAnalysisCacheEntry>();

    public DbSet<Interview> Interviews => Set<Interview>();

    public DbSet<InterviewTurn> InterviewTurns => Set<InterviewTurn>();

    public DbSet<TranscriptSegment> TranscriptSegments => Set<TranscriptSegment>();

    public DbSet<AnswerEvaluation> AnswerEvaluations => Set<AnswerEvaluation>();

    public DbSet<InterviewReport> InterviewReports => Set<InterviewReport>();

    public DbSet<PracticeDrill> PracticeDrills => Set<PracticeDrill>();

    public DbSet<InterviewDrillProgress> InterviewDrillProgress => Set<InterviewDrillProgress>();

    public DbSet<InterviewDrillDraft> InterviewDrillDrafts => Set<InterviewDrillDraft>();

    public DbSet<ProjectProgressItem> ProjectProgressItems => Set<ProjectProgressItem>();

    public DbSet<Certificate> Certificates => Set<Certificate>();

    public DbSet<KnowledgeCheckAttempt> KnowledgeCheckAttempts => Set<KnowledgeCheckAttempt>();

    public DbSet<PrepBankProgress> PrepBankProgress => Set<PrepBankProgress>();

    public DbSet<PrepBrief> PrepBriefs => Set<PrepBrief>();

    public DbSet<CodingAttempt> CodingAttempts => Set<CodingAttempt>();

    public DbSet<SkillAssessment> SkillAssessments => Set<SkillAssessment>();

    public DbSet<LearningPlanItem> LearningPlanItems => Set<LearningPlanItem>();

    public DbSet<ReviewCompletion> ReviewCompletions => Set<ReviewCompletion>();

    public DbSet<GlossaryTermProgress> GlossaryTermProgresses => Set<GlossaryTermProgress>();

    public DbSet<AnswerCoachEvaluation> AnswerCoachEvaluations => Set<AnswerCoachEvaluation>();

    public DbSet<AnswerCoachAttempt> AnswerCoachAttempts => Set<AnswerCoachAttempt>();

    public DbSet<InterviewTurnHint> InterviewTurnHints => Set<InterviewTurnHint>();

    public DbSet<ScoreCheck> ScoreChecks => Set<ScoreCheck>();

    public DbSet<ContentReport> ContentReports => Set<ContentReport>();

    public DbSet<LearningRecommendation> LearningRecommendations => Set<LearningRecommendation>();

    public DbSet<LearningRecommendationSource> LearningRecommendationSources => Set<LearningRecommendationSource>();

    public DbSet<StudyWorkspace> StudyWorkspaces => Set<StudyWorkspace>();

    public DbSet<StudyResource> StudyResources => Set<StudyResource>();

    public DbSet<StudyLesson> StudyLessons => Set<StudyLesson>();

    public DbSet<StudyReferenceDoc> StudyReferenceDocs => Set<StudyReferenceDoc>();

    public DbSet<StudyLearningRecord> StudyLearningRecords => Set<StudyLearningRecord>();

    public DbSet<StudyQuizAttempt> StudyQuizAttempts => Set<StudyQuizAttempt>();

    public DbSet<StudyExplainBackAttempt> StudyExplainBackAttempts => Set<StudyExplainBackAttempt>();

    public DbSet<LeaderboardMember> LeaderboardMembers => Set<LeaderboardMember>();

    public DbSet<LeaderboardProfileVisibility> LeaderboardProfileVisibility => Set<LeaderboardProfileVisibility>();

    public DbSet<ScoreEvent> ScoreEvents => Set<ScoreEvent>();

    public DbSet<CodingSolutionOpen> CodingSolutionOpens => Set<CodingSolutionOpen>();

    public DbSet<LeaderboardNameReport> LeaderboardNameReports => Set<LeaderboardNameReport>();

    public DbSet<LeaderboardKudos> LeaderboardKudos => Set<LeaderboardKudos>();

    public DbSet<LeaderboardFollow> LeaderboardFollows => Set<LeaderboardFollow>();

    public DbSet<LeaderboardBlock> LeaderboardBlocks => Set<LeaderboardBlock>();

    public DbSet<RivalChallenge> RivalChallenges => Set<RivalChallenge>();

    public DbSet<JobInterview> JobInterviews => Set<JobInterview>();

    public DbSet<JobInterviewQuestion> JobInterviewQuestions => Set<JobInterviewQuestion>();

    public override int SaveChanges()
    {
        PrepareOwnershipAsync(CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges();
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await PrepareOwnershipAsync(cancellationToken);
        return await base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(IUserOwned).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var builder = modelBuilder.Entity(entityType.ClrType);
            builder.Property(nameof(IUserOwned.UserId)).IsRequired();
            builder.HasIndex(nameof(IUserOwned.UserId));
            builder.HasOne(typeof(User))
                .WithMany()
                .HasForeignKey(nameof(IUserOwned.UserId))
                .OnDelete(DeleteBehavior.Cascade);

            var apply = typeof(AppDbContext)
                .GetMethod(nameof(ApplyUserFilter), BindingFlags.Instance | BindingFlags.NonPublic)!
                .MakeGenericMethod(entityType.ClrType);
            apply.Invoke(this, [modelBuilder]);
        }
    }

    private void ApplyUserFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, IUserOwned
    {
        modelBuilder.Entity<TEntity>()
            .HasQueryFilter(entity => FilterUserId != null && entity.UserId == FilterUserId);
    }

    private async Task PrepareOwnershipAsync(CancellationToken cancellationToken)
    {
        var entries = ChangeTracker.Entries<IUserOwned>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .ToList();

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                if (CurrentUserId is { } current)
                {
                    if (entry.Entity.UserId == Guid.Empty)
                    {
                        entry.Entity.UserId = current;
                    }
                    else if (entry.Entity.UserId != current)
                    {
                        throw new InvalidOperationException("Cannot create a row owned by another user.");
                    }
                }
                else if (entry.Entity.UserId == Guid.Empty)
                {
                    throw new InvalidOperationException("An explicit user id is required outside a user context.");
                }
            }
            else
            {
                var original = entry.Property(nameof(IUserOwned.UserId)).OriginalValue;
                if (original is Guid owner && entry.Entity.UserId != owner)
                {
                    throw new InvalidOperationException("Cannot change the owner of an existing row.");
                }
            }
        }

        foreach (var entry in entries)
        {
            foreach (var (child, fk, parentTable) in ParentRelations)
            {
                if (!child.IsInstanceOfType(entry.Entity))
                {
                    continue;
                }

                var fkValue = entry.Property(fk).CurrentValue;
                if (fkValue is not Guid parentId)
                {
                    continue;
                }

                var owner = await ParentOwnerAsync(parentTable, parentId, cancellationToken);
                if (owner is { } parentOwner && parentOwner != entry.Entity.UserId)
                {
                    throw new InvalidOperationException("Cannot link a row to another user's record.");
                }
            }
        }
    }

    private async Task<Guid?> ParentOwnerAsync(string table, Guid id, CancellationToken cancellationToken)
    {
        var connection = Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT user_id FROM {table} WHERE id = @id";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@id";
            parameter.Value = id;
            command.Parameters.Add(parameter);
            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is Guid owner ? owner : null;
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}

