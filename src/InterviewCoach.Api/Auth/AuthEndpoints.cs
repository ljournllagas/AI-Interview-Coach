using Microsoft.AspNetCore.Authentication;

namespace InterviewCoach.Api.Auth;

public static class AuthEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/auth/login", (HttpContext context, IConfiguration configuration) =>
        {
            var publicOrigin = AuthSetup.PublicOrigin(configuration);
            var returnUrl = context.Request.Query["returnUrl"].ToString();
            var redirectUri = string.IsNullOrEmpty(returnUrl)
                ? $"{publicOrigin}/"
                : $"{publicOrigin}{returnUrl}";

            return Results.Challenge(
                new AuthenticationProperties { RedirectUri = redirectUri },
                [AuthSetup.GoogleScheme]);
        });

        app.MapGet("/auth/me", (HttpContext context) =>
            context.User.FindFirst("email")?.Value is { } email
                ? Results.Ok(new { email })
                : Results.Unauthorized())
            .RequireAuthorization();
    }
}
