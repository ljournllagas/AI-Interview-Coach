using InterviewCoach.Application.Ai;

namespace InterviewCoach.Infrastructure.Ai;

public sealed class AiBudgetGuard(InterviewBudget budget) : IAiBudgetGuard
{
    public async Task EnsureCanSpendAsync(Guid? interviewId, CancellationToken cancellationToken)
    {
        if (interviewId is { } id && await budget.IsProtectedAsync(id, cancellationToken))
        {
            return;
        }

        var status = await budget.GetStatusAsync(cancellationToken);
        if (status.SpentPhp >= status.CapPhp)
        {
            throw new AiBudgetLimitReachedException(
                "The monthly AI budget is used up. Try again next month.");
        }
    }
}
