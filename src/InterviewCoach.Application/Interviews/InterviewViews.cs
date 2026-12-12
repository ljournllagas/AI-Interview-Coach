using System.Text.Json;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Application.Interviews;

// The single detail mapper: the plan only ever surfaces as the coverage summary (R9).
public static class InterviewViews
{
    private static readonly InterviewPlanner Planner = new();

    public static InterviewDetail Detail(Interview interview, decimal reservationPhp) => new(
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
        interview.LastSeenAt);

    public static TurnView Turn(InterviewTurn turn) => new(
        turn.Id,
        turn.Sequence,
        turn.Question,
        turn.Answer,
        turn.AnswerId,
        turn.CompetencyKey,
        turn.IsFollowUp,
        turn.QuestionType,
        turn.CreatedAt,
        turn.AnsweredAt);

    public static InterviewEnvelope Envelope(
        Interview interview,
        InterviewTurn? latestTurn,
        decimal reservationPhp) => new(
        Detail(interview, reservationPhp),
        latestTurn is null ? null : Turn(latestTurn),
        interview.Status is InterviewStatuses.Ended or InterviewStatuses.Abandoned);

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
