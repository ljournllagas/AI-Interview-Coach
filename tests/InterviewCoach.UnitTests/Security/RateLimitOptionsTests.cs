using InterviewCoach.Api.Security;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.UnitTests.Security;

public sealed class RateLimitOptionsTests
{
    [Fact]
    public void Defaults_match_the_public_signup_protection_policy()
    {
        var options = RateLimitOptions.FromConfiguration(new ConfigurationBuilder().Build());

        Assert.Equal(30, options.Auth.PermitLimit);
        Assert.Equal(300, options.Auth.WindowSeconds);
        Assert.Equal(10, options.GeminiKey.PermitLimit);
        Assert.Equal(20, options.GeminiKey.IpPermitLimit);
        Assert.Equal(3600, options.GeminiKey.WindowSeconds);
        Assert.Equal(5, options.Account.PermitLimit);
        Assert.Equal(600, options.Fallback.PermitLimit);
        Assert.Equal(60, options.Fallback.WindowSeconds);
    }

    [Fact]
    public void Configuration_overrides_valid_values_and_ignores_invalid_ones()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:Auth:PermitLimit"] = "1000",
                ["RateLimiting:Auth:WindowSeconds"] = "0",
                ["RateLimiting:GeminiKey:PermitLimit"] = "not-a-number",
                ["RateLimiting:Account:PermitLimit"] = "9",
                ["RateLimiting:Fallback:WindowSeconds"] = "15",
            })
            .Build();

        var options = RateLimitOptions.FromConfiguration(configuration);

        Assert.Equal(1000, options.Auth.PermitLimit);
        Assert.Equal(300, options.Auth.WindowSeconds);
        Assert.Equal(10, options.GeminiKey.PermitLimit);
        Assert.Equal(9, options.Account.PermitLimit);
        Assert.Equal(15, options.Fallback.WindowSeconds);
    }
}
