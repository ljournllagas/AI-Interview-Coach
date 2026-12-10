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
        await client.GetAsync("/auth/login", TestContext.Current.CancellationToken);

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

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
}
