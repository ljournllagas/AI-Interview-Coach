using System.Text.Json;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Application.Interviews;

// The single detail mapper: the plan only ever surfaces as the coverage summary (R9).
public static class InterviewViews
{
    public static readonly TimeSpan ResumeWindow = TimeSpan.FromDays(7);

    private static readonly InterviewPlanner Planner = new();

    public static InterviewDetail Detail(
        Interview interview,
        decimal reservationPhp,
        InterviewDocumentProvenance? jobDescription = null,
        InterviewDocumentProvenance? resume = null,
        DesignProblem? problem = null) => new(
        interview.Id,
        interview.Status,
        interview.PausedReason,
        interview.CareerProfileKey,
        interview.ProfileVersionNumber,
        interview.RubricVersion,
        interview.TargetLevel,
        interview.StartingLevel,
        interview.TargetRoleTitle,
        interview.Mode,
        interview.Channel,
        interview.DurationLimitMinutes,
        interview.ActiveSeconds,
        Coverage(interview.Plan),
        reservationPhp,
        interview.CreatedAt,
        interview.StartedAt,
        interview.EndedAt,
        interview.AbandonedAt,
        interview.ExpiredAt,
        interview.LastSeenAt,
        interview.JobDescriptionVersionId,
        jobDescription?.DocumentId,
        jobDescription?.Name,
        jobDescription?.VersionNumber,
        interview.ResumeVersionId,
        resume?.DocumentId,
        resume?.Name,
        resume?.VersionNumber,
        ResumeExpiresAt(interview.Status, interview.LastCheckpointAt),
        interview.Format,
        DesignRound(interview, problem));

    public static DateTimeOffset? ResumeExpiresAt(string status, DateTimeOffset lastCheckpointAt) =>
        status is InterviewStatuses.Ready
            or InterviewStatuses.Active
            or InterviewStatuses.Paused
            or InterviewStatuses.Interrupted
            ? lastCheckpointAt.Add(ResumeWindow)
            : null;

    public static TurnView Turn(InterviewTurn turn, IReadOnlyList<TurnHintView> hints) => new(
        turn.Id,
        turn.Sequence,
        turn.Question,
        turn.Answer,
        turn.AnswerId,
        turn.CompetencyKey,
        turn.IsFollowUp,
        turn.QuestionType,
        turn.CreatedAt,
        turn.AnsweredAt,
        hints,
        hints.Count > 0,
        turn.DesignStage,
        DesignBoardRules.Read(turn.AnswerBoard));

    public static InterviewEnvelope Envelope(
        Interview interview,
        InterviewTurn? latestTurn,
        decimal reservationPhp,
        InterviewDocumentProvenance? jobDescription = null,
        InterviewDocumentProvenance? resume = null,
        IReadOnlyList<TurnHintView>? latestHints = null,
        DesignProblem? problem = null) => new(
        Detail(interview, reservationPhp, jobDescription, resume, problem),
        latestTurn is null ? null : Turn(latestTurn, latestHints ?? []),
        interview.Status is InterviewStatuses.Ended or InterviewStatuses.Abandoned);

    // Title, goal and context are the only problem text a client sees.
    private static DesignRoundView? DesignRound(Interview interview, DesignProblem? problem) =>
        problem is null
            ? null
            : new DesignRoundView(
                problem.Title,
                problem.Goal,
                problem.Context,
                DesignRoundRules.StageViews(
                    interview.DurationLimitMinutes,
                    Planner.Parse(interview.Plan).Stages ?? []));

    private static IReadOnlyList<InterviewCoverage> Coverage(string planJson)
    {
        try
        {
            return Planner.Parse(planJson).Competencies?
                .Select(competency => new InterviewCoverage(
                    competency.Key,
                    competency.DisplayName,
                    competency.Weight,
                    competency.Minutes))
                .ToList() ?? [];
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            // A row without a generated plan (seeded or mid-migration) still reads.
            return [];
        }
    }
}
