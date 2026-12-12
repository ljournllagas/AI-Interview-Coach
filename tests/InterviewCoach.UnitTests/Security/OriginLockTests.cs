using InterviewCoach.Api.Security;

namespace InterviewCoach.UnitTests.Security;

public sealed class OriginLockTests
{
    [Theory]
    [InlineData("s", "s", true, true)]
    [InlineData("s", "s", false, true)]
    [InlineData("s", "wrong", true, false)]
    [InlineData("s", "s2", false, false)]
    [InlineData("s", null, true, false)]
    [InlineData("s", "", false, false)]
    [InlineData("", null, true, false)]
    [InlineData(null, "anything", true, false)]
    [InlineData("", null, false, true)]
    [InlineData(null, null, false, true)]
    public void Allows(string? configured, string? header, bool isProduction, bool expected) =>
        Assert.Equal(expected, OriginLock.Allows(configured, header, isProduction));
}
