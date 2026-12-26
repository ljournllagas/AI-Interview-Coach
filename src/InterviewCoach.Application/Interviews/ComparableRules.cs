using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Application.Interviews;

public sealed record ComparableInterview(Guid InterviewId, DateTimeOffset EndedAt, decimal Overall);

// One stored report row plus its Interview's cohort fields; only an interview whose latest attempt
// is completed with a numeric overall qualifies (R9).
public sealed record ComparableCandidate(
    Guid InterviewId,
    string CareerProfileKey,
    string TargetLevel,
    string RubricVersion,
    string Mode,
    int ReportVersion,
    string ReportStatus,
    DateTimeOffset? EndedAt,
    decimal? Overall,
    string Format);

public static class ComparableRules
{
    private const int Limit = 10;

    public static IReadOnlyList<ComparableInterview> Select(
        Guid currentInterviewId,
        string careerProfileKey,
        string targetLevel,
        string rubricVersion,
        string format,
        IEnumerable<ComparableCandidate> candidates) =>
        candidates
            .GroupBy(candidate => candidate.InterviewId)
            .Select(group => group.MaxBy(candidate => candidate.ReportVersion)!)
            .Where(candidate => candidate.InterviewId != currentInterviewId
                && candidate.CareerProfileKey == careerProfileKey
                && candidate.TargetLevel == targetLevel
                && candidate.TargetLevel != InterviewTargetLevels.AiAssessed
                && candidate.RubricVersion == rubricVersion
                && candidate.Mode == InterviewModes.Interview
                && candidate.Format == format
                && candidate.ReportStatus == ReportStatuses.Completed
                && candidate.EndedAt is not null
                && candidate.Overall is not null)
            .OrderByDescending(candidate => candidate.EndedAt!.Value)
            .ThenBy(candidate => candidate.InterviewId)
            .Take(Limit)
            .Select(candidate => new ComparableInterview(
                candidate.InterviewId,
                candidate.EndedAt!.Value,
                candidate.Overall!.Value))
            .ToList();
}
