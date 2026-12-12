namespace InterviewCoach.Application.Ai;

// Checks the monthly AI budget before a provider attempt (R4).
public interface IAiBudgetGuard
{
    Task EnsureCanSpendAsync(Guid? interviewId, CancellationToken cancellationToken);
}
