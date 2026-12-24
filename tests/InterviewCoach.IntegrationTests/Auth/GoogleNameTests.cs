using System.Security.Claims;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace InterviewCoach.IntegrationTests.Auth;

[Collection("api")]
public sealed class GoogleNameTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewEmail() => $"google-name-{Guid.NewGuid():N}@example.test";

    private async Task<string?> SignInAsync(string email, string? googleName)
    {
        await ApiClient.SignedInAsync(factory.WithConfig(), email: email, googleName: googleName);
        await using var db = factory.CreateDbContext();
        return (await db.Users.AsNoTracking().SingleAsync(user => user.Email == email, Ct)).GoogleName;
    }

    [Fact]
    public async Task Sign_in_stores_trimmed_name() =>
        Assert.Equal("Ada Lovelace", await SignInAsync(NewEmail(), "  Ada Lovelace  "));

    [Fact]
    public async Task Next_sign_in_updates_name()
    {
        var email = NewEmail();
        await SignInAsync(email, "Ada Lovelace");

        Assert.Equal("Ada King", await SignInAsync(email, "Ada King"));
    }

    [Fact]
    public async Task Missing_name_stores_empty_string() =>
        Assert.Equal(string.Empty, await SignInAsync(NewEmail(), null));

    [Fact]
    public async Task Long_name_is_cut_to_100() =>
        Assert.Equal(new string('a', 100), await SignInAsync(NewEmail(), new string('a', 130)));

    // The placeholder has its email already, or has none yet.
    [Theory]
    [InlineData("owner@example.test")]
    [InlineData(null)]
    public async Task Legacy_owner_claim_stores_the_name(string? storedEmail)
    {
        await using (var db = factory.CreateDbContext())
        {
            await db.Users.Where(user => user.Id == AppDbContext.LegacyOwnerId).ExecuteUpdateAsync(
                set => set.SetProperty(user => user.GoogleSubject, (string?)null)
                    .SetProperty(user => user.Email, storedEmail)
                    .SetProperty(user => user.GoogleName, (string?)null),
                Ct);
        }

        Assert.Equal("Owner Name", await SignInAsync("owner@example.test", "Owner Name"));
    }

    // The test sign-in does not run this event, which real Google sign-in does.
    [Fact]
    public async Task Token_validation_stores_the_name_claim_and_drops_profile_claims()
    {
        using var host = factory.WithConfig();
        using var scope = host.Services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get("Google");
        var email = NewEmail();
        var identity = new ClaimsIdentity(
            [
                new Claim("email", email),
                new Claim("email_verified", "true"),
                new Claim("sub", "sub-" + email),
                new Claim("name", new string('a', 99) + "\U0001F600"),
                new Claim("picture", "https://example.test/picture.png"),
                new Claim("profile", "https://example.test/profile"),
                new Claim("locale", "en"),
            ],
            "test");

        await options.Events.TokenValidated(new TokenValidatedContext(
            new DefaultHttpContext { RequestServices = scope.ServiceProvider },
            new AuthenticationScheme("Google", null, typeof(OpenIdConnectHandler)),
            options,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties()));

        Assert.Null(identity.FindFirst("name"));
        Assert.Null(identity.FindFirst("picture"));
        Assert.Null(identity.FindFirst("profile"));
        Assert.Null(identity.FindFirst("locale"));
        await using var db = factory.CreateDbContext();
        // The cut does not keep half of the surrogate pair at position 100.
        Assert.Equal(
            new string('a', 99),
            (await db.Users.AsNoTracking().SingleAsync(user => user.Email == email, Ct)).GoogleName);
    }

    [Fact]
    public void Scopes_include_profile()
    {
        var options = factory.WithConfig().Services
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get("Google");

        Assert.Equal(["openid", "email", "profile"], options.Scope);
    }
}
