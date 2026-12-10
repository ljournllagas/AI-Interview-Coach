using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InterviewCoach.IntegrationTests.Health;

public sealed class HealthLiveTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.UseSetting("App:Version", "abc123"));

    [Fact]
    public async Task Live_returns_status_and_version()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LiveResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("live", body!.Status);
        Assert.Equal("abc123", body.Version);
    }

    [Fact]
    public async Task Live_reports_dev_when_version_is_missing()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LiveResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("dev", body!.Version);
    }

    public void Dispose() => _factory.Dispose();

    private sealed record LiveResponse(string Status, string Version);
}
