namespace InterviewCoach.Application.Auth;

public static class UserContext
{
    private static readonly AsyncLocal<ScopeState?> State = new();

    public static bool IsSet => State.Value is not null;

    public static Guid? CurrentUserId => State.Value?.UserId;

    public static IDisposable Impersonate(Guid userId) => Begin(userId);

    public static IDisposable Begin(Guid? userId)
    {
        var previous = State.Value;
        State.Value = new ScopeState(userId);
        return new Restore(previous);
    }

    private sealed record ScopeState(Guid? UserId);

    private sealed class Restore(ScopeState? previous) : IDisposable
    {
        public void Dispose() => State.Value = previous;
    }
}
