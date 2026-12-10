using InterviewCoach.Api.Auth;

namespace InterviewCoach.UnitTests.Auth;

public sealed class ReturnUrlTests
{
    [Theory]
    [InlineData("/settings?x=1", "/settings?x=1")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("//evil.com", "/")]
    [InlineData("/\\evil.com", "/")]
    [InlineData("https://evil.com", "/")]
    [InlineData("%2F%2Fevil.com", "/")]
    [InlineData("settings", "/")]
    public void Sanitize_keeps_only_local_paths(string? value, string expected) =>
        Assert.Equal(expected, ReturnUrl.Sanitize(value));
}
