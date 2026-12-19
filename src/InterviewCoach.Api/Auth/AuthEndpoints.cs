using InterviewCoach.Api.Auth;
using InterviewCoach.Api.Security;
using Microsoft.AspNetCore.Authentication;

namespace InterviewCoach.Api.Auth;

public static class AuthEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/auth/login", (HttpContext context, IConfiguration configuration, IHostEnvironment environment) =>
        {
            var returnUrl = ReturnUrl.Sanitize(context.Request.Query["returnUrl"]);
            var scheme = TestAuthHandler.IsEnabled(configuration, environment)
                ? TestAuthHandler.SchemeName
                : AuthSetup.GoogleScheme;

            return Results.Challenge(
                new AuthenticationProperties { RedirectUri = returnUrl },
                [scheme]);
        });

        app.MapGet("/auth/me", async (
                HttpContext context,
                InterviewCoach.Infrastructure.Users.OnboardingService onboarding,
                CancellationToken cancellationToken) =>
            {
                var email = context.User.FindFirst("email")?.Value;
                if (email is null)
                {
                    return Results.Unauthorized();
                }

                var summary = await onboarding.GetSummaryAsync(cancellationToken);
                return Results.Ok(new
                {
                    email,
                    onboardingCompleted = summary.Complete,
                    onboardingStep = summary.CurrentStep,
                });
            })
            .RequireAuthorization();

        app.MapPost("/auth/logout", async (HttpContext context, IConfiguration configuration) =>
        {
            await context.SignOutAsync(AuthSetup.CookieScheme);
            return Results.Redirect($"{AuthSetup.PublicOrigin(configuration)}/signin");
        })
        .RequireAuthorization()
        .AddEndpointFilter<AntiforgerySetup.Filter>();
    }
}
