using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.Infrastructure.Interviews;

// The checklist call of a design round. It runs beside the report call, so it has its own scope (R19).
public sealed class DesignCheckService(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<DesignCheckService> logger)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    public async Task<DesignCheckView> RunAsync(Guid interviewId, int reportVersion, CancellationToken ct)
    {
        try
        {
            using var timeout = new CancellationTokenSource(Timeout, clock);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
            return await CheckAsync(interviewId, reportVersion, linked.Token);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // A failed check never fails the report (R22). The exception can quote the answers, so only its type is logged.
            logger.LogWarning(
                "The design check for Interview {InterviewId} did not run: {Error}.",
                interviewId,
                exception.GetType().Name);
            return NotRun();
        }
    }

    private async Task<DesignCheckView> CheckAsync(Guid interviewId, int reportVersion, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ai = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();

        var interview = await db.Interviews.AsNoTracking().FirstAsync(row => row.Id == interviewId, ct);
        var problem = DesignProblemCatalog.Find(new InterviewPlanner().Parse(interview.Plan).DesignProblemId);
        if (problem is null)
        {
            return NotRun();
        }

        var turns = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interviewId)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);
        var answers = turns
            .Where(turn => turn.DesignStage is not null && !string.IsNullOrWhiteSpace(turn.Answer))
            .Select(turn => new DesignCheckAnswer(turn.DesignStage!, turn.Answer!))
            .ToList();

        var result = await ai.GenerateStructuredAsync<DesignCheckModel>(
            new StructuredRequest(
                $"design-check-{interviewId}-{reportVersion}",
                TaskAliases.TextReasoning,
                DesignCheckPrompts.SystemInstruction,
                DesignCheckPrompts.UserContent(
                    new DesignCheckPromptInput(
                        problem,
                        interview.TargetLevel,
                        answers,
                        DesignBoardText.Of(turns.LastOrDefault(turn => turn.Answer is not null)?.AnswerBoard))),
                DesignCheckPrompts.SchemaJson,
                interviewId),
            ct);

        return new DesignCheckView(true, DesignCheckRules.Normalize(
            result.Value,
            problem.Checklist.Where(item => item.Levels.Contains(interview.TargetLevel)).ToList(),
            answers.Select(answer => answer.Stage).ToHashSet(StringComparer.Ordinal)));
    }

    private static DesignCheckView NotRun() => new(false, []);
}
