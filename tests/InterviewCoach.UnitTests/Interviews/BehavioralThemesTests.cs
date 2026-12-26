using InterviewCoach.Application.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class BehavioralThemesTests
{
    [Fact]
    public void The_eight_themes_keep_their_order_and_voice_questions()
    {
        Assert.Equal(
            [
                ("behavioral.conflict", "Tell me about a time you disagreed with a colleague or a manager, and what you did."),
                ("behavioral.failure", "Tell me about a mistake or a failed delivery of yours, and what you changed after it."),
                ("behavioral.ownership", "Tell me about a problem you took on without being asked, and what you did."),
                ("behavioral.influence", "Tell me about a decision you changed without having authority over it, and how you did it."),
                ("behavioral.pressure", "Tell me about a time you worked under a hard deadline or during an incident, and what you did."),
                ("behavioral.ambiguity", "Tell me about work where the requirements were unclear or kept changing, and what you did."),
                ("behavioral.feedback", "Tell me about difficult feedback that you gave or received, and what happened next."),
                ("behavioral.achievement", "Tell me about the work you are most proud of, and what your part in it was."),
            ],
            BehavioralThemes.All.Select(theme => (theme.Key, theme.VoiceQuestion)));
    }

    [Fact]
    public void Keys_have_display_names_and_fixed_questions()
    {
        Assert.Equal("Behavioral: conflict", BehavioralThemes.DisplayName("behavioral.conflict"));
        Assert.Equal("Introduction", BehavioralThemes.DisplayName(BehavioralThemes.IntroductionKey));
        Assert.Equal("Your questions", BehavioralThemes.DisplayName(BehavioralThemes.ClosingKey));
        Assert.Null(BehavioralThemes.DisplayName("behavioral.nope"));
        Assert.Null(BehavioralThemes.DisplayName(null));
        Assert.Equal(BehavioralThemes.OpeningQuestion, BehavioralThemes.FixedQuestion(BehavioralThemes.IntroductionKey));
        Assert.Equal(BehavioralThemes.ClosingQuestion, BehavioralThemes.FixedQuestion(BehavioralThemes.ClosingKey));
        Assert.Equal(BehavioralThemes.All[0].VoiceQuestion, BehavioralThemes.FixedQuestion("behavioral.conflict"));
        Assert.Null(BehavioralThemes.FixedQuestion("dotnet.data-access"));
        Assert.True(BehavioralThemes.IsBehavioralKey("behavioral.anything"));
        Assert.False(BehavioralThemes.IsBehavioralKey("prep-brief"));
        Assert.False(BehavioralThemes.IsBehavioralKey(null));
        Assert.Null(BehavioralThemes.Find(BehavioralThemes.IntroductionKey));
    }

    [Theory]
    [InlineData("behavioral", false, "behavioral.conflict", true)]
    [InlineData("behavioral", false, "people.leadership", true)]
    [InlineData("behavioral", true, "behavioral.conflict", false)]
    [InlineData("behavioral", false, "behavioral.introduction", false)]
    [InlineData("behavioral", false, "behavioral.your-questions", false)]
    [InlineData("concept", false, "x", false)]
    public void Star_is_asked_for_primary_behavioral_answers_only(
        string questionType, bool isFollowUp, string key, bool expected)
    {
        Assert.Equal(expected, BehavioralThemes.AsksStar(questionType, isFollowUp, key));
    }
}
