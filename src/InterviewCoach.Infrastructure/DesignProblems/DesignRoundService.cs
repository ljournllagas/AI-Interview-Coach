using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.DesignProblems;

// Which design problems a learner can get, and which one the next Interview gets.
public sealed class DesignRoundService(
    AppDbContext db,
    InterviewProfileSnapshot profiles,
    IConfiguration configuration)
{
    private static readonly string[] Levels =
        [InterviewTargetLevels.Mid, InterviewTargetLevels.Senior, InterviewTargetLevels.Architect];

    public async Task<IReadOnlyList<DesignAvailability>> AvailabilityAsync(CancellationToken ct)
    {
        var result = new List<DesignAvailability>();
        foreach (var profileKey in DesignProblemCatalog.ProfileKeys)
        {
            if (await profiles.LoadAsync(profileKey, ct) is not { } snapshot)
            {
                continue;
            }

            var levels = Levels.Where(level => Available(snapshot, level).Count > 0).ToList();
            if (levels.Count > 0)
            {
                result.Add(new DesignAvailability(profileKey, levels));
            }
        }

        return result;
    }

    public async Task<DesignProblem?> ChooseAsync(
        ProfileSnapshot snapshot,
        string level,
        JobDescriptionSignals? signals,
        CancellationToken ct)
    {
        var available = Available(snapshot, level);
        if (available.Count == 0)
        {
            return null;
        }

        var earlier = await db.Interviews
            .AsNoTracking()
            .Where(interview => interview.Format == InterviewFormats.DesignRound
                && db.InterviewTurns.Any(turn => turn.InterviewId == interview.Id))
            .Select(interview => new
            {
                interview.Plan,
                interview.TargetLevel,
                StartedAt = interview.StartedAt ?? interview.CreatedAt,
            })
            .ToListAsync(ct);
        var planner = new InterviewPlanner();
        var attempts = earlier
            .Select(row => new DesignAttempt(
                planner.Parse(row.Plan).DesignProblemId ?? string.Empty, row.TargetLevel, row.StartedAt))
            .ToList();

        return DesignRoundRules.Select(
            available,
            level,
            attempts,
            (signals?.RequiredSkillKeys.Concat(signals.NiceToHaveSkillKeys) ?? []).ToHashSet(StringComparer.Ordinal),
            snapshot.Competencies.ToDictionary(competency => competency.Key, competency => competency.SkillKeys));
    }

    private IReadOnlyList<DesignProblem> Available(ProfileSnapshot snapshot, string level) =>
        DesignRoundRules.Available(
            DesignProblemCatalog.For(snapshot.Profile.ProfileKey),
            level,
            snapshot.Competencies.Select(competency => competency.Key).ToHashSet(StringComparer.Ordinal),
            bool.TryParse(configuration["Features:DraftDesignProblems"], out var allowDraft) && allowDraft);
}
