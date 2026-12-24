using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Infrastructure.Leaderboards;

namespace InterviewCoach.UnitTests.Leaderboards;

public sealed class LeaderboardNameRulesTests
{
    [Theory]
    [InlineData("  Ada L ", "Ada L")]
    [InlineData("abc", "abc")]
    [InlineData("abcdefghijklmnopqrstuvwx", "abcdefghijklmnopqrstuvwx")]
    [InlineData("José_Ñ-2", "José_Ñ-2")]
    [InlineData("Essex Coder", "Essex Coder")]
    [InlineData("Learner One", "Learner One")]
    public void A_valid_nickname_is_returned_trimmed(string input, string expected) =>
        Assert.Equal(expected, LeaderboardNameRules.ValidNickname(input, BlockedNames.Words));

    [Theory]
    [InlineData(null)]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstuvwxy")]
    [InlineData("a@b.com")]
    [InlineData("www.site")]
    [InlineData("tab\there")]
    [InlineData("Learner 1234")]
    [InlineData("learner1234")]
    [InlineData("admin")]
    [InlineData("x admin")]
    [InlineData("Admin_x")]
    [InlineData("f u c k")]
    public void An_invalid_nickname_is_null(string? input) =>
        Assert.Null(LeaderboardNameRules.ValidNickname(input, BlockedNames.Words));

    [Fact]
    public void A_generated_name_pads_the_number()
    {
        Assert.Equal("Learner 0193", LeaderboardNameRules.GeneratedName(4, _ => 193));
        var bound = 0;
        Assert.Equal("Learner 000007", LeaderboardNameRules.GeneratedName(6, max => { bound = max; return 7; }));
        Assert.Equal(1_000_000, bound);
    }

    [Theory]
    [InlineData("generated", "Ada", "Ada G", "Learner 0193")]
    [InlineData("nickname", "Ada", "Ada G", "Ada")]
    [InlineData("google_name", null, "Ada G", "Ada G")]
    [InlineData("google_name", null, "", "Learner 0193")]
    [InlineData("google_name", null, null, "Learner 0193")]
    [InlineData("nickname", null, "Ada G", "Learner 0193")]
    [InlineData("email", null, null, "a@example.com")]
    public void The_display_name_falls_back_to_the_generated_name(
        string option, string? nickname, string? googleName, string expected) =>
        Assert.Equal(
            expected,
            LeaderboardNameRules.DisplayName(option, "Learner 0193", nickname, googleName, "a@example.com"));
}
