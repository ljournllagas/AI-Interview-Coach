using System.Security.Claims;
using InterviewCoach.Application.Auth;

namespace InterviewCoach.Api.Auth;

public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId
    {
        get
        {
            if (UserContext.IsSet)
            {
                return UserContext.CurrentUserId;
            }

            var value = accessor.HttpContext?.User.FindFirst("user_id")?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public Guid RequireUserId() =>
        UserId ?? throw new InvalidOperationException("No authenticated user is available.");
}

