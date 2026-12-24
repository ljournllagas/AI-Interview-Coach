using InterviewCoach.Application.CareerProfiles;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.Infrastructure.Study;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public sealed class CompetencyHubService(
    AppDbContext db,
    CareerProfileQueries profiles,
    LearningPlanService learningPlans,
    TimeProvider clock)
{
    private static readonly (int Status, string Code, string Detail) CareerProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

    public async Task<DocumentOutcome<CompetencyHubView>> GetAsync(
        string profileKey,
        string competencyKey,
        CancellationToken cancellationToken)
    {
        var profile = await ProgressProfileContext.LoadAsync(db, profileKey, cancellationToken);
        if (profile is null)
        {
            return Failed(CareerProfileNotFound);
        }

        var competencies = await profiles.GetCompetenciesAsync(
            profile.ProfileKey,
            profile.VersionNumber,
            cancellationToken);
        if (competencies is null)
        {
            return Failed(CareerProfileNotFound);
        }

        var competency = competencies.Competencies.FirstOrDefault(
            item => string.Equals(item.Key, competencyKey, StringComparison.Ordinal));
        if (competency is null)
        {
            return Failed(CompetencyHubErrors.CompetencyNotFound);
        }

        var competencyRows = await learningPlans.LoadCompetenciesAsync(profile, cancellationToken);
        var metadata = competencyRows.ToDictionary(row => row.CompetencyKey, row => row, StringComparer.Ordinal);
        var evidence = await learningPlans.LoadEvidenceAsync(profile, metadata, competencyRows, cancellationToken);

        var activeItem = await db.LearningPlanItems
            .AsNoTracking()
            .Where(item => item.CareerProfileId == profile.ProfileId
                && item.CompetencyKey == competencyKey
                && item.Status == "active")
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        DateTimeOffset? lastReviewedAt = null;
        if (activeItem is not null)
        {
            var canonicalKey = ReviewQueueRules.LearningPlanKey(activeItem.Id);
            lastReviewedAt = await db.ReviewCompletions
                .AsNoTracking()
                .Where(completion => completion.Source == ReviewQueueRules.SourceLearningPlan
                    && completion.ItemKey == canonicalKey)
                .OrderByDescending(completion => completion.CompletedAt)
                .Select(completion => (DateTimeOffset?)completion.CompletedAt)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var mastery = LearningPlanRules.ComputeMastery(
            evidence.GetValueOrDefault(competencyKey) ?? [],
            clock.GetUtcNow(),
            lastReviewedAt);

        var studyResources = StudyResourceCatalog
            .ForCompetency(profile.ProfileKey, competencyKey)
            .Select(resource => new CompetencyHubResourceView(
                resource.Kind,
                resource.Title,
                resource.Url,
                resource.Notes))
            .ToList();

        var studyWorkspaces = await db.StudyWorkspaces
            .AsNoTracking()
            .Where(workspace => workspace.CareerProfileId == profile.ProfileId
                && workspace.CompetencyKey == competencyKey)
            .OrderByDescending(workspace => workspace.UpdatedAt)
            .ThenBy(workspace => workspace.Id)
            .Select(workspace => new CompetencyHubStudyWorkspaceView(
                workspace.Id,
                workspace.Topic,
                workspace.UpdatedAt))
            .ToListAsync(cancellationToken);

        var prepQuestions = new List<CompetencyHubPrepQuestionView>();
        var bank = PrepBankCatalog.Get(profile.ProfileKey);
        if (bank is not null && bank.ProfileVersion == profile.VersionNumber)
        {
            prepQuestions = bank.Items
                .Where(item => string.Equals(item.CompetencyKey, competencyKey, StringComparison.Ordinal))
                .OrderBy(item => LevelOrder(item.Level))
                .ThenBy(item => item.Id, StringComparer.Ordinal)
                .Select(item => new CompetencyHubPrepQuestionView(item.Id, item.Level, item.Question))
                .ToList();
        }

        var drills = InterviewDrillCatalog.Entries
            .Where(entry => string.Equals(entry.ProfileKey, profile.ProfileKey, StringComparison.Ordinal)
                && string.Equals(entry.CompetencyKey, competencyKey, StringComparison.Ordinal))
            .Select(entry => new CompetencyHubDrillView(entry.DrillId, entry.Title))
            .ToList();

        var codingChallenges = CodingChallengeCatalog.PublicViews
            .Where(view => string.Equals(view.CareerProfileKey, profile.ProfileKey, StringComparison.Ordinal)
                && view.CompetencyKeys.Contains(competencyKey, StringComparer.Ordinal))
            .Select(view => new CompetencyHubChallengeView(
                view.Key,
                view.Title,
                view.Language,
                view.Difficulty))
            .ToList();

        return new DocumentOutcome<CompetencyHubView>.Ok(new CompetencyHubView(
            profile.ProfileKey,
            profile.DisplayName,
            profile.VersionNumber,
            profile.RubricVersion,
            competency,
            new CompetencyHubMasteryView(
                mastery.Mastery,
                mastery.MasteryScore,
                mastery.EvidenceCount,
                mastery.InterviewEvidenceCount,
                mastery.DrillEvidenceCount,
                mastery.CodingEvidenceCount,
                mastery.LastPracticedAt,
                mastery.NextReviewAt,
                mastery.ReviewDue),
            studyResources,
            studyWorkspaces,
            prepQuestions,
            drills,
            codingChallenges));
    }

    private static int LevelOrder(string level) => level switch
    {
        "junior" => 0,
        "mid" => 1,
        "senior" => 2,
        "architect" => 3,
        _ => 4,
    };

    private static DocumentOutcome<CompetencyHubView> Failed((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<CompetencyHubView>.Failed(error.Status, error.Code, error.Detail);
}
