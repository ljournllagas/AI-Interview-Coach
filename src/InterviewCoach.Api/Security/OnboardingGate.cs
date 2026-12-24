using InterviewCoach.Api.Errors;
using InterviewCoach.Application.Onboarding;
using InterviewCoach.Infrastructure.Users;

namespace InterviewCoach.Api.Security;

public static class OnboardingGate
{
    private static readonly string[] SingleSegmentGet =
    [
        "/api/v1/bootstrap",
        "/api/v1/onboarding",
        "/api/v1/developer-profile",
        "/api/v1/career-profile-selections",
        "/api/v1/career-profiles",
        "/api/v1/settings/gemini-key",
        "/api/v1/leaderboard/me",
    ];

    public static WebApplication UseOnboardingGate(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true
                && context.Request.Path.StartsWithSegments("/api/v1")
                && !IsAllowed(context.Request.Method, context.Request.Path))
            {
                var onboarding = context.RequestServices.GetRequiredService<OnboardingService>();
                if (!await onboarding.IsGateOpenAsync(context.RequestAborted))
                {
                    var view = await onboarding.GetAsync(context.RequestAborted);
                    var problem = ProblemMapping.Problem(
                        StatusCodes.Status403Forbidden,
                        "ONBOARDING_REQUIRED",
                        "Complete onboarding to continue.",
                        new Dictionary<string, object?> { ["currentStep"] = view.CurrentStep });
                    await problem.ExecuteAsync(context);
                    return;
                }
            }

            await next();
        });

        return app;
    }

    private static bool IsAllowed(string method, PathString path)
    {
        var value = path.Value ?? string.Empty;
        if (string.Equals(value, "/api/v1/test/reset", StringComparison.Ordinal))
        {
            return true;
        }

        if (HttpMethods.IsGet(method))
        {
            if (SingleSegmentGet.Contains(value, StringComparer.Ordinal))
            {
                return true;
            }

            const string profilePrefix = "/api/v1/career-profiles/";
            if (value.StartsWith(profilePrefix, StringComparison.Ordinal)
                && value.Length > profilePrefix.Length
                && !value[profilePrefix.Length..].Contains('/'))
            {
                return true;
            }

            return false;
        }

        if (HttpMethods.IsPut(method))
        {
            return (value is "/api/v1/developer-profile"
                    or "/api/v1/career-profile-selections"
                    or "/api/v1/settings/gemini-key"
                    or "/api/v1/settings/gemini-key/app-managed"
                    or "/api/v1/leaderboard/me")
                || value.StartsWith("/api/v1/test-storage/", StringComparison.Ordinal);
        }

        if (HttpMethods.IsPost(method))
        {
            return value is "/api/v1/onboarding/limited-mode" or "/api/v1/settings/consent";
        }

        return HttpMethods.IsDelete(method) && value == "/api/v1/settings/gemini-key";
    }
}
