using InterviewCoach.Application.Auth;

namespace InterviewCoach.Infrastructure.Persistence;

public sealed class SystemCurrentUser(Guid? userId) : ICurrentUser
{
    public Guid? UserId { get; } = userId;

    public Guid RequireUserId() =>
        UserId ?? throw new InvalidOperationException("No current user is available.");
}
