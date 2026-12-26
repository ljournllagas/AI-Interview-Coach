using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;

namespace InterviewCoach.Application.Progress;

public sealed record PlanCompetencyInput(
    string Key, string DisplayName, decimal CoverageWeight, int SortOrder, int? MasteryScore, bool ReviewDue);

public sealed record InterviewPlanInput(
    DateOnly Today,
    DateOnly InterviewDate,
    string Status,
    string RoundType,
    int HoursPerWeek,
    bool ProfileActive,
    bool ProfileSelected,
    bool HasActiveJob,
    IReadOnlyList<PlanCompetencyInput> Competencies,
    IReadOnlyList<string> RealQuestionKeys,
    IReadOnlyList<string> PrepBriefMatchKeys,
    bool DesignRoundAvailable = false);

public sealed record PlanCompetency(string Key, string DisplayName, int? MasteryScore);

public sealed record PlanPractice(int DurationMinutes, string Mode, string? Format = null);

public sealed record PlanWeek(
    DateOnly WeekStart, bool Review, IReadOnlyList<PlanCompetency> Competencies, IReadOnlyList<PlanPractice> Practice);

public sealed record PlanDay(
    DateOnly Date, string Kind, bool PrepBrief,
    IReadOnlyList<PlanCompetency> Competencies, IReadOnlyList<PlanPractice> Practice);

public sealed record InterviewPlanResult(
    string State, int DaysUntil,
    IReadOnlyList<PlanWeek> Weeks, int HiddenWeeks, IReadOnlyList<PlanDay> Days);

public static class InterviewDatePlanRules
{
    public const int StrongMastery = 60;
    private const int LongPlanDays = 7;
    private const int MaxListedWeeks = 26;
    private const int TopCount = 3;
    private const int ShortPracticeMinutes = 15;
    private const int WeeklyPracticeMinutes = 30;
    private const int FullPracticeMinutes = 45;

    public static (DateOnly WeekStart, DateOnly WeekEnd) Week(DateOnly date)
    {
        var start = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        return (start, start.AddDays(7));
    }

    public static IReadOnlyList<PlanCompetency> Queue(InterviewPlanInput input)
    {
        var byKey = input.Competencies.ToDictionary(row => row.Key, StringComparer.Ordinal);
        IEnumerable<PlanCompetencyInput> Known(IEnumerable<string> keys) =>
            keys.Where(byKey.ContainsKey).Select(key => byKey[key]);
        var weighted = input.Competencies
            .OrderByDescending(row => row.CoverageWeight)
            .ThenBy(row => row.SortOrder)
            .ToList();

        var queue = Known(input.RealQuestionKeys)
            .Concat(Known(input.PrepBriefMatchKeys)
                .Where(row => !(row.MasteryScore >= StrongMastery) || row.ReviewDue))
            .Concat(weighted.Where(row => row.MasteryScore < StrongMastery))
            .Concat(weighted.Where(row => row.MasteryScore is null))
            .Concat(weighted.Where(row => row.ReviewDue))
            .Distinct()
            .ToList();
        if (queue.Count == 0)
        {
            queue = [.. weighted.OrderBy(row => row.MasteryScore)];
        }

        return [.. queue.Select(View)];
    }

    public static InterviewPlanResult Build(InterviewPlanInput input)
    {
        var daysUntil = input.InterviewDate.DayNumber - input.Today.DayNumber;
        var state = input.Status != JobInterviewStatuses.Planned ? "closed"
            : daysUntil < 0 ? "passed"
            : !input.ProfileActive ? "profileUnavailable"
            : daysUntil >= LongPlanDays ? "long"
            : "short";

        var weeks = new List<PlanWeek>();
        var hidden = 0;
        IReadOnlyList<PlanDay> days = [];
        if (state == "long")
        {
            weeks = Weeks(input, Queue(input));
            if (weeks.Count > MaxListedWeeks)
            {
                hidden = weeks.Count - MaxListedWeeks;
                weeks.RemoveRange(MaxListedWeeks - 1, hidden);
            }
        }
        else if (state == "short")
        {
            days = Days(input, daysUntil, Queue(input));
        }

        return new InterviewPlanResult(state, daysUntil, weeks, hidden, days);
    }

    private static List<PlanWeek> Weeks(InterviewPlanInput input, IReadOnlyList<PlanCompetency> queue)
    {
        var weeklyCount = input.HoursPerWeek switch { <= 3 => 2, <= 8 => 3, _ => 4 };
        var perWeek = Math.Min(weeklyCount, queue.Count);
        var first = Week(input.Today).WeekStart;
        // The last week holds the day before the interview: a Monday interview leaves no day in its own week.
        var last = Week(input.InterviewDate.AddDays(-1)).WeekStart;
        var count = (last.DayNumber - first.DayNumber) / 7 + 1;

        return
        [
            .. Enumerable.Range(0, count).Select(index =>
            {
                var review = index == count - 1;
                var competencies = Enumerable.Range(0, perWeek)
                    .Select(offset => queue[review ? offset : (index * weeklyCount + offset) % queue.Count])
                    .ToList();
                var practice = review
                    ? Practice(input, FullPracticeMinutes, InterviewModes.Interview)
                    : Practice(input, WeeklyPracticeMinutes, InterviewModes.Learning);
                return new PlanWeek(first.AddDays(index * 7), review, competencies, practice);
            }),
        ];
    }

    private static List<PlanDay> Days(InterviewPlanInput input, int daysUntil, IReadOnlyList<PlanCompetency> queue)
    {
        var top = queue.Take(TopCount).ToList();
        var studyDays = daysUntil == 1 ? 1 : Math.Max(daysUntil - 1, 0);
        var days = new List<PlanDay>();
        for (var index = 0; index < daysUntil; index++)
        {
            var dealt = index < studyDays
                ? top.Where((_, position) => position % studyDays == index).ToList()
                : [];
            var practice = new List<PlanPractice>();
            if (daysUntil >= 2 && index == daysUntil - 1)
            {
                practice.AddRange(Practice(input, ShortPracticeMinutes, InterviewModes.Learning));
            }

            if (index == 0 && daysUntil >= 3)
            {
                practice.AddRange(Practice(input, FullPracticeMinutes, InterviewModes.Interview));
            }

            days.Add(new PlanDay(
                input.Today.AddDays(index),
                dealt.Count > 0 ? "study" : "review",
                index == 0 && input.HasActiveJob,
                dealt.Count > 0 ? dealt : top,
                practice));
        }

        // The queue carries no weight, so the weak ones are ordered from the inputs.
        var weak = input.Competencies
            .Where(row => row.MasteryScore < StrongMastery && queue.Any(item => item.Key == row.Key))
            .OrderBy(row => row.MasteryScore)
            .ThenByDescending(row => row.CoverageWeight)
            .ThenBy(row => row.SortOrder)
            .Take(TopCount)
            .Select(View)
            .ToList();
        days.Add(new PlanDay(input.InterviewDate, "interview", input.HasActiveJob, weak, []));
        return days;
    }

    private static IReadOnlyList<PlanPractice> Practice(InterviewPlanInput input, int minutes, string mode)
    {
        if (!input.ProfileSelected)
        {
            return [];
        }

        // Behavioral and final rounds have no 15 minute practice (R42).
        var longRound = input.RoundType is JobInterviewRoundTypes.Behavioral or JobInterviewRoundTypes.Final;
        // A design round has no 15 minute length, so the short practice stays a normal Interview (R47).
        var designRound = input.RoundType == JobInterviewRoundTypes.Design
            && input.DesignRoundAvailable
            && minutes != ShortPracticeMinutes;
        return
        [
            new PlanPractice(
                longRound && minutes == ShortPracticeMinutes ? WeeklyPracticeMinutes : minutes,
                mode,
                designRound ? InterviewFormats.DesignRound : null),
        ];
    }

    private static PlanCompetency View(PlanCompetencyInput row) => new(row.Key, row.DisplayName, row.MasteryScore);
}
