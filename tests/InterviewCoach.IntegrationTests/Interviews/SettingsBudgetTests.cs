using System.Net;
using InterviewCoach.IntegrationTests.Infrastructure;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class SettingsBudgetTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Get_returns_theme_budget_duration_and_consent()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var body = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings", Ct));

        Assert.Equal("system", body.GetProperty("theme").GetString());
        Assert.Equal(1000m, body.GetProperty("monthlyBudgetPhp").GetDecimal());
        Assert.Equal(30, body.GetProperty("defaultDurationMinutes").GetInt32());
        Assert.True(body.GetProperty("aiConsent").TryGetProperty("state", out _));
    }

    [Fact]
    public async Task Put_accepts_partial_updates_and_returns_the_full_view()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var put = await ApiClient.SendAsync(
            client, HttpMethod.Put, "/api/v1/settings", token, new { monthlyBudgetPhp = 900 });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var body = await ApiClient.ReadJson(put);
        Assert.Equal("system", body.GetProperty("theme").GetString());
        Assert.Equal(900m, body.GetProperty("monthlyBudgetPhp").GetDecimal());
        Assert.Equal(30, body.GetProperty("defaultDurationMinutes").GetInt32());
        Assert.True(body.GetProperty("aiConsent").TryGetProperty("state", out _));

        var second = await ApiClient.SendAsync(
            client, HttpMethod.Put, "/api/v1/settings", token, new { defaultDurationMinutes = 45 });
        body = await ApiClient.ReadJson(second);
        Assert.Equal(900m, body.GetProperty("monthlyBudgetPhp").GetDecimal());
        Assert.Equal(45, body.GetProperty("defaultDurationMinutes").GetInt32());

        var noop = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings", token, new { });
        Assert.Equal(HttpStatusCode.OK, noop.StatusCode);
        Assert.Equal(900m, (await ApiClient.ReadJson(noop)).GetProperty("monthlyBudgetPhp").GetDecimal());
    }

    [Theory]
    [InlineData("monthlyBudgetPhp")]
    [InlineData("theme")]
    public async Task Put_rejects_explicit_nulls(string key)
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var body = key == "theme"
            ? (object)new { theme = (string?)null }
            : new { monthlyBudgetPhp = (decimal?)null };
        var response = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings", token, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ApiClient.ReadJson(response);
        Assert.True(problem.GetProperty("errors").TryGetProperty(key, out _));
    }

    [Theory]
    [InlineData(499)]
    [InlineData(1001)]
    public async Task Put_rejects_a_budget_outside_500_to_1000(int amount)
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Put, "/api/v1/settings", token, new { monthlyBudgetPhp = amount });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ApiClient.ReadJson(response);
        Assert.Contains(
            "Choose a budget between 500 and 1,000.",
            problem.GetProperty("errors").GetProperty("monthlyBudgetPhp").EnumerateArray().Select(m => m.GetString()));
    }

    [Fact]
    public async Task Non_object_settings_body_is_400()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Put, "/api/v1/settings", token, Array.Empty<string>());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ApiClient.ReadJson(response);
        Assert.Equal(
            "Send a JSON object.",
            problem.GetProperty("errors").GetProperty("body")[0].GetString());
    }

    [Fact]
    public async Task Bootstrap_includes_the_budget_numbers()
    {
        await using (var db = Factory.CreateDbContext())
        {
            await InsertLedgerRowAsync(db, Guid.NewGuid(), "spend", 100m, DateTimeOffset.UtcNow);
        }

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var budget = (await ApiClient.ReadJson(await client.GetAsync("/api/v1/bootstrap", Ct)))
            .GetProperty("budget");

        Assert.Equal(1000m, budget.GetProperty("capPhp").GetDecimal());
        Assert.Equal(100m, budget.GetProperty("spentPhp").GetDecimal());
        Assert.Equal(0m, budget.GetProperty("reservedPhp").GetDecimal());
        Assert.Equal(900m, budget.GetProperty("remainingPhp").GetDecimal());
        Assert.False(budget.GetProperty("warning").GetBoolean());
    }
}
