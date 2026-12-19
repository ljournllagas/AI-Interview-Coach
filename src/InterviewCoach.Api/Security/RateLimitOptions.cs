using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Api.Security;

public sealed class RateLimitOptions
{
    public AuthLimit Auth { get; set; } = new();

    public GeminiKeyLimit GeminiKey { get; set; } = new();

    public AccountLimit Account { get; set; } = new();

    public FallbackLimit Fallback { get; set; } = new();

    public static RateLimitOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        return new RateLimitOptions
        {
            Auth = new AuthLimit
            {
                PermitLimit = Read(section, "Auth:PermitLimit", 30),
                WindowSeconds = Read(section, "Auth:WindowSeconds", 300),
            },
            GeminiKey = new GeminiKeyLimit
            {
                PermitLimit = Read(section, "GeminiKey:PermitLimit", 10),
                IpPermitLimit = Read(section, "GeminiKey:IpPermitLimit", 20),
                WindowSeconds = Read(section, "GeminiKey:WindowSeconds", 3600),
            },
            Account = new AccountLimit
            {
                PermitLimit = Read(section, "Account:PermitLimit", 5),
                WindowSeconds = Read(section, "Account:WindowSeconds", 3600),
            },
            Fallback = new FallbackLimit
            {
                PermitLimit = Read(section, "Fallback:PermitLimit", 600),
                WindowSeconds = Read(section, "Fallback:WindowSeconds", 60),
            },
        };
    }

    private static int Read(IConfigurationSection section, string path, int fallback) =>
        int.TryParse(section[path], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value
            : fallback;
}

public sealed class AuthLimit
{
    public int PermitLimit { get; set; } = 30;

    public int WindowSeconds { get; set; } = 300;
}

public sealed class GeminiKeyLimit
{
    public int PermitLimit { get; set; } = 10;

    public int IpPermitLimit { get; set; } = 20;

    public int WindowSeconds { get; set; } = 3600;
}

public sealed class AccountLimit
{
    public int PermitLimit { get; set; } = 5;

    public int WindowSeconds { get; set; } = 3600;
}

public sealed class FallbackLimit
{
    public int PermitLimit { get; set; } = 600;

    public int WindowSeconds { get; set; } = 60;
}
