namespace InterviewCoach.Application.Auth;

public interface ICurrentUser
{
    Guid? UserId { get; }

    Guid RequireUserId();
}
