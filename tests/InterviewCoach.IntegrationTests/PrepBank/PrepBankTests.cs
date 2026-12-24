using System.Net;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.PrepBank;

[Collection("api-progress")]
public sealed class PrepBankTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Endpoint_requires_auth_serves_all_profiles_and_404s_unknown()
    {
        using (var anonymous = factory.CreateClient())
        {
            var denied = await anonymous.GetAsync("/api/v1/interview-prep/ai-engineer", Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }

        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        (string Key, int Version, int Count)[] expected =
        [
            ("ai-engineer", 2, 88),
            ("cloud-solutions-architect", 6, 88),
            ("data-engineer", 6, 88),
            ("dotnet-backend-engineer", 3, 76),
            ("engineering-manager", 6, 92),
            ("ml-platform-engineer", 6, 88),
            ("platform-sre-engineer", 6, 88),
            ("security-engineer", 6, 88),
            ("forward-deployed-ai-engineer", 1, 88),
            ("data-scientist", 1, 88),
            ("full-stack-product-engineer", 1, 88),
        ];
        var totalItems = 0;
        foreach (var (profileKey, version, count) in expected)
        {
            var response = await client.GetAsync($"/api/v1/interview-prep/{profileKey}", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal(profileKey, body.GetProperty("profileKey").GetString());
            Assert.Equal(version, body.GetProperty("profileVersion").GetInt32());
            var items = body.GetProperty("items");
            Assert.Equal(count, items.GetArrayLength());
            totalItems += items.GetArrayLength();
            foreach (var item in items.EnumerateArray())
            {
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("id").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("competencyKey").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("competencyDisplayName").GetString()));
                Assert.NotEqual(
                    item.GetProperty("competencyKey").GetString(),
                    item.GetProperty("competencyDisplayName").GetString());
                Assert.Contains(item.GetProperty("level").GetString(), new[] { "junior", "mid", "senior", "architect" });
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("question").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("modelAnswer").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("rubricSignal").GetString()));
                var source = item.GetProperty("source");
                Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("title").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("publisher").GetString()));
                var url = source.GetProperty("url").GetString();
                Assert.True(Uri.TryCreate(url, UriKind.Absolute, out var uri));
                Assert.Contains(uri.Scheme, new[] { Uri.UriSchemeHttp, Uri.UriSchemeHttps });
            }
        }

        Assert.Equal(960, totalItems);

        var missing = await client.GetAsync("/api/v1/interview-prep/missing-profile", Ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var problem = await ApiClient.ReadJson(missing);
        Assert.Equal("CAREER_PROFILE_NOT_FOUND", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Endpoint_blocks_signed_in_users_with_incomplete_onboarding()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(
            host,
            email: $"prep-bank-onboarding-{Guid.NewGuid():N}@example.test",
            completeOnboarding: false);

        var blocked = await client.GetAsync("/api/v1/interview-prep/ai-engineer", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var problem = await ApiClient.ReadJson(blocked);
        Assert.Equal("ONBOARDING_REQUIRED", problem.GetProperty("code").GetString());
        Assert.Equal("profile", problem.GetProperty("currentStep").GetString());
    }

    [Fact]
    public async Task Endpoint_returns_404_when_catalog_profile_is_not_active()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "ai-engineer", Ct);
            profile.LifecycleStatus = "retired";
            await db.SaveChangesAsync(Ct);
        }

        try
        {
            var unavailable = await client.GetAsync("/api/v1/interview-prep/ai-engineer", Ct);

            Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
            var problem = await ApiClient.ReadJson(unavailable);
            Assert.Equal("CAREER_PROFILE_NOT_FOUND", problem.GetProperty("code").GetString());
        }
        finally
        {
            await using var db = factory.CreateDbContext();
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "ai-engineer", Ct);
            profile.LifecycleStatus = "active";
            await db.SaveChangesAsync(Ct);
        }
    }
}
