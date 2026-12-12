using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class ComparableRulesTests
{
    private static readonly Guid Current = Guid.NewGuid();

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Selects_only_the_matching_cohort()
    {
        var match = Candidate(id: Guid.NewGuid(), endedAt: Now.AddDays(-1));

        var selected = Select(
            match,
            Candidate(profile: "ai-engineer"),
            Candidate(level: InterviewTargetLevels.Senior),
            Candidate(rubric: "2"),
            Candidate(mode: InterviewModes.Learning),
            Candidate(level: InterviewTargetLevels.AiAssessed),
            Candidate(status: ReportStatuses.Failed),
            Candidate(overall: null),
            Candidate(open: true),
            Candidate(id: Current));

        var item = Assert.Single(selected);
        Assert.Equal(match.InterviewId, item.InterviewId);
        Assert.Equal(match.EndedAt, item.EndedAt);
        Assert.Equal(match.Overall, item.Overall);
    }

    [Fact]
    public void Collapses_retried_reports_to_the_latest_completed_version()
    {
        var interview = Guid.NewGuid();

        var selected = Select(
            Candidate(id: interview, version: 1, overall: 5m),
            Candidate(id: interview, version: 3, overall: 9m),
            Candidate(id: interview, version: 4, status: ReportStatuses.Failed));

        var item = Assert.Single(selected);
        Assert.Equal(9m, item.Overall);
    }

    [Fact]
    public void Returns_the_newest_ten_by_ended_at()
    {
        var candidates = Enumerable.Range(0, 12)
            .Select(index => Candidate(id: Guid.NewGuid(), endedAt: Now.AddDays(-index)))
            .ToArray();

        var selected = Select(candidates);

        Assert.Equal(10, selected.Count);
        Assert.Equal(
            Enumerable.Range(0, 10).Select(index => Now.AddDays(-index)),
            selected.Select(item => item.EndedAt));
    }

    [Fact]
    public void Excludes_the_current_interview()
    {
        var selected = Select(Candidate(id: Current));

        Assert.Empty(selected);
    }

    private static IReadOnlyList<ComparableInterview> Select(params ComparableCandidate[] candidates) =>
        ComparableRules.Select(Current, "dotnet-backend-engineer", InterviewTargetLevels.Mid, "1", candidates);

    private static ComparableCandidate Candidate(
        Guid? id = null,
        string profile = "dotnet-backend-engineer",
        string level = InterviewTargetLevels.Mid,
        string rubric = "1",
        string mode = InterviewModes.Interview,
        int version = 1,
        string status = ReportStatuses.Completed,
        DateTimeOffset? endedAt = null,
        bool open = false,
        decimal? overall = 7m) =>
        new(
            id ?? Guid.NewGuid(),
            profile,
            level,
            rubric,
            mode,
            version,
            status,
            open ? null : endedAt ?? Now,
            overall);
}
