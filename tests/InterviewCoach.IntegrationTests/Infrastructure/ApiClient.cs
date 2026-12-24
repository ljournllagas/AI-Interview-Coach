using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public static class ApiClient
{
    public static async Task<(HttpClient Client, string CsrfToken)> SignedInAsync(
        WebApplicationFactory<Program> host,
        string? issuedAt = null,
        string? email = null,
        string? googleSub = null,
        bool completeOnboarding = true,
        string? googleName = null)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        using var login = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        if (issuedAt is not null)
        {
            login.Headers.Add("X-Test-Issued-At", issuedAt);
        }

        if (email is not null)
        {
            login.Headers.Add("X-Test-Email", email);
        }

        if (googleSub is not null)
        {
            login.Headers.Add("X-Test-Google-Sub", googleSub);
        }

        if (googleName is not null)
        {
            login.Headers.Add("X-Test-Google-Name", googleName);
        }

        if (completeOnboarding)
        {
            login.Headers.Add("X-Test-Skip-Onboarding", "true");
        }

        await client.SendAsync(login, TestContext.Current.CancellationToken);
        var token = await CsrfToken(client);
        return (client, token);
    }
    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? token,
        object? body)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private static async Task<string> CsrfToken(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken);
        var body = await ReadJson(response);
        return body.GetProperty("csrfToken").GetString()!;
    }
}
