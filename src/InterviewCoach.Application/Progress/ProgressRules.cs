using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Application.Progress;

public sealed record CompletedProgressReport(
    Guid InterviewId,
    DateTimeOffset EndedAt,
    string TargetLevel,
    string RubricVersion,
    string Mode,
    decimal Overall,
    IReadOnlyList<ReportDimensionView> Dimensions,
    IReadOnlyList<string> Weaknesses,
    string Format = InterviewFormats.Standard);

public sealed record ProgressOverviewDerived(
    IReadOnlyList<RecentReportView> RecentReports,
    IReadOnlyList<ComparableReportView> Comparable,
    ComparableReportView? Latest,
    ComparableReportView? Previous,
    decimal? Delta,
    IReadOnlyList<ProgressDimensionView> Dimensions,
    IReadOnlyList<RecurringGapView> RecurringGaps);

public static class ProgressRules
{
    private const int Limit = 10;

    private const int GapLimit = 4;

    public static ProgressOverviewDerived BuildOverview(IReadOnlyList<CompletedProgressReport> completed)
    {
        ArgumentNullException.ThrowIfNull(completed);
        var newestFirst = completed
            .OrderByDescending(report => report.EndedAt)
            .ThenBy(report => report.InterviewId)
            .ToList();

        var eligible = newestFirst
            .Where(IsTrended)
            .ToList();
        var newestEligible = eligible.FirstOrDefault();

        List<CompletedProgressReport> cohort = [];
        IReadOnlyList<ProgressDimensionView> dimensions = [];
        if (newestEligible is not null)
        {
            cohort = eligible
                .Where(report => report.TargetLevel == newestEligible.TargetLevel
                    && report.RubricVersion == newestEligible.RubricVersion)
                .OrderByDescending(report => report.EndedAt)
                .ThenBy(report => report.InterviewId)
                .Take(Limit)
                .OrderBy(report => report.EndedAt)
                .ThenBy(report => report.InterviewId)
                .ToList();
            dimensions = ComputeDimensions(cohort);
        }

        var comparable = cohort.Select(ToComparable).ToList();
        var latest = comparable.Count > 0 ? comparable[^1] : null;
        var previous = comparable.Count > 1 ? comparable[^2] : null;
        var delta = latest is not null && previous is not null
            ? Math.Round(latest.Overall - previous.Overall, 1, MidpointRounding.AwayFromZero)
            : (decimal?)null;

        var cohortIds = cohort.Select(report => report.InterviewId).ToHashSet();
        var recentReports = newestFirst
            .Take(Limit)
            .Select(report => new RecentReportView(
                report.InterviewId,
                report.EndedAt,
                report.TargetLevel,
                report.RubricVersion,
                report.Mode,
                report.Overall,
                cohortIds.Contains(report.InterviewId),
                report.Format))
            .ToList();

        return new ProgressOverviewDerived(
            recentReports,
            comparable,
            latest,
            previous,
            delta,
            dimensions,
            RecurringGaps(newestFirst));
    }

    // Trend, dimension averages and recurring gaps compare standard Interviews only.
    private static bool IsTrended(CompletedProgressReport report) =>
        report.Mode == InterviewModes.Interview
        && report.TargetLevel != InterviewTargetLevels.AiAssessed
        && report.Format == InterviewFormats.Standard;

    private static ComparableReportView ToComparable(CompletedProgressReport report) => new(
        report.InterviewId,
        report.EndedAt,
        report.TargetLevel,
        report.RubricVersion,
        report.Overall,
        report.Dimensions);

    private static IReadOnlyList<ProgressDimensionView> ComputeDimensions(
        IReadOnlyList<CompletedProgressReport> cohort)
    {
        var scores = new Dictionary<string, DimensionScore>(StringComparer.Ordinal);
        foreach (var report in cohort)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var dimension in report.Dimensions)
            {
                if (!dimension.Assessed
                    || dimension.Score is not { } score
                    || string.IsNullOrEmpty(dimension.Key)
                    || !seen.Add(dimension.Key))
                {
                    continue;
                }

                if (!scores.TryGetValue(dimension.Key, out var accumulated))
                {
                    accumulated = new DimensionScore(dimension.DisplayName);
                    scores[dimension.Key] = accumulated;
                }

                accumulated.Total += score;
                accumulated.Count += 1;
                accumulated.LatestInterviewId = report.InterviewId;
                if (!string.IsNullOrWhiteSpace(dimension.DisplayName))
                {
                    accumulated.DisplayName = dimension.DisplayName;
                }
            }
        }

        return scores
            .Select(pair => new ProgressDimensionView(
                pair.Key,
                pair.Value.DisplayName,
                Math.Round((decimal)pair.Value.Total / pair.Value.Count, 1, MidpointRounding.AwayFromZero),
                pair.Value.Count,
                pair.Value.LatestInterviewId))
            .OrderBy(dimension => dimension.Score)
            .ThenBy(dimension => dimension.Key, StringComparer.Ordinal)
            .ToList();
    }

    private static IReadOnlyList<RecurringGapView> RecurringGaps(
        IReadOnlyList<CompletedProgressReport> newestFirst)
    {
        var gaps = new Dictionary<string, Gap>(StringComparer.Ordinal);
        foreach (var report in newestFirst)
        {
            if (!IsTrended(report))
            {
                continue;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in report.Weaknesses)
            {
                var collapsed = Collapse(raw);
                if (collapsed.Length == 0)
                {
                    continue;
                }

                var key = collapsed.ToLowerInvariant();
                if (!seen.Add(key))
                {
                    continue;
                }

                if (!gaps.TryGetValue(key, out var gap))
                {
                    gap = new Gap(collapsed, report.InterviewId);
                    gaps[key] = gap;
                }

                gap.Count += 1;
            }
        }

        return gaps.Values
            .Select(gap => new RecurringGapView(gap.Label, gap.Count, gap.LatestInterviewId))
            .OrderByDescending(gap => gap.Count)
            .ThenBy(gap => gap.Label, StringComparer.Ordinal)
            .Take(GapLimit)
            .ToList();
    }

    private static string Collapse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(' ', value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private sealed class DimensionScore(string displayName)
    {
        public string DisplayName { get; set; } = displayName;

        public int Total { get; set; }

        public int Count { get; set; }

        public Guid LatestInterviewId { get; set; }
    }

    private sealed class Gap(string label, Guid latestInterviewId)
    {
        public string Label { get; } = label;

        public Guid LatestInterviewId { get; } = latestInterviewId;

        public int Count { get; set; }
    }
}
