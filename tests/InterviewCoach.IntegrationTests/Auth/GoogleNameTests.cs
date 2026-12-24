using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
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

    [Fact]
    public void Scopes_include_profile()
    {
        var options = factory.WithConfig().Services
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get("Google");

        Assert.Equal(["openid", "email", "profile"], options.Scope);
    }
}
