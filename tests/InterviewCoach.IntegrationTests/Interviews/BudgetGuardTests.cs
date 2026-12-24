using System.Net;
using InterviewCoach.Application.Ai;
using InterviewCoach.IntegrationTests.Infrastructure;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class BudgetGuardTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Document_analysis_at_cap_stores_failed()
    {
        var ai = new FakeAiProvider
        {
            Respond = _ => throw new AiBudgetLimitReachedException(
                "The monthly AI budget is used up. Try again next month."),
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/job-descriptions",
            token,
            new { text = $"Senior .NET role {Guid.NewGuid():N}" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var version = (await ApiClient.ReadJson(response)).GetProperty("latestVersion");
        Assert.Equal("failed", version.GetProperty("analysisStatus").GetString());
    }
}
