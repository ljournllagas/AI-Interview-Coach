using InterviewCoach.Application.Auth;

namespace InterviewCoach.UnitTests.Auth;

public sealed class AllowedEmailPolicyTests
{
    [Theory]
    [InlineData(" Me@Example.COM ", true, true)]
    [InlineData("me@example.com", false, false)]
    [InlineData("me@example.com.evil", true, false)]
    [InlineData(null, true, false)]
    public void Is_allowed_requires_normalized_exact_match_and_verified_email(
        string? email,
        bool emailVerified,
        bool expected)
    {
        Assert.Equal(expected, AllowedEmailPolicy.IsAllowed(email, emailVerified, "me@example.com"));
    }
}
