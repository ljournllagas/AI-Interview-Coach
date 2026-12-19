using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.Api.Auth;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Auth;

[Collection("api")]
public sealed class PublicRegistrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Any_verified_google_account_registers_as_isolated_user_and_enters_onboarding_gate()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        request.Headers.Add("X-Test-Email", "public-new@example.test");
        request.Headers.Add("X-Test-Google-Sub", "sub-public-new");

        var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:3000/", response.Headers.Location!.ToString());
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.Any(value => value.StartsWith("__Host-interviewcoach=", StringComparison.Ordinal)));

        await using var db = factory.CreateDbContext();
        var user = await db.Users.SingleAsync(row => row.Email == "public-new@example.test", Ct);
        Assert.False(user.IsLegacyOwner);
        Assert.False(user.AppManagedKeyEnabled);
        Assert.Null(user.OnboardingCompletedAt);

        var me = await client.GetFromJsonAsync<JsonElement>("/auth/me", Ct);
        Assert.True(me.GetProperty("onboardingCompleted").GetBoolean() == false);
        Assert.Equal("profile", me.GetProperty("onboardingStep").GetString());
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/v1/interviews", Ct)).StatusCode);
    }

    [Fact]
    public async Task Legacy_owner_email_claims_the_placeholder_row()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);

        var response = await client.GetAsync("/auth/login", Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = factory.CreateDbContext();
        var owner = await db.Users.SingleAsync(
            row => row.Id == AppDbContext.LegacyOwnerId,
            Ct);
        Assert.True(owner.IsLegacyOwner);
        Assert.True(owner.AppManagedKeyEnabled);
        Assert.Equal("owner@example.test", owner.Email);
    }

    [Fact]
    public async Task Unverified_email_is_denied_without_a_cookie_and_audits()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        request.Headers.Add("X-Test-Email", "unverified@example.test");
        request.Headers.Add("X-Test-Google-Sub", "sub-unverified");
        request.Headers.Add("X-Test-Email-Verified", "false");

        var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:3000/signin?error=1", response.Headers.Location!.ToString());
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.Any(value => value.StartsWith("__Host-interviewcoach=", StringComparison.Ordinal)));
        await using var db = factory.CreateDbContext();
        Assert.False(await db.Users.AnyAsync(row => row.Email == "unverified@example.test", Ct));
        Assert.True(await db.AuditEvents.AnyAsync(
            audit => audit.EventType == "auth.sign_in_denied",
            Ct));
    }

    [Fact]
    public async Task Email_matching_an_existing_other_subject_is_denied_not_merged()
    {
        using var host = factory.WithConfig();
        using var first = Client(host);
        using var firstRequest = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        firstRequest.Headers.Add("X-Test-Email", "conflict-owner@example.test");
        firstRequest.Headers.Add("X-Test-Google-Sub", "sub-conflict-one");
        Assert.Equal(HttpStatusCode.Redirect, (await first.SendAsync(firstRequest, Ct)).StatusCode);

        using var second = Client(host);
        using var secondRequest = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        secondRequest.Headers.Add("X-Test-Email", "conflict-owner@example.test");
        secondRequest.Headers.Add("X-Test-Google-Sub", "sub-conflict-two");
        var denied = await second.SendAsync(secondRequest, Ct);

        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Equal("http://localhost:3000/signin?error=1", denied.Headers.Location!.ToString());
        Assert.False(denied.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.Any(value => value.StartsWith("__Host-interviewcoach=", StringComparison.Ordinal)));
        await using var db = factory.CreateDbContext();
        var user = await db.Users.SingleAsync(row => row.Email == "conflict-owner@example.test", Ct);
        Assert.Equal("sub-conflict-one", user.GoogleSubject);
    }

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
}
