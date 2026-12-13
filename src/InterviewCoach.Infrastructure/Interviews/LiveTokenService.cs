using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed class LiveTokenService(
    AppDbContext db,
    InterviewSweep sweep,
    SettingsService settings,
    InterviewBudget budget,
    ILiveTokenIssuer issuer,
    AnswerEvaluationService evaluations,
    GeminiOptions gemini,
    TimeProvider clock)
{
    private static readonly InterviewPlanner Planner = new();

    public async Task<DocumentOutcome<LiveTokenView>> IssueAsync(Guid interviewId, CancellationToken ct)
    {
        await sweep.RunAsync(ct);
        var interview = await db.Interviews.FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed(InterviewErrors.NotFound);
        }

        if (interview.Channel != InterviewChannels.Voice)
        {
            return Failed(InterviewErrors.InvalidState("This interview isn't a voice interview."));
        }

        if (interview.Status != InterviewStatuses.Active)
        {
            return Failed(InterviewErrors.InvalidState("This interview isn't active."));
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed(InterviewErrors.ConsentRequired);
        }

        if (await settings.GetVoiceStateAsync(ct) != AiConsentState.Current)
        {
            return Failed(InterviewErrors.VoiceConsentRequired);
        }

        if (!await budget.HasHeldReservationAsync(interview, ct))
        {
            return Failed(InterviewErrors.BudgetLimitReached);
        }

        var plan = Planner.Parse(interview.Plan);
        var turns = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interview.Id)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);
        var nextTurn = turns.Count == 0 ? 1 : turns.Max(turn => turn.Sequence) + 1;
        var directive = nextTurn >= 2
            ? await evaluations.LatestDirectiveAsync(interview.Id, nextTurn - 2, ct)
            : null;

        if (string.IsNullOrWhiteSpace(interview.VoiceNextCompetency))
        {
            interview.VoiceNextCompetency = nextTurn == 1
                ? plan.Competencies.OrderByDescending(competency => competency.Weight).First().Key
                : Planner.NextCompetency(
                    plan,
                    turns.Select(turn => new PlanTurnEvidence(turn.CompetencyKey, turn.IsFollowUp)).ToList(),
                    directive);
            interview.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }

        var remainingMinutes = Math.Max(
            0,
            (int)Math.Ceiling((interview.DurationLimitMinutes * 60 - interview.ActiveSeconds) / 60m));
        var input = new VoicePromptInput(
            interview,
            plan,
            remainingMinutes,
            interview.VoiceNextCompetency,
            directive,
            interview.VoiceSummary,
            FreshSession: true);
        var instruction = VoicePrompts.SystemInstruction(input);
        var modelId = string.IsNullOrWhiteSpace(interview.LiveModelId) ? gemini.LiveModelId : interview.LiveModelId;

        LiveToken token;
        try
        {
            token = await issuer.IssueAsync(new LiveTokenRequest(interviewId, modelId, instruction), ct);
        }
        catch (AiException error)
        {
            return new DocumentOutcome<LiveTokenView>.AiFailed(error);
        }

        var url = $"wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.{gemini.ApiVersion}.GenerativeService.BidiGenerateContentConstrained?access_token={token.Token}";
        return new DocumentOutcome<LiveTokenView>.Ok(
            new LiveTokenView(token.Token, token.Model, url, token.ExpiresAt, token.NewSessionExpiresAt));
    }

    private static DocumentOutcome<LiveTokenView> Failed((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<LiveTokenView>.Failed(error.Status, error.Code, error.Detail);
}
