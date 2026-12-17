using InterviewCoach.Api.Security;
using Microsoft.AspNetCore.Http;

namespace InterviewCoach.UnitTests.Security;

public sealed class SecurityHeadersTests
{
    [Fact]
    public void Apply_sets_headers_without_hsts()
    {
        var headers = new HeaderDictionary();

        SecurityHeaders.Apply(headers, includeHsts: false);

        Assert.Equal("nosniff", headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", headers["X-Frame-Options"].ToString());
        Assert.Equal("no-referrer", headers["Referrer-Policy"].ToString());
        Assert.Equal("camera=(), microphone=(), geolocation=()", headers["Permissions-Policy"].ToString());
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", headers["Content-Security-Policy"].ToString());
        Assert.False(headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public void Apply_sets_hsts_when_requested()
    {
        var headers = new HeaderDictionary();

        SecurityHeaders.Apply(headers, includeHsts: true);

        Assert.Equal("nosniff", headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", headers["X-Frame-Options"].ToString());
        Assert.Equal("no-referrer", headers["Referrer-Policy"].ToString());
        Assert.Equal("camera=(), microphone=(), geolocation=()", headers["Permissions-Policy"].ToString());
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", headers["Content-Security-Policy"].ToString());
        Assert.Equal("max-age=31536000; includeSubDomains", headers["Strict-Transport-Security"].ToString());
    }
}
