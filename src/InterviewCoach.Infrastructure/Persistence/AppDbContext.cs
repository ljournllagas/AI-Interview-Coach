using InterviewCoach.Domain.Ai;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Deletion;
using InterviewCoach.Domain.DeveloperProfiles;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Study;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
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

    public DbSet<PrepBrief> PrepBriefs => Set<PrepBrief>();

    public DbSet<CodingAttempt> CodingAttempts => Set<CodingAttempt>();

    public DbSet<SkillAssessment> SkillAssessments => Set<SkillAssessment>();

    public DbSet<LearningPlanItem> LearningPlanItems => Set<LearningPlanItem>();

    public DbSet<LearningRecommendation> LearningRecommendations => Set<LearningRecommendation>();

    public DbSet<LearningRecommendationSource> LearningRecommendationSources => Set<LearningRecommendationSource>();

    public DbSet<StudyWorkspace> StudyWorkspaces => Set<StudyWorkspace>();

    public DbSet<StudyResource> StudyResources => Set<StudyResource>();

    public DbSet<StudyLesson> StudyLessons => Set<StudyLesson>();

    public DbSet<StudyReferenceDoc> StudyReferenceDocs => Set<StudyReferenceDoc>();

    public DbSet<StudyLearningRecord> StudyLearningRecords => Set<StudyLearningRecord>();

    public DbSet<StudyQuizAttempt> StudyQuizAttempts => Set<StudyQuizAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
