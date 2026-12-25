using System.Net;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InterviewCoach.IntegrationTests.Security;

[Collection("api")]
public sealed class CsrfTests(ApiFactory factory)
{
    [Fact]
    public async Task Post_without_token_is_400_problem()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        using (var login = new HttpRequestMessage(HttpMethod.Get, "/auth/login")) { login.Headers.Add("X-Test-Skip-Onboarding", "true"); await client.SendAsync(login, TestContext.Current.CancellationToken); }

        var response = await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Post_unauthenticated_without_token_is_401()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);

        var response = await client.PostAsync("/auth/logout", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(StateChangingRequests))]
    public async Task Signed_in_mutation_without_token_is_400_problem(
        string method, string path, object? body)
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        using var response = await ApiClient.SendAsync(
            client, new HttpMethod(method), path, token: null, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ApiClient.ReadJson(response);
        Assert.Equal("Invalid antiforgery token", problem.GetProperty("title").GetString());
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
    }

    public static TheoryData<string, string, object?> StateChangingRequests => new()
    {
        { "PUT", "/api/v1/settings", new { theme = "dark" } },
        { "PUT", "/api/v1/leaderboard/me", new { confirmNotice = true } },
        { "POST", "/api/v1/leaderboard-members/00000000-0000-0000-0000-000000000001/report", new { name = "A Name" } },
        { "POST", "/api/v1/rival-challenges", new { memberId = "00000000-0000-0000-0000-000000000001" } },
        { "POST", "/api/v1/rival-challenges/00000000-0000-0000-0000-000000000001/decline", null },
        {
            "PUT", "/api/v1/developer-profile",
            new
            {
                displayName = "Test Developer",
                currentRole = "Engineer",
                yearsExperience = 3.5m,
                defaultCareerProfileKey = "dotnet-backend-engineer",
                defaultTargetLevel = "senior",
            }
        },
        { "POST", "/api/v1/job-descriptions", new { text = "Senior .NET engineer role" } },
        {
            "POST", "/api/v1/resumes/upload-intents",
            new
            {
                fileName = "cv.pdf",
                contentType = "application/pdf",
                sizeBytes = 1024,
                sha256 = new string('a', 64),
                resumeId = (Guid?)null,
            }
        },
        { "POST", "/api/v1/resumes/complete-upload", new { uploadId = new string('a', 44) } },
        {
            "POST", "/api/v1/coding-attempts",
            new { challengeKey = "cosine-similarity", code = "def solve():\n    pass\n" }
        },
        { "PUT", "/api/v1/coding-attempts/00000000-0000-0000-0000-000000000001/rating", new { rating = "got-it" } },
        {
            "POST", "/api/v1/interviews",
            new
            {
                careerProfileKey = "dotnet-backend-engineer",
                targetLevel = "mid",
                mode = "interview",
                channel = "text",
            }
        },
        { "POST", "/api/v1/settings/consent", new { version = "2026-12-24-leaderboards" } },
        { "DELETE", "/api/v1/settings/consent", null },
    };

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
}



