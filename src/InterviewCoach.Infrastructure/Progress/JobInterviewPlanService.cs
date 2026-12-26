using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBriefs;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

// Computes the plan of one interview date on each read. It stores nothing and calls no AI (R22, R58).
public sealed class JobInterviewPlanService(
    AppDbContext db,
    TimeProvider clock,
    JobInterviewService interviews,
    CareerProfileSelectionService selections,
    LearningPlanService learningPlans,
    ProgressActivityService activity)
{
    private const int MaxPastWeeks = 8;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<JobInterviewPlanView>> GetAsync(Guid id, CancellationToken ct)
    {
        var interview = await interviews.FindViewAsync(id, ct);
        if (interview is null)
        {
            return new DocumentOutcome<JobInterviewPlanView>.Failed(
                404, "JOB_INTERVIEW_NOT_FOUND", "Interview date not found.");
        }

        var now = clock.GetUtcNow();
        var today = JobInterviewService.ManilaToday(now);
        var profile = await ProgressProfileContext.LoadAsync(db, interview.CareerProfileKey, ct);
        var selected = (await selections.ListAsync(ct)).Profiles
            .Any(item => item.ProfileKey == interview.CareerProfileKey);

        List<PlanCompetencyInput> competencies = [];
        IReadOnlyList<string> briefKeys = [];
        if (profile is not null)
        {
            var rows = await learningPlans.LoadCompetenciesAsync(profile, ct);
            var metadata = rows.ToDictionary(row => row.CompetencyKey, StringComparer.Ordinal);
            var evidence = await learningPlans.LoadEvidenceAsync(profile, metadata, rows, ct);
            var reviewed = await learningPlans.LoadLastReviewedAsync(profile, ct);
            foreach (var row in rows)
            {
                var mastery = LearningPlanRules.ComputeMastery(
                    evidence.GetValueOrDefault(row.CompetencyKey) ?? [],
                    now,
                    reviewed.TryGetValue(row.CompetencyKey, out var at) ? at : null);
                competencies.Add(new PlanCompetencyInput(
                    row.CompetencyKey, row.DisplayName, row.CoverageWeight, row.SortOrder,
                    mastery.MasteryScore, mastery.ReviewDue));
            }

            if (interview.JobDescriptionId is { } jobId)
            {
                briefKeys = await BriefMatchKeysAsync(jobId, profile.ProfileId, rows, ct);
            }
        }

        var plan = InterviewDatePlanRules.Build(new InterviewPlanInput(
            today,
            interview.InterviewDate,
            interview.Status,
            interview.RoundType,
            interview.HoursPerWeek,
            profile is not null,
            selected,
            HasActiveJob: interview.JobDescriptionId is not null && !interview.JobArchived,
            competencies,
            // Real questions of earlier rounds arrive with G9.
            RealQuestionKeys: [],
            briefKeys));

        return new DocumentOutcome<JobInterviewPlanView>.Ok(new JobInterviewPlanView(
            interview, today, profile is not null, selected, plan, await PastWeeksAsync(interview, today, ct)));
    }

    // Matches of the newest Prep Brief of this job and profile: gaps first, then requirements (R24).
    private async Task<IReadOnlyList<string>> BriefMatchKeysAsync(
        Guid jobId,
        Guid profileId,
        IReadOnlyList<LearningPlanService.CompetencyRow> rows,
        CancellationToken ct)
    {
        var json = await (
                from brief in db.PrepBriefs.AsNoTracking()
                join version in db.JobDescriptionVersions.AsNoTracking()
                    on brief.JobDescriptionVersionId equals version.Id
                where version.JobDescriptionId == jobId && brief.CareerProfileId == profileId
                orderby brief.CreatedAt descending, brief.Id descending
                select brief.Content)
            .FirstOrDefaultAsync(ct);
        if (json is null || JsonSerializer.Deserialize<PrepBriefContent>(json, JsonOptions) is not { } content)
        {
            return [];
        }

        var options = rows
            .Select(row => new PrepBriefCompetencyOption(
                row.CompetencyKey, row.DisplayName, row.Description, row.LevelExpectations, row.SortOrder))
            .ToList();
        return
        [
            .. PrepBriefService.MatchStudyLinks(content, options)
                .Where(link => link.Section is "gap" or "requirement")
                .Select(link => link.CompetencyKey),
        ];
    }

    // Weeks from the creation week, before the current week and not after the interview week; the latest 8 (R44).
    private async Task<IReadOnlyList<PastWeek>> PastWeeksAsync(
        JobInterviewView interview, DateOnly today, CancellationToken ct)
    {
        var first = InterviewDatePlanRules.Week(JobInterviewService.ManilaToday(interview.CreatedAt)).WeekStart;
        var previous = InterviewDatePlanRules.Week(today).WeekStart.AddDays(-7);
        var interviewWeek = InterviewDatePlanRules.Week(interview.InterviewDate).WeekStart;
        var last = previous < interviewWeek ? previous : interviewWeek;
        var oldestShown = last.AddDays(-7 * (MaxPastWeeks - 1));

        // shortcut: one count query set for each week, at most 8; group by week if the read gets slow.
        var weeks = new List<PastWeek>();
        for (var week = first > oldestShown ? first : oldestShown; week <= last; week = week.AddDays(7))
        {
            var (from, to) = ProgressActivityRules.ManilaWeek(
                new DateTimeOffset(week.ToDateTime(TimeOnly.MinValue), ProgressActivityRules.ManilaOffset));
            var counts = await activity.CountAsync(from.ToUniversalTime(), to.ToUniversalTime(), ct);
            weeks.Add(new PastWeek(week, counts.Total, counts.Interviews));
        }

        return weeks;
    }
}
