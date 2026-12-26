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
    public void Uses_the_latest_completed_attempt_when_no_newer_attempt_exists()
    {
        var interview = Guid.NewGuid();

        var selected = Select(
            Candidate(id: interview, version: 1, status: ReportStatuses.Failed, overall: null),
            Candidate(id: interview, version: 2, overall: 5m),
            Candidate(id: interview, version: 3, overall: 9m));

        var item = Assert.Single(selected);
        Assert.Equal(9m, item.Overall);
    }

    [Fact]
    public void Excludes_an_interview_when_its_latest_attempt_failed()
    {
        var interview = Guid.NewGuid();

        var selected = Select(
            Candidate(id: interview, version: 1, overall: 5m),
            Candidate(id: interview, version: 3, overall: 9m),
            Candidate(id: interview, version: 4, status: ReportStatuses.Failed, overall: null));

        Assert.Empty(selected);
    }

    [Fact]
    public void Excludes_an_interview_when_its_latest_attempt_is_pending()
    {
        var interview = Guid.NewGuid();

        var selected = Select(
            Candidate(id: interview, version: 1, overall: 8m),
            Candidate(id: interview, version: 2, status: ReportStatuses.Pending, overall: null));

        Assert.Empty(selected);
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

    [Theory]
    [InlineData("standard")]
    [InlineData("design_round")]
    public void Only_interviews_of_the_same_format_compare(string format)
    {
        var standard = Candidate(id: Guid.NewGuid());
        var design = Candidate(id: Guid.NewGuid(), format: "design_round");

        var selected = ComparableRules.Select(
            Current, "dotnet-backend-engineer", InterviewTargetLevels.Mid, "1", format, [standard, design]);

        Assert.Equal(
            format == "standard" ? standard.InterviewId : design.InterviewId,
            Assert.Single(selected).InterviewId);
    }

    private static IReadOnlyList<ComparableInterview> Select(params ComparableCandidate[] candidates) =>
        ComparableRules.Select(
            Current, "dotnet-backend-engineer", InterviewTargetLevels.Mid, "1", InterviewFormats.Standard, candidates);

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
        decimal? overall = 7m,
        string format = InterviewFormats.Standard) =>
        new(
            id ?? Guid.NewGuid(),
            profile,
            level,
            rubric,
            mode,
            version,
            status,
            open ? null : endedAt ?? Now,
            overall,
            format);
}
