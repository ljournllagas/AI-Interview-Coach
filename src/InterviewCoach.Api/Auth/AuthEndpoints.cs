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

        app.MapGet("/auth/me", (HttpContext context) =>
            context.User.FindFirst("email")?.Value is { } email
                ? Results.Ok(new { email })
                : Results.Unauthorized())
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
